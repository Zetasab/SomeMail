using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SomeMail.Services;

namespace SomeMail.Views;

// claude.ai dentro de la app, con su propio perfil para que la sesión de tu suscripción se quede guardada.
// No se automatiza nada en la página: tú pegas y copias.
public sealed class ClaudeWebWindow : Window
{
    public const string ProfileName = "claudeweb";
    private static readonly Uri StartUri = new("https://claude.ai/new");
    private static ClaudeWebWindow? _current;

    private readonly CoreWebView2Environment _environment;
    private readonly WebView2 _view = new();
    private Uri _startUri = StartUri;

    private ClaudeWebWindow(CoreWebView2Environment environment)
    {
        _environment = environment;
        Title = "Claude";
        Icon = IconFactory.WindowIcon;
        Width = 1000;
        Height = 820;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = _view;
        ThemeService.ApplyWindowBackground(this);
    }

    // Con prompt se abre un chat nuevo con el texto ya escrito (?q=); el envío lo haces tú
    public static async Task ShowAsync(CoreWebView2Environment environment, string? prompt = null)
    {
        var uri = prompt is null ? StartUri : new Uri(StartUri.AbsoluteUri + "?q=" + Uri.EscapeDataString(prompt));
        if (_current is { } existing)
        {
            if (existing.WindowState == WindowState.Minimized)
            {
                existing.WindowState = WindowState.Normal;
            }

            existing.Activate();
            if (prompt is not null)
            {
                existing._view.CoreWebView2?.Navigate(uri.AbsoluteUri);
            }

            return;
        }

        var window = new ClaudeWebWindow(environment) { _startUri = uri };
        _current = window;
        window.Closed += (_, _) => _current = null;
        window.Show();
        await window.InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            var options = _environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = ProfileName;
            await _view.EnsureCoreWebView2Async(_environment, options);
            var core = _view.CoreWebView2;
            BrowserSettings.Apply(core.Settings);
            core.DocumentTitleChanged += (_, _) =>
                Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Claude" : core.DocumentTitle;
            core.Navigate(_startUri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            Log.Error("Open claude.ai", ex);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _view.Dispose();
        base.OnClosed(e);
    }
}
