using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SomeMail.Models;

namespace SomeMail.Services;

public sealed class UnreadChangedEventArgs(int previous, int current, bool canNotify) : EventArgs
{
    public int Previous { get; } = previous;

    public int Current { get; } = current;

    public bool CanNotify { get; } = canNotify;
}

public sealed class MailSession : IDisposable
{
    // Radio del marco (10) menos el borde y el relleno del contenedor
    private const double CornerRadius = 8;

    // El título cambia varias veces mientras carga; se espera a que se estabilice
    private static readonly TimeSpan TitleSettleDelay = TimeSpan.FromSeconds(1.5);

    // Tras cargar o recargar, el contador pasa de 0 a N sin que haya correo nuevo: no se notifica
    private static readonly TimeSpan NotificationGracePeriod = TimeSpan.FromSeconds(20);

    private readonly CoreWebView2Environment _environment;
    private readonly DispatcherTimer _titleTimer;
    private int _pendingUnread;
    private DateTime _notifyAfterUtc = DateTime.MaxValue;
    private ThemePreference _colorScheme = ThemePreference.System;

    public MailSession(Account account, CoreWebView2Environment environment)
    {
        Account = account;
        _environment = environment;
        View = new WebView2 { Visibility = Visibility.Hidden };
        RoundedCorners.Attach(View, CornerRadius);
        _titleTimer = new DispatcherTimer { Interval = TitleSettleDelay };
        _titleTimer.Tick += OnTitleSettled;
    }

    public event EventHandler<UnreadChangedEventArgs>? UnreadChanged;

    public event EventHandler<double>? ZoomChanged;

    public event EventHandler? SleepStateChanged;

    public Account Account { get; }

    public WebView2 View { get; }

    public int Unread { get; private set; }

    public DateTime LastLoadedUtc { get; private set; } = DateTime.UtcNow;

    public DateTime? HiddenSinceUtc { get; private set; } = DateTime.UtcNow;

    public bool IsSuspended => View.CoreWebView2?.IsSuspended ?? false;

    // Estado propio: al mostrarse, WebView2 reanuda la vista por su cuenta sin avisar,
    // así que IsSuspended no sirve para saber si hay que actualizar el indicador
    public bool IsAsleep { get; private set; }

