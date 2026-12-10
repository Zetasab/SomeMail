using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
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
    // null = aún no se ha comprobado en esta sesión; false = falló la última vez
    private bool? _updateCheckOk;
    private bool _isCheckingUpdates;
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
        BindCombo(AccountsLayoutBox,
            [("Settings.LayoutSidebar", AccountsLayout.Sidebar), ("Settings.LayoutTabs", AccountsLayout.Tabs)],
            settings.AccountsLayout, value => settings.AccountsLayout = value);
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

        BindCombo(AiProviderBox,
            [("Settings.AiNone", AiProvider.None), ("=Claude", AiProvider.Claude), ("=ChatGPT", AiProvider.OpenAI), ("=Gemini", AiProvider.Gemini), ("=Grok", AiProvider.Grok), ("=Groq", AiProvider.Groq)],
            settings.AiProvider, value =>
            {
                settings.AiProvider = value;
                RefreshAiDetails();
            });
        BindCombo(AiClaudeModeBox,
            [("Settings.AiClaudeApi", ClaudeConnection.Api), ("Settings.AiClaudeWeb", ClaudeConnection.Web)],
            settings.ClaudeConnection, value =>
            {
                settings.ClaudeConnection = value;
                RefreshAiDetails();
            });
        RefreshAiDetails();
        BuildProfileRows();
        BuildSignatureRows();

        BindCheck(HotkeyBox, settings.GlobalHotkeyEnabled, value => settings.GlobalHotkeyEnabled = value);
        BindCheck(UnreadCountBox, settings.ShowUnreadCount, value => settings.ShowUnreadCount = value);
        BindCheck(SuspendBox, settings.SuspendBackgroundAccounts, value => settings.SuspendBackgroundAccounts = value);
        BindCheck(UpdateCheckBox, settings.CheckForUpdates, value => settings.CheckForUpdates = value);
        StartMenuShortcutRow.Visibility = StartMenuShortcut.IsSupported ? Visibility.Visible : Visibility.Collapsed;
        BindCheck(StartMenuShortcutBox, settings.StartMenuShortcut, value =>
        {
            settings.StartMenuShortcut = value;
            // Puede copiar el exe entero: en segundo plano
            Task.Run(() => StartMenuShortcut.TrySync(value));
        });
        UpdateService.Changed += OnUpdateAvailabilityChanged;
        RefreshUpdateStatus();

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

    public event Func<Task>? OpenClaudeWebRequested;

    public void SetHotkeyAvailable(bool available) =>
        HotkeyWarning.Visibility = available ? Visibility.Collapsed : Visibility.Visible;

    public void ShowAboutPage() => NavAbout.IsChecked = true;

    public void Detach()
    {
        _accounts.CollectionChanged -= OnAccountsChanged;
        Loc.Changed -= OnLanguageChanged;
        UpdateService.Changed -= OnUpdateAvailabilityChanged;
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
            RaiseSettingsChanged();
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
        RefreshAiDetails();
        RefreshUpdateStatus();
        BuildProfileRows();
        BuildSignatureRows();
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
            RaiseSettingsChanged();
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
                RaiseSettingsChanged();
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

    private void RefreshAiDetails()
    {
        var provider = _settings.AiProvider;
        AiDetails.Visibility = provider == AiProvider.None ? Visibility.Collapsed : Visibility.Visible;
        AiTestStatus.Visibility = Visibility.Collapsed;
        if (provider == AiProvider.None)
        {
            return;
        }

        var isClaude = provider == AiProvider.Claude;
        var usesWeb = isClaude && _settings.ClaudeConnection == ClaudeConnection.Web;
        AiClaudeModeRow.Visibility = isClaude ? Visibility.Visible : Visibility.Collapsed;
        AiWebDetails.Visibility = usesWeb ? Visibility.Visible : Visibility.Collapsed;
        AiApiDetails.Visibility = usesWeb ? Visibility.Collapsed : Visibility.Visible;

        AiKeyBox.Clear();
        var hint = AiKeyStore.GetHint(provider);
        AiKeyStatus.Text = hint is null ? Loc.Get("Settings.AiKeyMissing") : Loc.Format("Settings.AiKeySaved", hint);
        AiRemoveKeyButton.IsEnabled = hint is not null;
        AiKeyLink.NavigateUri = AiProviders.GetKeysPage(provider);
        AiModelBox.Text = _settings.AiModels.GetValueOrDefault(provider, "");
        AiModelHint.Text = Loc.Format("Settings.AiModelHint", AiProviders.GetDefaultModel(provider));
    }

    private bool TrySaveTypedKey()
    {
        if (AiKeyBox.Password.Length == 0)
        {
            return true;
        }

        try
        {
            AiKeyStore.Set(_settings.AiProvider, AiKeyBox.Password);
            return true;
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Save AI key", ex);
            AiKeyStatus.Text = Loc.Get("Settings.AiKeyError");
            return false;
        }
    }

    private void OnAiSaveKeyClick(object sender, RoutedEventArgs e)
    {
        if (AiKeyBox.Password.Length > 0 && TrySaveTypedKey())
        {
            RefreshAiDetails();
        }
    }

    private void OnAiRemoveKeyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            AiKeyStore.Set(_settings.AiProvider, null);
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Remove AI key", ex);
        }

        RefreshAiDetails();
    }

    private void OnAiModelLostFocus(object sender, RoutedEventArgs e)
    {
        var provider = _settings.AiProvider;
        var model = AiModelBox.Text.Trim();
        if (provider == AiProvider.None || _settings.AiModels.GetValueOrDefault(provider, "") == model)
        {
            return;
        }

        if (model.Length == 0)
        {
            _settings.AiModels.Remove(provider);
        }
        else
        {
            _settings.AiModels[provider] = model;
        }

        RaiseSettingsChanged();
    }

    private async void OnAiTestClick(object sender, RoutedEventArgs e)
    {
        var provider = _settings.AiProvider;
        if (!TrySaveTypedKey())
        {
            return;
        }

        if (AiKeyBox.Password.Length > 0)
        {
            RefreshAiDetails();
        }

        OnAiModelLostFocus(sender, e);
        var model = _settings.AiModels.GetValueOrDefault(provider, AiProviders.GetDefaultModel(provider));
        AiTestButton.IsEnabled = false;
        AiTestStatus.Visibility = Visibility.Visible;
        AiTestStatus.Text = Loc.Get("Settings.AiTesting");
        try
        {
            await AiService.GenerateAsync(provider, AiKeyStore.Get(provider) ?? "", model,
                "This is a connection test. Reply with the single word OK.", "Test");
            AiTestStatus.Text = Loc.Format("Settings.AiTestOk", model);
        }
        catch (AiException ex)
        {
            AiTestStatus.Text = ex.Message;
        }
        finally
        {
            AiTestButton.IsEnabled = true;
        }
    }

    private void BuildProfileRows()
    {
        AiProfilesList.Children.Clear();
        foreach (var profile in AiProfiles.All(_settings))
        {
            var isDefault = profile.Id == AiProfiles.DefaultId;
            var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var preview = isDefault ? Loc.Get("Profiles.DefaultHint") : profile.Instructions.ReplaceLineEndings(" ");
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = profile.Name, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock
            {
                Text = preview,
                Style = (Style)FindResource("Hint"),
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            row.Children.Add(text);

            if (!isDefault)
            {
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
                var edit = new Button { Content = Loc.Get("Profiles.Edit"), Padding = new Thickness(12, 4, 12, 4) };
                edit.Click += (_, _) => EditProfile(profile);
                var delete = new Button { Content = Loc.Get("Profiles.Delete"), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(4, 0, 0, 0) };
                delete.Click += (_, _) => DeleteProfile(profile);
                buttons.Children.Add(edit);
                buttons.Children.Add(delete);
                Grid.SetColumn(buttons, 1);
                row.Children.Add(buttons);
            }

            AiProfilesList.Children.Add(row);
        }
    }

    private void OnAddProfileClick(object sender, RoutedEventArgs e)
    {
        if (AiProfileDialog.Show(Window.GetWindow(this), null) is { } profile)
        {
            (_settings.AiProfiles ??= []).Add(profile);
            OnProfilesChanged();
        }
    }

    private void EditProfile(AiProfile profile)
    {
        if (AiProfileDialog.Show(Window.GetWindow(this), profile) is not null)
        {
            OnProfilesChanged();
        }
    }

    private void DeleteProfile(AiProfile profile)
    {
        var owner = Window.GetWindow(this);
        if (owner is null || !ConfirmDialog.Ask(owner, Loc.Format("Profiles.DeleteTitle", profile.Name),
                Loc.Get("Profiles.DeleteBody"), Loc.Get("Profiles.Delete")))
        {
            return;
        }

        _settings.AiProfiles?.Remove(profile);
        OnProfilesChanged();
    }

    private void BuildSignatureRows()
    {
        SignaturesList.Children.Clear();
        if (_settings.Signatures.Count == 0)
        {
            SignaturesList.Children.Add(new TextBlock { Text = Loc.Get("Signatures.None"), Style = (Style)FindResource("Hint") });
            return;
        }

        foreach (var signature in _settings.Signatures)
        {
            var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = signature.Name, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock
            {
                Text = signature.Text.ReplaceLineEndings(" · "),
                Style = (Style)FindResource("Hint"),
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            row.Children.Add(text);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            var edit = new Button { Content = Loc.Get("Profiles.Edit"), Padding = new Thickness(12, 4, 12, 4) };
            edit.Click += (_, _) => EditSignature(signature);
            var delete = new Button { Content = Loc.Get("Profiles.Delete"), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(4, 0, 0, 0) };
            delete.Click += (_, _) => DeleteSignature(signature);
            buttons.Children.Add(edit);
            buttons.Children.Add(delete);
            Grid.SetColumn(buttons, 1);
            row.Children.Add(buttons);
            SignaturesList.Children.Add(row);
        }
    }

    private void OnAddSignatureClick(object sender, RoutedEventArgs e)
    {
        if (SignatureDialog.Show(Window.GetWindow(this), null) is { } signature)
        {
            _settings.Signatures.Add(signature);
            OnSignaturesChanged();
        }
    }

    private void EditSignature(MailSignature signature)
    {
        if (SignatureDialog.Show(Window.GetWindow(this), signature) is not null)
        {
            OnSignaturesChanged();
        }
    }

    private void DeleteSignature(MailSignature signature)
    {
        var owner = Window.GetWindow(this);
        if (owner is null || !ConfirmDialog.Ask(owner, Loc.Format("Signatures.DeleteTitle", signature.Name),
                Loc.Get("Signatures.DeleteBody"), Loc.Get("Profiles.Delete")))
        {
            return;
        }

        _settings.Signatures.Remove(signature);
        OnSignaturesChanged();
    }

    private void OnSignaturesChanged()
    {
        BuildSignatureRows();
        RaiseSettingsChanged();
    }

    private void OnProfilesChanged()
    {
        BuildProfileRows();
        RaiseSettingsChanged();
    }

    private async void OnOpenClaudeWebClick(object sender, RoutedEventArgs e)
    {
        if (OpenClaudeWebRequested is not null)
        {
            await OpenClaudeWebRequested();
        }
    }

    // El botón marcado de inicio dispara Checked mientras se carga el XAML, antes de que existan las páginas
    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string pageName } || PageGeneral is null)
        {
            return;
        }

        foreach (var page in new[] { PageGeneral, PageAppearance, PageNotifications, PageAi, PagePerformance, PageAbout })
        {
            page.Visibility = page.Name == pageName ? Visibility.Visible : Visibility.Collapsed;
        }

        Scroller.ScrollToTop();
    }

    private void OnUpdateAvailabilityChanged() => RefreshUpdateStatus();

    private void RefreshUpdateStatus()
    {
        VersionText.Text = Loc.Format("Settings.Version", UpdateService.Current);
        var update = UpdateService.Available;
        UpdateDownloadButton.Visibility = update is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateCheckButton.IsEnabled = !_isCheckingUpdates;
        // Verde = al día, acento = hay versión nueva, gris = sin comprobar o error
        UpdateStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,
            update is not null ? "AccentFillColorDefaultBrush"
            : _updateCheckOk == true && !_isCheckingUpdates ? "SystemFillColorSuccessBrush"
            : "TextFillColorTertiaryBrush");
        UpdateStatus.Text = _isCheckingUpdates ? Loc.Get("Settings.UpdateChecking")
            : update is not null ? Loc.Format("Settings.UpdateAvailable", update.Version)
            : _updateCheckOk switch
            {
                true => Loc.Get("Settings.UpdateLatest"),
                false => Loc.Get("Settings.UpdateFailed"),
                null => Loc.Get("Settings.UpdateIdle"),
            };
    }

    private async void OnUpdateCheckClick(object sender, RoutedEventArgs e)
    {
        _isCheckingUpdates = true;
        RefreshUpdateStatus();
        var result = await UpdateService.CheckAsync();
        _updateCheckOk = result is not null;
        _isCheckingUpdates = false;
        RefreshUpdateStatus();
    }

    private void OnWebLinkClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string url })
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
    }

    private const string FeedbackEmail = "cesarsobrinoarribas@gmail.com";

    private void OnReportProblemClick(object sender, RoutedEventArgs e) =>
        OpenFeedbackMail(Loc.Format("Feedback.ProblemSubject", UpdateService.Current), Loc.Get("Feedback.ProblemBody"), withSystemInfo: true);

    private void OnSuggestImprovementClick(object sender, RoutedEventArgs e) =>
        OpenFeedbackMail(Loc.Format("Feedback.IdeaSubject", UpdateService.Current), Loc.Get("Feedback.IdeaBody"), withSystemInfo: false);

    // Solo se rellena el borrador: lo envía el usuario desde su programa de correo
    private void OpenFeedbackMail(string subject, string body, bool withSystemInfo)
    {
        if (withSystemInfo)
        {
            body += $"\n---\nSomeMail {UpdateService.Current} · {Environment.OSVersion.VersionString} · {(PackageInfo.IsPackaged ? "MSIX" : "exe")}";
        }

        var uri = $"mailto:{FeedbackEmail}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Error("Open feedback mail", ex);
            MessageBox.Show(Loc.Format("Feedback.NoMailApp", FeedbackEmail), "SomeMail",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnUpdateDownloadClick(object sender, RoutedEventArgs e)
    {
        if (UpdateService.Available is { } update)
        {
            Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
        }
    }

    private void OnAiKeyLinkNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    // Aplicar un ajuste puede redibujar el panel (tema, idioma): se conserva la posición del scroll
    private void RaiseSettingsChanged()
    {
        var offset = Scroller.VerticalOffset;
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        Dispatcher.BeginInvoke(() => Scroller.ScrollToVerticalOffset(offset), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void OnAccountsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateNoAccountsText();

    private void UpdateNoAccountsText() =>
        NoAccountsText.Visibility = _accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
}
