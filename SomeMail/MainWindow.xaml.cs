using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using SomeMail.Models;
using SomeMail.Services;
using SomeMail.ViewModels;
using SomeMail.Views;

namespace SomeMail;

public partial class MainWindow : Window
{
    // Ancho del contenido de la barra, sin contar su margen exterior
    private const double ExpandedSidebarWidth = 216;
    private const double CompactSidebarWidth = 76;
    private static readonly Duration SidebarAnimationDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan MaintenanceInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SuspendAfter = TimeSpan.FromMinutes(15);

    private readonly AccountStore _store = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly AppSettings _settings;
    private readonly ObservableCollection<AccountItem> _items = [];
    private readonly Dictionary<string, MailSession> _sessions = [];
    private readonly NotificationService _notifications = new();
    private readonly TrayService _tray = new();
    private readonly GlobalHotkey _hotkey;
    private readonly DispatcherTimer _maintenanceTimer = new() { Interval = MaintenanceInterval };

    // El zoom con Ctrl + rueda dispara muchos eventos seguidos: se guarda una vez al terminar
    private readonly DispatcherTimer _saveAccountsTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private CoreWebView2Environment? _environment;
    private SettingsView? _settingsView;
    private AccountItem? _selectionBeforeSettings;
    private bool _isSettingsOpen;
    private bool _hotkeyAvailable = true;
    private bool _allowClose;
    private WindowState _stateBeforeMinimize = WindowState.Normal;

