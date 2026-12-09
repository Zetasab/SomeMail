using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SomeMail.Services;
using SomeMail.ViewModels;

namespace SomeMail.Views;

public sealed record ThemePreview(Brush Background, Brush Foreground, Brush Accent);

public partial class SettingsView : UserControl
{
    private readonly AppSettings _settings;
    private readonly ObservableCollection<AccountItem> _accounts;
    private bool _isLoading = true;
    private bool _isUpdatingStartup = true;
    private readonly List<Action> _relabelCombos = [];

    public SettingsView(AppSettings settings, ObservableCollection<AccountItem> accounts)
    {
        InitializeComponent();
        _settings = settings;
        _accounts = accounts;
        AccountsList.ItemsSource = accounts;
        accounts.CollectionChanged += OnAccountsChanged;
        UpdateNoAccountsText();

        BindCombo(LanguageBox,
            [("Settings.LanguageSystem", AppLanguage.System), ("=Español", AppLanguage.Spanish), ("=English", AppLanguage.English)],
            settings.Language, value =>
            {
                settings.Language = value;
                Loc.Apply(value);
            });
        BindCombo(ThemeModeBox,
            [("Settings.ModeSystem", ThemePreference.System), ("Settings.ModeLight", ThemePreference.Light), ("Settings.ModeDark", ThemePreference.Dark)],
            settings.ThemeMode, value =>
            {
                settings.ThemeMode = value;
                BuildThemeCards();
            });
        BindCombo(CloseActionBox,
            [("Settings.CloseToTray", CloseAction.MinimizeToTray), ("Settings.CloseExit", CloseAction.Exit)],
            settings.CloseAction, value => settings.CloseAction = value);
        BindCombo(SoundBox,
            [("Settings.SoundDefault", NotificationSound.Default), ("Settings.SoundSilent", NotificationSound.Silent)],
            settings.NotificationSound, value => settings.NotificationSound = value);
        BindCombo(LinksBox,
            [("Settings.LinksBrowser", ExternalLinkTarget.DefaultBrowser), ("Settings.LinksInApp", ExternalLinkTarget.InApp)],
            settings.ExternalLinks, value => settings.ExternalLinks = value);
        BindCombo(ReloadBox,
            [("Settings.ReloadNever", 0), ("Settings.ReloadEvery", 6), ("Settings.ReloadEvery", 12), ("Settings.ReloadEvery", 24)],
            settings.AutoReloadHours, value => settings.AutoReloadHours = value);

        BindCheck(HotkeyBox, settings.GlobalHotkeyEnabled, value => settings.GlobalHotkeyEnabled = value);
        BindCheck(UnreadCountBox, settings.ShowUnreadCount, value => settings.ShowUnreadCount = value);
        BindCheck(SuspendBox, settings.SuspendBackgroundAccounts, value => settings.SuspendBackgroundAccounts = value);

        StartWithWindowsBox.Checked += (_, _) => SetStartWithWindows(true);
        StartWithWindowsBox.Unchecked += (_, _) => SetStartWithWindows(false);
        Loaded += async (_, _) => await RefreshStartWithWindowsAsync();

        BuildThemeCards();
        Loc.Changed += OnLanguageChanged;
        _isLoading = false;
    }

    public event EventHandler? SettingsChanged;

    public event Func<Task>? ClearCacheRequested;

    public event Action<AccountItem>? ResetZoomRequested;

    public void SetHotkeyAvailable(bool available) =>
        HotkeyWarning.Visibility = available ? Visibility.Collapsed : Visibility.Visible;

    public void Detach()
    {
        _accounts.CollectionChanged -= OnAccountsChanged;
        Loc.Changed -= OnLanguageChanged;
    }

