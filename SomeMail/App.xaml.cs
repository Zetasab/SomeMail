using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using SomeMail.Services;

namespace SomeMail;

public partial class App : Application
{
    private SingleInstance? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        ApplyHandCursorToClickables();
        Loc.Apply(new SettingsStore().Load().Language);

        _singleInstance = new SingleInstance();
        if (!_singleInstance.TryAcquire())
        {
            SingleInstance.SignalExistingInstance();
            Shutdown();
            return;
        }

        if (!IsWebView2RuntimeInstalled())
        {
            MessageBox.Show(
                Loc.Get("Error.WebViewMissing"),
                "SomeMail", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        // La app vive en la bandeja: cerrar la ventana no debe terminar el proceso
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        SessionEnding += (_, _) => mainWindow.AllowClose();
        _singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(mainWindow.ShowFromBackground));

        if (PackageInfo.IsPackaged)
        {
            TryRemoveLegacyRunEntry();
        }
        else
        {
            // En segundo plano: puede copiar el exe entero y no debe retrasar la ventana
            // Seguidos y no a la vez: los dos pueden copiar el exe a la misma ruta
            var shortcut = new SettingsStore().Load().StartMenuShortcut;
            Task.Run(() =>
            {
                TryRefreshRunEntry();
                StartMenuShortcut.TrySync(shortcut);
            });
        }

        if (e.Args.Contains(StartupRegistration.MinimizedArgument) || PackageInfo.WasLaunchedByStartupTask())
        {
            mainWindow.StartHidden = true;
            mainWindow.ShowActivated = false;
            mainWindow.WindowState = WindowState.Minimized;
        }

        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    // Se hace en código y no en XAML porque los estilos Fluent se cargan con ThemeMode y
    // hay que heredar de ellos (BasedOn) para no perder su aspecto
    private void ApplyHandCursorToClickables()
    {
        Type[] clickableTypes = [typeof(Button), typeof(RadioButton), typeof(CheckBox), typeof(ListBoxItem)];
        foreach (var type in clickableTypes)
        {
            var style = new Style(type, TryFindResource(type) as Style);
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            Resources[type] = style;
        }
    }

    private static void TryRemoveLegacyRunEntry()
    {
        try
        {
            StartupRegistration.RemoveLegacyRunEntry();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Error("Remove legacy Run entry", ex);
        }
    }

    private static void TryRefreshRunEntry()
    {
        try
        {
            StartupRegistration.RefreshRunEntry();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Error("Refresh Run entry", ex);
        }
    }

    private static bool IsWebView2RuntimeInstalled()
    {
        try
        {
            return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
        }
        catch (WebView2RuntimeNotFoundException)
        {
            return false;
        }
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled", e.Exception);
        // La app corre en segundo plano: mejor registrar y seguir que cerrarse sin avisar
        e.Handled = true;
    }
}