    public MainWindow()
    {
        InitializeComponent();
        Icon = IconFactory.WindowIcon;
        AccountList.ItemsSource = _items;
        _settings = _settingsStore.Load();
        _hotkey = new GlobalHotkey(this);
        _hotkey.Pressed += ToggleVisibility;
        ApplySidebarMode(_settings.SidebarCollapsed, animate: false);
        ApplySettings();
        if (_settings.WindowPlacement?.Maximized == true)
        {
            WindowState = WindowState.Maximized;
            _stateBeforeMinimize = WindowState.Maximized;
        }

        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Minimized)
            {
                _stateBeforeMinimize = WindowState;
            }
        };

        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
        _tray.OpenRequested += (_, _) => ShowFromBackground();
        _tray.ExitRequested += (_, _) => ExitApplication();
        _notifications.AccountActivated += id => Dispatcher.BeginInvoke(() =>
        {
            ShowFromBackground();
            SelectAccount(id);
        });
        ProviderIcons.Updated += OnProviderIconUpdated;
        Loc.Changed += OnLanguageChanged;
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        _maintenanceTimer.Tick += async (_, _) => await RunMaintenanceAsync();
        _saveAccountsTimer.Tick += (_, _) =>
        {
            _saveAccountsTimer.Stop();
            SaveAccounts();
        };
    }

    // Arranque con Windows: la ventana se muestra minimizada un instante para que se creen
    // las vistas web (necesitan una ventana real) y se esconde en la bandeja al cargar
    public bool StartHidden { get; set; }

    public void ShowFromBackground()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _stateBeforeMinimize;
        }

        WindowActivation.BringToFront(this);
    }

    public void AllowClose() => _allowClose = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_settings.WindowPlacement is { } placement)
        {
            WindowPlacementService.TryRestore(this, placement);
        }
    }

    // Con la ventana oculta no se guarda: ya se guardó al ocultarla, y si arrancó oculta
    // con Windows no ha cambiado
    private void SaveWindowPlacement()
    {
        if (!IsVisible || WindowPlacementService.Capture(this) is not { } placement)
        {
            return;
        }

        _settings.WindowPlacement = placement;
        _settingsStore.Save(_settings);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        SaveWindowPlacement();
        if (_allowClose)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        if (_settings.CloseAction == CloseAction.Exit)
        {
            Dispatcher.BeginInvoke(ExitApplication);
        }
        else
        {
            Hide();
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (StartHidden)
        {
            StartHidden = false;
            Hide();
            WindowState = _stateBeforeMinimize;
        }
        else
        {
            WindowActivation.BringToFront(this);
        }

        var accounts = _store.Load();
        // Antes de crear el entorno: después WebView2 bloquea los archivos de los perfiles
        ProfileCleanup.RemoveOrphanedProfiles(accounts);

        try
        {
            _environment = await CoreWebView2Environment.CreateAsync(null, AppPaths.WebViewDataDir);
        }
        catch (Exception ex)
        {
            Log.Error("Create WebView2 environment", ex);
            MessageBox.Show(this, Loc.Get("Error.WebViewStart"), "SomeMail",
                MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApplication();
            return;
        }

        var sessions = accounts.Select(AddSession).ToList();
        UpdateEmptyState();
        if (_items.Count > 0)
        {
            AccountList.SelectedIndex = 0;
        }

        _maintenanceTimer.Start();
        await Task.WhenAll(sessions.Select(s => s.InitializeAsync()));
    }

    private MailSession AddSession(Account account)
    {
        var session = new MailSession(account, _environment!);
        session.SetColorScheme(_settings.ThemeMode);
        session.UnreadChanged += OnUnreadChanged;
        _sessions[account.Id] = session;
        ViewHost.Children.Add(session.View);

        var item = new AccountItem(account, ProviderIcons.Get(account.Provider))
        {
            CustomIcon = AccountIcons.Load(account.Id),
        };
        item.PropertyChanged += OnAccountItemPropertyChanged;
        session.ZoomChanged += (_, zoom) => item.ZoomFactor = zoom;
        session.SleepStateChanged += (_, _) => item.IsAsleep = session.IsAsleep;
        _items.Add(item);
        return session;
    }

    private void OnAccountItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AccountItem.NotificationsMuted) or nameof(AccountItem.ZoomFactor))
        {
            _saveAccountsTimer.Stop();
            _saveAccountsTimer.Start();
        }
    }

    private void OnAccountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = AccountList.SelectedItem as AccountItem;
        if (selected is not null && _isSettingsOpen)
        {
            CloseSettings(restoreSelection: false);
        }

        foreach (var (id, session) in _sessions)
        {
            session.SetShown(id == selected?.Account.Id);
        }

        if (selected is not null)
        {
            _sessions[selected.Account.Id].View.Focus();
        }

        UpdateEmptyState();
    }

    private void SelectAccount(string accountId)
    {
        var item = _items.FirstOrDefault(i => i.Account.Id == accountId);
        if (item is not null)
        {
            AccountList.SelectedItem = item;
        }
    }

    private void OnUnreadChanged(object? sender, UnreadChangedEventArgs e)
    {
        if (sender is not MailSession session)
        {
            return;
        }

        var item = _items.FirstOrDefault(i => i.Account.Id == session.Account.Id);
        if (item is null)
        {
            return;
        }

        item.Unread = e.Current;
        UpdateUnreadTotal();

        // Si ya estás mirando esa cuenta, la notificación sobra
        var isLookingAtIt = IsVisible && IsActive && AccountList.SelectedItem == item;
        if (e.CanNotify && !isLookingAtIt && !item.NotificationsMuted)
        {
            _notifications.ShowNewMail(session.Account, e.Current, e.Current - e.Previous,
                silent: _settings.NotificationSound == NotificationSound.Silent);
        }
    }

    private void UpdateUnreadTotal()
    {
        var total = _settings.ShowUnreadCount ? _items.Sum(i => i.Unread) : 0;
        Taskbar.Overlay = total > 0 ? IconFactory.CreateTaskbarBadge(total) : null;
        Taskbar.Description = total > 0 ? Loc.Format("Unread.Count", total) : "";
        Title = total > 0 ? $"SomeMail ({total})" : "SomeMail";
        _tray.SetUnreadTotal(total);
    }

    private void OnProviderIconUpdated(MailProvider provider)
    {
        var icon = ProviderIcons.Get(provider);
        foreach (var item in _items.Where(i => i.Account.Provider == provider))
        {
            item.Icon = icon;
        }
    }

    private async void OnAddAccountClick(object sender, RoutedEventArgs e)
    {
        if (_environment is null)
        {
            return;
        }

        var dialog = AccountDialog.ForNewAccount(this);
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var account = new Account { Name = dialog.AccountName, Provider = dialog.Provider };
        var session = AddSession(account);
        ApplyIconChange(_items[^1], dialog);
        SaveAccounts();
        UpdateEmptyState();
        AccountList.SelectedItem = _items[^1];
        await session.InitializeAsync();
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is { } item)
        {
            _sessions[item.Account.Id].Reload();
        }
    }

    private async void OnSleepClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is { } item)
        {
            await SleepAccountAsync(item);
        }
    }

    private async void OnSleepToggleClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is not { } item)
        {
            return;
        }

        if (item.IsAsleep)
        {
            _sessions[item.Account.Id].Resume();
            AccountList.SelectedItem = item;
        }
        else
        {
            await SleepAccountAsync(item);
        }
    }

    private void OnWakeClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is { } item)
        {
            _sessions[item.Account.Id].Resume();
        }
    }

    private async Task SleepAccountAsync(AccountItem item)
    {
        if (!_sessions.TryGetValue(item.Account.Id, out var session))
        {
            return;
        }

        if (_selectionBeforeSettings == item)
        {
            _selectionBeforeSettings = NextAwakeItem(item);
        }

        if (AccountList.SelectedItem == item)
        {
            AccountList.SelectedItem = NextAwakeItem(item);
            // WebView2 rechaza suspender una vista visible: se espera a que se aplique la ocultación
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
        }

        if (!await session.TrySuspendAsync(manual: true))
        {
            await Task.Delay(500);
            await session.TrySuspendAsync(manual: true);
        }
    }

    private AccountItem? NextAwakeItem(AccountItem current)
    {
        var index = _items.IndexOf(current);
        for (var offset = 1; offset < _items.Count; offset++)
        {
            var candidate = _items[(index + offset) % _items.Count];
            if (!candidate.IsAsleep)
            {
                return candidate;
            }
        }

        return null;
    }

    private void OnResetZoomClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is { } item)
        {
            ResetZoom(item);
        }
    }

    private void ResetZoom(AccountItem item) => _sessions[item.Account.Id].ResetZoom();

    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is not { } item)
        {
            return;
        }

        var dialog = AccountDialog.ForEdit(this, item.Account, item.CustomIcon);
        if (dialog.ShowDialog() == true)
        {
            item.Name = dialog.AccountName;
            ApplyIconChange(item, dialog);
            SaveAccounts();
        }
    }

    private static void ApplyIconChange(AccountItem item, AccountDialog dialog)
    {
        if (!dialog.IconChanged)
        {
            return;
        }

        if (dialog.CustomIcon is { } icon)
        {
            if (AccountIcons.TrySave(item.Account.Id, icon))
            {
                item.CustomIcon = icon;
            }
        }
        else
        {
            AccountIcons.Delete(item.Account.Id);
            item.CustomIcon = null;
        }
    }

    private void OnMoveUpClick(object sender, RoutedEventArgs e) => MoveItem(sender, -1);

    private void OnMoveDownClick(object sender, RoutedEventArgs e) => MoveItem(sender, +1);

    private void MoveItem(object sender, int offset)
    {
        if (ItemFrom(sender) is not { } item)
        {
            return;
        }

        var index = _items.IndexOf(item);
        var target = index + offset;
        if (target < 0 || target >= _items.Count)
        {
            return;
        }

        _items.Move(index, target);
        SaveAccounts();
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is not { } item)
        {
            return;
        }

        var confirmed = ConfirmDialog.Ask(
            this,
            Loc.Format("Delete.Title", item.Name),
            Loc.Get("Delete.Body"),
            Loc.Get("Delete.Confirm"));
        if (!confirmed)
        {
            return;
        }

        var index = _items.IndexOf(item);
        var session = _sessions[item.Account.Id];
        session.MarkProfileForDeletion();
        AccountIcons.Delete(item.Account.Id);
        ViewHost.Children.Remove(session.View);
        session.Dispose();
        _sessions.Remove(item.Account.Id);
        item.PropertyChanged -= OnAccountItemPropertyChanged;
        _items.Remove(item);
        if (_selectionBeforeSettings == item)
        {
            _selectionBeforeSettings = null;
        }

        SaveAccounts();
        UpdateUnreadTotal();
        UpdateEmptyState();
        if (_items.Count > 0 && !_isSettingsOpen)
        {
            AccountList.SelectedIndex = Math.Min(index, _items.Count - 1);
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_isSettingsOpen)
        {
            CloseSettings(restoreSelection: true);
        }
        else
        {
            OpenSettings();
        }
    }

    // El panel ocupa el sitio del correo: las vistas web se ocultan porque, al ser ventanas
    // nativas, siempre se pintarían por encima de cualquier contenido WPF
    private void OpenSettings()
    {
        if (_settingsView is null)
        {
            _settingsView = new SettingsView(_settings, _items);
            _settingsView.SettingsChanged += (_, _) => ApplySettings();
            _settingsView.ResetZoomRequested += ResetZoom;
            _settingsView.ClearCacheRequested += ClearCacheAsync;
            SettingsHost.Content = _settingsView;
        }

        _settingsView.SetHotkeyAvailable(_hotkeyAvailable);
        _selectionBeforeSettings = AccountList.SelectedItem as AccountItem;
        _isSettingsOpen = true;
        SettingsHost.Visibility = Visibility.Visible;
        AccountList.SelectedItem = null;
        UpdateEmptyState();
    }

    private void CloseSettings(bool restoreSelection)
    {
        _isSettingsOpen = false;
        SettingsHost.Visibility = Visibility.Collapsed;
        UpdateEmptyState();
        if (restoreSelection)
        {
            AccountList.SelectedItem = _selectionBeforeSettings is { } previous && _items.Contains(previous)
                ? previous
                : _items.FirstOrDefault(i => !i.IsAsleep);
        }
    }

    private void ApplySettings()
    {
        ThemeService.Apply(_settings);
        LinkRouter.Target = _settings.ExternalLinks;

        _hotkeyAvailable = _hotkey.SetEnabled(_settings.GlobalHotkeyEnabled);
        _settingsView?.SetHotkeyAvailable(_hotkeyAvailable);

        foreach (var session in _sessions.Values)
        {
            session.SetColorScheme(_settings.ThemeMode);
            if (!_settings.SuspendBackgroundAccounts && !session.IsSleepingManually)
            {
                session.Resume();
            }
        }

        UpdateUnreadTotal();
        _settingsStore.Save(_settings);
    }

    private void OnLanguageChanged()
    {
        _tray.RefreshTexts();
        UpdateUnreadTotal();
        foreach (var item in _items)
        {
            item.RefreshLocalizedText();
        }
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        // Cambio de modo claro/oscuro de Windows: el fondo de los temas depende de él
        if (e.Category == UserPreferenceCategory.General && _settings.ThemeMode == ThemePreference.System)
        {
            Dispatcher.BeginInvoke(() => ThemeService.Apply(_settings));
        }
    }

    private async Task ClearCacheAsync()
    {
        foreach (var session in _sessions.Values)
        {
            await session.ClearCacheAsync();
        }
    }

    private async Task RunMaintenanceAsync()
    {
        var selectedId = (AccountList.SelectedItem as AccountItem)?.Account.Id;
        var userIsWatching = IsVisible && IsActive;
        var now = DateTime.UtcNow;

        foreach (var (id, session) in _sessions)
        {
            var inUse = userIsWatching && id == selectedId;
            if (_settings.AutoReloadHours > 0 && !inUse
                && now - session.LastLoadedUtc > TimeSpan.FromHours(_settings.AutoReloadHours))
            {
                session.Reload();
            }

            if (_settings.SuspendBackgroundAccounts && id != selectedId
                && session.HiddenSinceUtc is { } hiddenSince && now - hiddenSince > SuspendAfter)
            {
                await session.TrySuspendAsync();
            }
        }
    }

    private void ToggleVisibility()
    {
        if (IsVisible && IsActive && WindowState != WindowState.Minimized)
        {
            SaveWindowPlacement();
            Hide();
        }
        else
        {
            ShowFromBackground();
        }
    }

    private void OnToggleSidebarClick(object sender, RoutedEventArgs e)
    {
        _settings.SidebarCollapsed = !_settings.SidebarCollapsed;
        ApplySidebarMode(_settings.SidebarCollapsed, animate: true);
        _settingsStore.Save(_settings);
    }

    private void ApplySidebarMode(bool collapsed, bool animate)
    {
        ToggleSidebarButton.SetResourceReference(ToolTipProperty, collapsed ? "L.Sidebar.Expand" : "L.Sidebar.Collapse");
        var targetWidth = collapsed ? CompactSidebarWidth : ExpandedSidebarWidth;

        // Durante la animación se usa siempre el modo compacto: los textos no caben en los anchos
        // intermedios y se verían cortados; al expandir, los textos aparecen cuando termina.
        SetSidebarContentCompact(true);

        // Respeta la opción de Windows "Mostrar animaciones"
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            Sidebar.BeginAnimation(WidthProperty, null);
            Sidebar.Width = targetWidth;
            SetSidebarContentCompact(collapsed);
            return;
        }

        var animation = new DoubleAnimation(targetWidth, SidebarAnimationDuration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        };
        if (!collapsed)
        {
            animation.Completed += (_, _) =>
            {
                // Si se volvió a pulsar durante la animación, ya no toca expandir
                if (!_settings.SidebarCollapsed)
                {
                    SetSidebarContentCompact(false);
                }
            };
        }

        Sidebar.BeginAnimation(WidthProperty, animation);
    }

    private void SetSidebarContentCompact(bool compact)
    {
        Sidebar.Margin = compact ? new Thickness(4, 8, 4, 12) : new Thickness(8, 8, 8, 12);
        AccountList.ItemTemplate = (DataTemplate)FindResource(compact ? "CompactAccountTemplate" : "ExpandedAccountTemplate");

        SidebarTitle.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarHeader.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;

        SetSidebarButtonCompact(AddAccountButton, AddAccountLabel, compact);
        SetSidebarButtonCompact(SettingsButton, SettingsLabel, compact);
    }

    // En modo compacto es un icono suelto: botón cuadrado del mismo tamaño que el de plegar
    private static void SetSidebarButtonCompact(Button button, UIElement label, bool compact)
    {
        label.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        button.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        button.Width = compact ? 40 : double.NaN;
        button.Height = compact ? 40 : double.NaN;
        button.Padding = compact ? new Thickness(0) : new Thickness(14, 9, 14, 9);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+1..9 salta a la cuenta N
        if (Keyboard.Modifiers != ModifierKeys.Control || e.Key < Key.D1 || e.Key > Key.D9)
        {
            return;
        }

        var index = e.Key - Key.D1;
        if (index < _items.Count)
        {
            AccountList.SelectedIndex = index;
            e.Handled = true;
        }
    }

    private void SaveAccounts()
    {
        try
        {
            _store.Save(_items.Select(i => i.Account));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Save accounts", ex);
            MessageBox.Show(this, Loc.Get("Error.SaveAccounts"), "SomeMail",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateEmptyState()
    {
        EmptyState.Visibility = _items.Count == 0 && !_isSettingsOpen ? Visibility.Visible : Visibility.Collapsed;
        AllAsleepState.Visibility = _items.Count > 0 && !_isSettingsOpen && AccountList.SelectedItem is null
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ExitApplication()
    {
        _allowClose = true;
        if (_saveAccountsTimer.IsEnabled)
        {
            _saveAccountsTimer.Stop();
            SaveAccounts();
        }

        _maintenanceTimer.Stop();
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        _settingsView?.Detach();
        _hotkey.Dispose();
        _tray.Dispose();
        _notifications.Dispose();
        foreach (var session in _sessions.Values)
        {
            session.Dispose();
        }

        Close();
        Application.Current.Shutdown();
    }

    private static AccountItem? ItemFrom(object sender) => (sender as FrameworkElement)?.DataContext as AccountItem;
}