    // Puesta en reposo a mano: los ajustes no la despiertan, solo seleccionarla o "Despertar"
    public bool IsSleepingManually { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            var options = _environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = Account.ProfileName;
            await View.EnsureCoreWebView2Async(_environment, options);

            // El HWND no existe hasta que termina la inicialización
            RoundedCorners.Apply(View, CornerRadius);

            var core = View.CoreWebView2;
            BrowserSettings.Apply(core.Settings);
            ApplyColorScheme(core);
            View.ZoomFactor = Account.ZoomFactor;
            View.ZoomFactorChanged += (_, _) => ZoomChanged?.Invoke(this, View.ZoomFactor);

            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += OnNavigationCompleted;
            core.DocumentTitleChanged += OnDocumentTitleChanged;
            core.FaviconChanged += OnFaviconChanged;
            core.NewWindowRequested += (_, e) => PopupHost.HandleNewWindowRequested(_environment, Account.ProfileName, e);
            core.Navigate(MailProviders.GetStartUri(Account.Provider).AbsoluteUri);
        }
        catch (Exception ex)
        {
            Log.Error($"Initialize session {Account.Id}", ex);
        }
    }

    public void SetShown(bool shown)
    {
        View.Visibility = shown ? Visibility.Visible : Visibility.Hidden;
        HiddenSinceUtc = shown ? null : HiddenSinceUtc ?? DateTime.UtcNow;
        if (shown)
        {
            Resume();
        }
    }

    public void Reload()
    {
        if (!IsSuspended)
        {
            View.CoreWebView2?.Reload();
        }
    }

    public void ResetZoom() => View.ZoomFactor = 1.0;

    public void SetColorScheme(ThemePreference scheme)
    {
        _colorScheme = scheme;
        if (View.CoreWebView2 is { } core)
        {
            ApplyColorScheme(core);
        }
    }

    public async Task<bool> TrySuspendAsync(bool manual = false)
    {
        if (View.CoreWebView2 is not { } core)
        {
            return false;
        }

        if (core.IsSuspended)
        {
            IsSleepingManually |= manual;
            SetAsleep(true);
            return true;
        }

        try
        {
            // Pide al motor que suelte memoria antes de congelar la página
            core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            if (await core.TrySuspendAsync())
            {
                IsSleepingManually = manual;
                SetAsleep(true);
                return true;
            }
        }
        catch (InvalidOperationException)
        {
            // WebView2 no permite suspender una vista visible; se reintenta en la siguiente pasada
        }

        core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        return false;
    }

    public void Resume()
    {
        IsSleepingManually = false;
        if (View.CoreWebView2 is { } core)
        {
            if (core.IsSuspended)
            {
                core.Resume();
            }

            if (IsAsleep)
            {
                core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
            }
        }

        SetAsleep(false);
    }

    private void SetAsleep(bool asleep)
    {
        if (IsAsleep == asleep)
        {
            return;
        }

        IsAsleep = asleep;
        SleepStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ClearCacheAsync()
    {
        if (View.CoreWebView2 is not { } core)
        {
            return;
        }

        try
        {
            // Solo archivos temporales: cookies y almacenamiento local se conservan para no cerrar la sesión
            await core.Profile.ClearBrowsingDataAsync(
                CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage);
        }
        catch (Exception ex)
        {
            Log.Error($"Clear cache {Account.Id}", ex);
        }
    }

    public void MarkProfileForDeletion()
    {
        try
        {
            View.CoreWebView2?.Profile.Delete();
        }
        catch (Exception ex)
        {
            // Si falla, ProfileCleanup borra la carpeta en el siguiente arranque
            Log.Error($"Delete profile {Account.Id}", ex);
        }
    }

    public void Dispose()
    {
        _titleTimer.Stop();
        View.Dispose();
    }

    private void ApplyColorScheme(CoreWebView2 core) =>
        core.Profile.PreferredColorScheme = _colorScheme switch
        {
            ThemePreference.Light => CoreWebView2PreferredColorScheme.Light,
            ThemePreference.Dark => CoreWebView2PreferredColorScheme.Dark,
            _ => CoreWebView2PreferredColorScheme.Auto,
        };

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (LinkPolicy.TryGetExternalTarget(e.Uri, out var target))
        {
            // Nunca se navega fuera del correo en la vista principal: se abre aparte
            e.Cancel = true;
            // Una navegación lanzada por script sin intervención del usuario no debe abrir nada
            if (e.IsUserInitiated || e.IsRedirected)
            {
                LinkRouter.Open(target, _environment, Account.ProfileName);
            }

            return;
        }

        _notifyAfterUtc = DateTime.MaxValue;
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _notifyAfterUtc = DateTime.UtcNow + NotificationGracePeriod;
        if (e.IsSuccess)
        {
            LastLoadedUtc = DateTime.UtcNow;
        }
    }

    private void OnDocumentTitleChanged(object? sender, object e)
    {
        _pendingUnread = UnreadParser.Parse(View.CoreWebView2?.DocumentTitle);
        _titleTimer.Stop();
        _titleTimer.Start();
    }

    private void OnTitleSettled(object? sender, EventArgs e)
    {
        _titleTimer.Stop();
        if (_pendingUnread == Unread)
        {
            return;
        }

        var previous = Unread;
        Unread = _pendingUnread;
        var canNotify = Unread > previous && DateTime.UtcNow >= _notifyAfterUtc;
        UnreadChanged?.Invoke(this, new UnreadChangedEventArgs(previous, Unread, canNotify));
    }

    private async void OnFaviconChanged(object? sender, object e)
    {
        if (View.CoreWebView2 is { } core)
        {
            await ProviderIcons.TryCaptureAsync(core, Account.Provider);
        }
    }
}
