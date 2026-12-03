using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SomeMail.Services;

namespace SomeMail.Views;

public sealed class PopupWindow : Window
{
    private const string BlankPage = "about:blank";

    private readonly CoreWebView2Environment _environment;
    private readonly string _profileName;
    private readonly WebView2 _view = new();
    private bool _hasLoadedContent;

    public PopupWindow(CoreWebView2Environment environment, string profileName, CoreWebView2WindowFeatures? features)
    {
        _environment = environment;
        _profileName = profileName;
        Title = "SomeMail";
        Icon = IconFactory.WindowIcon;
        Content = _view;
        ThemeService.ApplyWindowBackground(this);
        var hasSize = features?.HasSize == true;
        Width = hasSize ? Math.Max(features!.Width, 420) : 1100;
        Height = hasSize ? Math.Max(features!.Height, 320) : 800;

        if (features?.HasPosition == true)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = features.Left;
            Top = features.Top;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    public async Task<CoreWebView2> InitializeAsync()
    {
        var options = _environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = _profileName;
        await _view.EnsureCoreWebView2Async(_environment, options);

        var core = _view.CoreWebView2;
        BrowserSettings.Apply(core.Settings);
        core.DocumentTitleChanged += (_, _) =>
            Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "SomeMail" : core.DocumentTitle;
        core.WindowCloseRequested += (_, _) => Close();
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += (_, e) =>
        {
            if (e.IsSuccess && core.Source != BlankPage)
            {
                _hasLoadedContent = true;
            }
        };
        core.NewWindowRequested += (_, e) => PopupHost.HandleNewWindowRequested(_environment, _profileName, e);
        return core;
    }

    protected override void OnClosed(EventArgs e)
    {
        _view.Dispose();
        base.OnClosed(e);
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // Con "abrir enlaces dentro de la app" el popup hace de navegador y puede ir a cualquier web
        if (!LinkRouter.OpensInBrowser || !LinkPolicy.TryGetExternalTarget(e.Uri, out var target))
        {
            return;
        }

        e.Cancel = true;
        LinkPolicy.OpenInDefaultBrowser(target);

        // Popup que solo servía de puente hacia un enlace externo: se cierra para no dejar una ventana vacía
        if (!_hasLoadedContent)
        {
            Dispatcher.BeginInvoke(Close);
        }
    }
}