    // Etiqueta: clave de Loc (con {0} = valor) o texto fijo si empieza por "="
    private void BindCombo<T>(ComboBox box, (string Label, T Value)[] options, T current, Action<T> apply)
    {
        foreach (var (label, value) in options)
        {
            var item = new ComboBoxItem { Content = ComboLabel(label, value), Tag = value };
            box.Items.Add(item);
            if (EqualityComparer<T>.Default.Equals(value, current))
            {
                box.SelectedItem = item;
            }
        }

        _relabelCombos.Add(() =>
        {
            for (var i = 0; i < options.Length; i++)
            {
                ((ComboBoxItem)box.Items[i]).Content = ComboLabel(options[i].Label, options[i].Value);
            }

            // El texto del elemento seleccionado se copia al cerrarse la lista: hay que volver a seleccionarlo
            var selected = box.SelectedIndex;
            box.SelectedIndex = -1;
            box.SelectedIndex = selected;
        });

        box.SelectionChanged += (_, _) =>
        {
            if (_isLoading || box.SelectedItem is not ComboBoxItem { Tag: T value })
            {
                return;
            }

            apply(value);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    private static string ComboLabel<T>(string label, T value) =>
        label.StartsWith('=') ? label[1..] : Loc.Format(label, value);

    // Diferido porque el cambio llega desde el SelectionChanged del propio selector de idioma
    private void OnLanguageChanged() => Dispatcher.BeginInvoke(RelabelForLanguage);

    private void RelabelForLanguage()
    {
        _isLoading = true;
        foreach (var relabel in _relabelCombos)
        {
            relabel();
        }

        BuildThemeCards();
        if (CacheStatus.Visibility == Visibility.Visible)
        {
            CacheStatus.Text = Loc.Get(ClearCacheButton.IsEnabled ? "Settings.Cleared" : "Settings.Clearing");
        }

        _isLoading = false;
    }

    private void BindCheck(CheckBox box, bool current, Action<bool> apply)
    {
        box.IsChecked = current;
        box.Checked += (_, _) => OnCheckChanged(true);
        box.Unchecked += (_, _) => OnCheckChanged(false);

        void OnCheckChanged(bool value)
        {
            if (_isLoading)
            {
                return;
            }

            apply(value);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task RefreshStartWithWindowsAsync()
    {
        try
        {
            ShowStartWithWindows(await StartupRegistration.IsEnabledAsync());
        }
        catch (Exception ex)
        {
            Log.Error("Read start with Windows", ex);
            _isUpdatingStartup = false;
        }
    }

    private async void SetStartWithWindows(bool enabled)
    {
        if (_isUpdatingStartup)
        {
            return;
        }

        var actual = !enabled;
        var failed = false;
        StartWithWindowsBox.IsEnabled = false;
        try
        {
            actual = await StartupRegistration.SetEnabledAsync(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException or InvalidOperationException)
        {
            Log.Error("Set start with Windows", ex);
            failed = true;
        }

        StartWithWindowsBox.IsEnabled = true;
        ShowStartWithWindows(actual);
        // Si lo desactivaste en el Administrador de tareas, Windows no deja que la app lo reactive sola
        StartupBlockedHint.SetResourceReference(TextBlock.TextProperty, failed ? "L.Settings.StartupFailed" : "L.Settings.StartupBlocked");
        StartupBlockedHint.Visibility = enabled && !actual ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowStartWithWindows(bool enabled)
    {
        _isUpdatingStartup = true;
        StartWithWindowsBox.IsChecked = enabled;
        _isUpdatingStartup = false;
    }

    // La vista previa depende de si el modo actual es claro u oscuro, por eso se regenera al cambiarlo
    private void BuildThemeCards()
    {
        ThemeCards.Children.Clear();
        var isDark = ThemeService.IsDark(_settings.ThemeMode);
        foreach (var theme in ThemeService.Themes)
        {
            var background = (isDark ? theme.DarkBackground : theme.LightBackground)
                ?? (isDark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3));
            var accent = theme.Accent ?? ThemeService.GetSystemAccentColor();
            var card = new RadioButton
            {
                Content = Loc.Get("Theme." + theme.Id),
                Style = (Style)FindResource("ThemeCardStyle"),
                Tag = new ThemePreview(
                    new SolidColorBrush(background),
                    isDark ? Brushes.White : Brushes.Black,
                    new SolidColorBrush(accent)),
                IsChecked = theme.Id == _settings.AccentTheme,
            };
            card.Checked += (_, _) =>
            {
                if (_isLoading || _settings.AccentTheme == theme.Id)
                {
                    return;
                }

                _settings.AccentTheme = theme.Id;
                SettingsChanged?.Invoke(this, EventArgs.Empty);
            };
            ThemeCards.Children.Add(card);
        }
    }

    private void OnResetZoomClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AccountItem item)
        {
            ResetZoomRequested?.Invoke(item);
        }
    }

    private async void OnClearCacheClick(object sender, RoutedEventArgs e)
    {
        if (ClearCacheRequested is null)
        {
            return;
        }

        ClearCacheButton.IsEnabled = false;
        CacheStatus.Visibility = Visibility.Visible;
        CacheStatus.Text = Loc.Get("Settings.Clearing");
        await ClearCacheRequested();
        CacheStatus.Text = Loc.Get("Settings.Cleared");
        ClearCacheButton.IsEnabled = true;
    }

    private void OnAccountsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateNoAccountsText();

    private void UpdateNoAccountsText() =>
        NoAccountsText.Visibility = _accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
}
