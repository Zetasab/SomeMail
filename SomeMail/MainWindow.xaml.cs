using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(12);
    // Al arrancar se espera un poco para no competir con la carga de las cuentas
    private static readonly TimeSpan FirstUpdateCheckDelay = TimeSpan.FromSeconds(20);

    private readonly AccountStore _store = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly AppSettings _settings;
    private readonly ObservableCollection<AccountItem> _items = [];
    private readonly Dictionary<string, MailSession> _sessions = [];
    private readonly Dictionary<string, AiComposePanel> _aiPanels = [];
    private readonly NotificationService _notifications = new();
    private readonly TrayService _tray = new();
    private readonly GlobalHotkey _hotkey;
    private readonly DispatcherTimer _maintenanceTimer = new() { Interval = MaintenanceInterval };
    private readonly DispatcherTimer _updateTimer = new() { Interval = UpdateCheckInterval };

    // El zoom con Ctrl + rueda dispara muchos eventos seguidos: se guarda una vez al terminar
    private readonly DispatcherTimer _saveAccountsTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private CoreWebView2Environment? _environment;
    private SettingsView? _settingsView;
    private AccountItem? _selectionBeforeSettings;
    private bool _isSettingsOpen;
    private bool _hotkeyAvailable = true;
    private Version? _updateShownInSettings;
    private bool _allowClose;
    private AccountsLayout? _appliedLayout;
    private readonly ItemsPanelTemplate _sidebarItemsPanel;
    private WindowState _stateBeforeMinimize = WindowState.Normal;

    public MainWindow()
    {
        InitializeComponent();
        Icon = IconFactory.WindowIcon;
        AccountList.ItemsSource = _items;
        _sidebarItemsPanel = AccountList.ItemsPanel;
        _settings = _settingsStore.Load();
        // ApplySettings guarda los ajustes, así que los perfiles de ejemplo quedan creados una sola vez
        AiProfiles.EnsureExamples(_settings);
        _hotkey = new GlobalHotkey(this);
        _hotkey.Pressed += ToggleVisibility;
        // ApplySettings también coloca la lista de cuentas (barra lateral o pestañas)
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
        _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
        UpdateService.Changed += OnUpdateAvailabilityChanged;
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
        _updateTimer.Start();
        _ = CheckForUpdatesSoonAsync();
        await Task.WhenAll(sessions.Select(s => s.InitializeAsync()));
    }

    private async Task CheckForUpdatesSoonAsync()
    {
        await Task.Delay(FirstUpdateCheckDelay);
        await CheckForUpdatesAsync();
    }

    // Solo la comprobación automática avisa con notificación, y una sola vez por versión
    private async Task CheckForUpdatesAsync()
    {
        if (!_settings.CheckForUpdates || await UpdateService.CheckAsync() != true
            || UpdateService.Available is not { } update)
        {
            return;
        }

        var version = update.Version.ToString();
        if (_settings.UpdateNotifiedVersion == version)
        {
            return;
        }

        _notifications.ShowUpdate(update);
        _settings.UpdateNotifiedVersion = version;
        _settingsStore.Save(_settings);
    }

    private void OnUpdateAvailabilityChanged()
    {
        var count = UpdateService.Available is null ? 0 : 1;
        AlertsBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AlertsCount.Text = count.ToString();
    }

    // El menú se crea al abrirlo para que refleje las alertas y el idioma del momento.
    // Es un popup, así que se pinta por encima de las vistas web
    private void OnAlertsClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = AlertsButton,
            Placement = IsTabsLayout
                ? System.Windows.Controls.Primitives.PlacementMode.Bottom
                : System.Windows.Controls.Primitives.PlacementMode.Right,
        };

        if (UpdateService.Available is { } update)
        {
            var icon = new TextBlock { Text = "\uE896", FontFamily = (FontFamily)FindResource("IconFont") };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            var download = new MenuItem
            {
                Header = AlertHeader(Loc.Format("Alerts.UpdateTitle", update.Version), Loc.Get("Alerts.UpdateBody")),
                Icon = icon,
            };
            download.Click += (_, _) => OpenUrl(update.ReleaseUrl);
            menu.Items.Add(download);

            var details = new MenuItem { Header = Loc.Get("Alerts.UpdateDetails") };
            details.Click += (_, _) =>
            {
                if (!_isSettingsOpen)
                {
                    OpenSettings();
                }

                _settingsView?.ShowAboutPage();
            };
            menu.Items.Add(details);
        }
        else
        {
            menu.Items.Add(new MenuItem { Header = Loc.Get("Alerts.None"), IsEnabled = false });
        }

        menu.IsOpen = true;
    }

    private static StackPanel AlertHeader(string title, string body) => new()
    {
        Children =
        {
            new TextBlock { Text = title, FontWeight = FontWeights.SemiBold },
            new TextBlock { Text = body, FontSize = 12, Opacity = 0.75, Margin = new Thickness(0, 2, 0, 0) },
        },
    };

    private static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("Open url", ex);
        }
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
        session.PageStateChanged += (_, _) => UpdateAiStrip();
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
            AccountList.ScrollIntoView(selected);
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
        if (_aiPanels.Remove(item.Account.Id, out var aiPanel))
        {
            aiPanel.Detach();
        }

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
            _settingsView.OpenClaudeWebRequested += () =>
                _environment is null ? Task.CompletedTask : ClaudeWebWindow.ShowAsync(_environment);
            SettingsHost.Content = _settingsView;
        }

        _settingsView.SetHotkeyAvailable(_hotkeyAvailable);
        // Con una versión nueva, la primera vez que se abre Configuración se va directo a Acerca de
        if (UpdateService.Available is { } update && update.Version != _updateShownInSettings)
        {
            _updateShownInSettings = update.Version;
            _settingsView.ShowAboutPage();
        }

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
        if (_appliedLayout != _settings.AccountsLayout)
        {
            ApplyAccountsLayout();
        }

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

        UpdateAiStrip();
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

    private bool IsTabsLayout => _appliedLayout == AccountsLayout.Tabs;

    // Misma DockPanel y misma ListBox en los dos modos: solo cambian su sitio en la rejilla, el acoplado
    // de los botones y el panel/plantillas de la lista, así la selección y los eventos se conservan
    private void ApplyAccountsLayout()
    {
        _appliedLayout = _settings.AccountsLayout;
        var tabs = IsTabsLayout;

        Grid.SetRowSpan(Sidebar, tabs ? 1 : 2);
        Grid.SetColumnSpan(Sidebar, tabs ? 2 : 1);
        Grid.SetRow(ContentArea, tabs ? 1 : 0);
        Grid.SetRowSpan(ContentArea, tabs ? 1 : 2);
        Grid.SetColumn(ContentArea, tabs ? 0 : 1);
        Grid.SetColumnSpan(ContentArea, tabs ? 2 : 1);
        // El margen derecho lo ponen la franja de IA y su panel, que van a la derecha del correo
        var top = tabs ? 0 : 8;
        ContentFrame.Margin = new Thickness(tabs ? 8 : 0, top, 0, 8);
        AiStrip.Margin = new Thickness(6, top, 8, 8);
        AiPanelHost.Margin = new Thickness(0, top, 8, 8);
        AiResizeThumb.Margin = new Thickness(0, top, 0, 8);

        DockPanel.SetDock(SidebarHeader, tabs ? Dock.Left : Dock.Top);
        DockPanel.SetDock(SettingsButton, tabs ? Dock.Right : Dock.Bottom);
        DockPanel.SetDock(AddAccountButton, tabs ? Dock.Right : Dock.Bottom);
        DockPanel.SetDock(AlertsButton, tabs ? Dock.Right : Dock.Bottom);

        AccountList.ItemsPanel = tabs
            ? (ItemsPanelTemplate)FindResource("TabsItemsPanel")
            : _sidebarItemsPanel;
        AccountList.ItemContainerStyle = tabs ? (Style)FindResource("TabItemStyle") : null;
        // Sin barra visible: en una franja tan baja taparía las pestañas; se desplaza con la rueda
        ScrollViewer.SetHorizontalScrollBarVisibility(AccountList, tabs ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(AccountList, tabs ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto);

        AllAsleepBody.SetResourceReference(TextBlock.TextProperty, tabs ? "L.AllAsleep.BodyTabs" : "L.AllAsleep.Body");
        ApplySidebarMode(_settings.SidebarCollapsed, animate: false);
    }

    private void ApplySidebarMode(bool collapsed, bool animate)
    {
        if (IsTabsLayout)
        {
            ToggleSidebarButton.SetResourceReference(ToolTipProperty, collapsed ? "L.Tabs.Expand" : "L.Tabs.Compact");
            Sidebar.BeginAnimation(WidthProperty, null);
            Sidebar.Width = double.NaN;
            SetTabsContentCompact(collapsed);
            return;
        }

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
                if (!_settings.SidebarCollapsed && !IsTabsLayout)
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
        SidebarHeader.Margin = new Thickness(0, 0, 0, 8);

        SetSidebarButtonCompact(AddAccountButton, AddAccountLabel, compact);
        SetSidebarButtonCompact(SettingsButton, SettingsLabel, compact);
        SetSidebarButtonCompact(AlertsButton, AlertsLabel, compact);
        AlertsButton.Margin = new Thickness(0, 8, 0, 0);
        AddAccountButton.Margin = new Thickness(0, 2, 0, 0);
        SettingsButton.Margin = new Thickness(0, 2, 0, 0);
    }

    // En pestañas los botones de añadir y configuración son siempre iconos sueltos, como en un navegador
    private void SetTabsContentCompact(bool compact)
    {
        Sidebar.Margin = new Thickness(8, 6, 8, 6);
        AccountList.ItemTemplate = (DataTemplate)FindResource(compact ? "TabCompactAccountTemplate" : "TabAccountTemplate");

        SidebarTitle.Visibility = Visibility.Collapsed;
        SidebarHeader.HorizontalAlignment = HorizontalAlignment.Left;
        SidebarHeader.Margin = new Thickness(0, 0, 6, 0);

        SetSidebarButtonCompact(AddAccountButton, AddAccountLabel, compact: true);
        SetSidebarButtonCompact(SettingsButton, SettingsLabel, compact: true);
        SetSidebarButtonCompact(AlertsButton, AlertsLabel, compact: true);
        AlertsButton.Margin = new Thickness(6, 0, 0, 0);
        AddAccountButton.Margin = new Thickness(2, 0, 0, 0);
        SettingsButton.Margin = new Thickness(2, 0, 0, 0);
    }

    private void OnAccountMenuOpened(object sender, RoutedEventArgs e)
    {
        foreach (var menuItem in ((ContextMenu)sender).Items.OfType<MenuItem>())
        {
            var key = (menuItem.Tag as string, IsTabsLayout) switch
            {
                ("MoveUp", true) => "L.Account.MoveLeft",
                ("MoveUp", false) => "L.Account.MoveUp",
                ("MoveDown", true) => "L.Account.MoveRight",
                ("MoveDown", false) => "L.Account.MoveDown",
                _ => null,
            };
            if (key is not null)
            {
                menuItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, key);
            }
        }
    }

    // Con la lista en horizontal la rueda no desplaza nada por sí sola: se traduce a desplazamiento lateral
    private void OnAccountListMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!IsTabsLayout || FindDescendant<ScrollViewer>(AccountList) is not { } scroller)
        {
            return;
        }

        scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                return match;
            }

            if (FindDescendant<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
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
        UpdateAiPanel();
    }

    private MailSession? SelectedSession =>
        !_isSettingsOpen && AccountList.SelectedItem is AccountItem item && _sessions.TryGetValue(item.Account.Id, out var session)
            ? session
            : null;

    // "Nuevo correo con IA" abre o cierra el panel de esa cuenta; cada cuenta tiene el suyo con su conversación
    private void OnAiComposeClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is not { } session)
        {
            return;
        }

        var panel = GetAiPanel(session);

        // Si estaba en "Explicar" o contestando, pasa a un correo nuevo en vez de cerrarse
        panel.IsOpen = !(panel.IsOpen && panel.IsComposeTabSelected && !panel.IsReplying);
        panel.StartNew();
        UpdateAiPanel();
        if (panel.IsOpen)
        {
            panel.FocusInput();
        }
    }

    // "Contestar con IA": redactar teniendo en cuenta el correo abierto, y al insertar se pulsa "Responder"
    private async void OnAiReplyClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is not { } session)
        {
            return;
        }

        var mail = await session.ReadOpenMailAsync();
        if (mail is null)
        {
            UpdateAiStrip();
            return;
        }

        var panel = GetAiPanel(session);
        panel.IsOpen = true;
        UpdateAiPanel();
        panel.StartReply(mail);
    }

    private async void OnSignatureClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is not { } session || _settings.Signatures.Count == 0)
        {
            return;
        }

        if (_settings.Signatures.Count == 1)
        {
            await InsertSignatureAsync(session, _settings.Signatures[0]);
            return;
        }

        // Con varias firmas se elige en un menú junto al botón
        var menu = new ContextMenu { PlacementTarget = SignatureButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Left };
        foreach (var signature in _settings.Signatures)
        {
            var item = new MenuItem { Header = signature.Name, ToolTip = signature.Text };
            item.Click += async (_, _) => await InsertSignatureAsync(session, signature);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private async Task InsertSignatureAsync(MailSession session, MailSignature signature)
    {
        if (!await session.InsertSignatureAsync(signature.Text))
        {
            MessageBox.Show(this, Loc.Get("Ai.SignatureFailed"), "SomeMail", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        session.View.Focus();
    }

    private async void OnAiExplainClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is not { } session)
        {
            return;
        }

        var mail = await session.ReadOpenMailAsync();
        if (mail is null)
        {
            UpdateAiStrip();
            return;
        }

        var panel = GetAiPanel(session);

        // Pulsarlo otra vez con la explicación de ese mismo correo a la vista cierra el panel
        if (panel.IsOpen && !panel.IsComposeTabSelected && panel.ExplainedMail == mail)
        {
            panel.IsOpen = false;
            UpdateAiPanel();
            return;
        }

        panel.IsOpen = true;
        UpdateAiPanel();
        await panel.ExplainAsync(mail);
    }

    private AiComposePanel GetAiPanel(MailSession session)
    {
        if (!_aiPanels.TryGetValue(session.Account.Id, out var panel))
        {
            panel = new AiComposePanel(_settings, _environment!, () => _settingsStore.Save(_settings), session);
            panel.CloseRequested += (_, _) =>
            {
                panel.IsOpen = false;
                UpdateAiPanel();
                panel.Session.View.Focus();
            };
            _aiPanels[session.Account.Id] = panel;
        }

        return panel;
    }

    private void UpdateAiStrip()
    {
        var session = SelectedSession;
        AiStrip.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        AiComposeButton.ToolTip = Loc.Get("Ai.Button");
        AiExplainButton.IsEnabled = session?.IsMailOpen == true;
        AiExplainButton.ToolTip = Loc.Get(AiExplainButton.IsEnabled ? "Ai.Explain" : "Ai.ExplainDisabled");
        AiReplyButton.IsEnabled = AiExplainButton.IsEnabled;
        AiReplyButton.ToolTip = Loc.Get(AiReplyButton.IsEnabled ? "Ai.Reply" : "Ai.ReplyDisabled");
        var hasSignatures = _settings.Signatures.Count > 0;
        SignatureButton.IsEnabled = hasSignatures && session?.IsComposing == true;
        SignatureButton.ToolTip = Loc.Get(!hasSignatures ? "Ai.SignatureNone" : SignatureButton.IsEnabled ? "Ai.Signature" : "Ai.SignatureDisabled");
    }

    private AiComposePanel? _shownAiPanel;
    private int _aiAnimation;
    private static readonly TimeSpan AiAnimationDuration = TimeSpan.FromMilliseconds(220);

    // Muestra el panel de la cuenta seleccionada si lo tenía abierto; en Configuración se oculta.
    // Al abrirse o cerrarse crece o encoge con una animación; al cambiar de cuenta se cambia sin animar.
    private void UpdateAiPanel()
    {
        UpdateAiStrip();
        var selected = SelectedSession;
        var panel = selected is not null && _aiPanels.TryGetValue(selected.Account.Id, out var p) && p.IsOpen ? p : null;
        panel?.Refresh();

        var wasShown = _shownAiPanel is not null;
        var animate = IsLoaded && IsVisible && wasShown != (panel is not null);
        _shownAiPanel = panel;

        if (panel is not null)
        {
            if (AiPanelHost.Child != panel)
            {
                AiPanelHost.Child = panel;
            }

            ShowAiPanel(animate);
        }
        else if (wasShown)
        {
            HideAiPanel(animate);
        }
    }

    private double AiPanelTargetWidth => Math.Max(300, _settings.AiPanelWidth);

    private void ShowAiPanel(bool animate)
    {
        var version = ++_aiAnimation;
        AiPanelHost.Visibility = Visibility.Visible;
        AiResizeThumb.Visibility = Visibility.Visible;
        var target = AiPanelTargetWidth;
        if (!animate)
        {
            FinishAiPanelOpen(target);
            return;
        }

        // Durante la animación el contenido tiene ya su ancho final y se va descubriendo, sin recolocarse
        var from = AiPanelHost.ActualWidth > 0 && AiPanelHost.IsVisible ? AiPanelHost.ActualWidth : 0;
        AiPanelColumn.MinWidth = 0;
        AiPanelColumn.Width = GridLength.Auto;
        if (AiPanelHost.Child is FrameworkElement child)
        {
            child.Width = target - AiPanelHost.Margin.Right - 2;
            child.HorizontalAlignment = HorizontalAlignment.Left;
        }

        var animation = new System.Windows.Media.Animation.DoubleAnimation(from, target - AiPanelHost.Margin.Right, AiAnimationDuration)
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
        };
        animation.Completed += (_, _) =>
        {
            if (version == _aiAnimation)
            {
                FinishAiPanelOpen(target);
            }
        };
        AiPanelHost.BeginAnimation(WidthProperty, animation);
    }

    private void FinishAiPanelOpen(double width)
    {
        AiPanelHost.BeginAnimation(WidthProperty, null);
        AiPanelHost.Width = double.NaN;
        if (AiPanelHost.Child is FrameworkElement child)
        {
            child.Width = double.NaN;
            child.HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        AiPanelColumn.MinWidth = 300;
        AiPanelColumn.Width = new GridLength(width);
    }

    private void HideAiPanel(bool animate)
    {
        var version = ++_aiAnimation;
        AiResizeThumb.Visibility = Visibility.Collapsed;
        if (!animate)
        {
            FinishAiPanelClose();
            return;
        }

        var from = AiPanelHost.ActualWidth;
        AiPanelColumn.MinWidth = 0;
        AiPanelColumn.Width = GridLength.Auto;
        if (AiPanelHost.Child is FrameworkElement child)
        {
            child.Width = Math.Max(0, from - 2);
            child.HorizontalAlignment = HorizontalAlignment.Left;
        }

        var animation = new System.Windows.Media.Animation.DoubleAnimation(from, 0, AiAnimationDuration)
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn },
        };
        animation.Completed += (_, _) =>
        {
            if (version == _aiAnimation)
            {
                FinishAiPanelClose();
            }
        };
        AiPanelHost.BeginAnimation(WidthProperty, animation);
    }

    private void FinishAiPanelClose()
    {
        AiPanelHost.BeginAnimation(WidthProperty, null);
        AiPanelHost.Width = double.NaN;
        AiPanelHost.Visibility = Visibility.Collapsed;
        if (AiPanelHost.Child is FrameworkElement child)
        {
            child.Width = double.NaN;
            child.HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        AiPanelHost.Child = null;
        AiPanelColumn.MinWidth = 0;
        AiPanelColumn.Width = new GridLength(0);
    }

    private void OnAiResizeDragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        var max = Math.Max(300, ContentArea.ActualWidth - AiStrip.ActualWidth - AiStrip.Margin.Left - AiStrip.Margin.Right - 320);
        var width = Math.Clamp(AiPanelColumn.ActualWidth - e.HorizontalChange, 300, max);
        AiPanelColumn.Width = new GridLength(width);
    }

    private void OnAiResizeDragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        _settings.AiPanelWidth = Math.Round(AiPanelColumn.ActualWidth);
        _settingsStore.Save(_settings);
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
        _updateTimer.Stop();
        UpdateService.Changed -= OnUpdateAvailabilityChanged;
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
