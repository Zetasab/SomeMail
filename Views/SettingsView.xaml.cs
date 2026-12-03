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

    public SettingsView(AppSettings settings, ObservableCollection<AccountItem> accounts)
    {
        InitializeComponent();
        _settings = settings;
        _accounts = accounts;
        AccountsList.ItemsSource = accounts;
        accounts.CollectionChanged += OnAccountsChanged;
        UpdateNoAccountsText();

        BindCombo(ThemeModeBox,
            [("Según Windows", ThemePreference.System), ("Claro", ThemePreference.Light), ("Oscuro", ThemePreference.Dark)],
            settings.ThemeMode, value =>
            {
                settings.ThemeMode = value;
                BuildThemeCards();
            });
        BindCombo(CloseActionBox,
            [("Minimizar a la bandeja", CloseAction.MinimizeToTray), ("Salir de la app", CloseAction.Exit)],
            settings.CloseAction, value => settings.CloseAction = value);
        BindCombo(SoundBox,
            [("Sonido de Windows", NotificationSound.Default), ("Sin sonido", NotificationSound.Silent)],
            settings.NotificationSound, value => settings.NotificationSound = value);
        BindCombo(LinksBox,
            [("Navegador predeterminado", ExternalLinkTarget.DefaultBrowser), ("Ventana de la app", ExternalLinkTarget.InApp)],
            settings.ExternalLinks, value => settings.ExternalLinks = value);
        BindCombo(ReloadBox,
            [("Nunca", 0), ("Cada 6 horas", 6), ("Cada 12 horas", 12), ("Cada 24 horas", 24)],
            settings.AutoReloadHours, value => settings.AutoReloadHours = value);

        BindCheck(HotkeyBox, settings.GlobalHotkeyEnabled, value => settings.GlobalHotkeyEnabled = value);
        BindCheck(UnreadCountBox, settings.ShowUnreadCount, value => settings.ShowUnreadCount = value);
        BindCheck(SuspendBox, settings.SuspendBackgroundAccounts, value => settings.SuspendBackgroundAccounts = value);

        StartWithWindowsBox.Checked += (_, _) => SetStartWithWindows(true);
        StartWithWindowsBox.Unchecked += (_, _) => SetStartWithWindows(false);
        Loaded += async (_, _) => await RefreshStartWithWindowsAsync();

        BuildThemeCards();
        _isLoading = false;
    }

    public event EventHandler? SettingsChanged;

    public event Func<Task>? ClearCacheRequested;

    public event Action<AccountItem>? ResetZoomRequested;

    public void SetHotkeyAvailable(bool available) =>
        HotkeyWarning.Visibility = available ? Visibility.Collapsed : Visibility.Visible;

    public void Detach() => _accounts.CollectionChanged -= OnAccountsChanged;

    private void BindCombo<T>(ComboBox box, (string Label, T Value)[] options, T current, Action<T> apply)
    {
        foreach (var (label, value) in options)
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            box.Items.Add(item);
            if (EqualityComparer<T>.Default.Equals(value, current))
            {
                box.SelectedItem = item;
            }
        }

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
        try
        {
            actual = await StartupRegistration.SetEnabledAsync(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException or InvalidOperationException)
        {
            Log.Error("Set start with Windows", ex);
        }

        ShowStartWithWindows(actual);
        // Si lo desactivaste en el Administrador de tareas, Windows no deja que la app lo reactive sola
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
                Content = theme.DisplayName,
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
        CacheStatus.Text = "Borrando…";
        await ClearCacheRequested();
        CacheStatus.Text = "Caché borrada.";
        ClearCacheButton.IsEnabled = true;
    }

    private void OnAccountsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateNoAccountsText();

    private void UpdateNoAccountsText() =>
        NoAccountsText.Visibility = _accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
}
