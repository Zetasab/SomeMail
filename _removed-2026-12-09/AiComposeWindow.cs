using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using SomeMail.Services;

namespace SomeMail.Views;

// Ventana para redactar un correo con IA: describes qué quieres y a quién, y devuelve asunto y texto para copiar.
// Después se puede pedir cambios sobre el borrador.
public sealed class AiComposeWindow : Window
{
    private static AiComposeWindow? _current;

    private readonly AppSettings _settings;
    private readonly CoreWebView2Environment _environment;
    private readonly Action _saveSettings;
    private MailSession _session;
    private readonly Button _useCopied = new() { Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(8, 0, 0, 0) };
    private readonly ComboBox _profile = new() { MinWidth = 200, Margin = new Thickness(10, 0, 0, 0) };
    private readonly TextBlock _profileLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private bool _isFillingProfiles;
    private readonly TextBlock _providerText = new();
    private readonly TextBlock _question = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _instruction = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 80,
        MaxHeight = 160,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Margin = new Thickness(0, 8, 0, 0),
    };
    private readonly TextBlock _example = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _generate = new() { Padding = new Thickness(18, 7, 18, 7) };
    private readonly Button _restart = new() { Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBox _subject = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _body = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Margin = new Thickness(0, 4, 0, 0),
    };
    private readonly Grid _result = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 16, 0, 0) };
    private MailDraft? _draft;
    private CancellationTokenSource? _cts;

    private AiComposeWindow(Window owner, AppSettings settings, CoreWebView2Environment environment, Action saveSettings, MailSession session)
    {
        Owner = owner;
        _session = session;
        _settings = settings;
        _environment = environment;
        _saveSettings = saveSettings;
        _profile.SelectionChanged += (_, _) =>
        {
            if (!_isFillingProfiles && _profile.SelectedItem is ComboBoxItem { Tag: string id } && id != _settings.AiLastProfileId)
            {
                _settings.AiLastProfileId = id;
                _saveSettings();
            }
        };
        Icon = IconFactory.WindowIcon;
        Width = 640;
        Height = 720;
        MinWidth = 460;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeService.ApplyWindowBackground(this);

        _providerText.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _example.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _status.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _generate.SetResourceReference(StyleProperty, "AccentButtonStyle");
        _generate.Click += async (_, _) => await GenerateAsync();
        _restart.Click += (_, _) => Restart();
        _useCopied.Click += (_, _) => UseCopiedAnswer();
        _instruction.PreviewKeyDown += async (_, e) =>
        {
            // Ctrl+Enter redacta; Enter solo hace salto de línea
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                await GenerateAsync();
            }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_generate);
        buttons.Children.Add(_useCopied);
        buttons.Children.Add(_restart);
        buttons.Children.Add(_status);

        BuildResult();

        var root = new Grid { Margin = new Thickness(20) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var top = new StackPanel();
        top.Children.Add(_providerText);
        var profileRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 14) };
        profileRow.Children.Add(_profileLabel);
        profileRow.Children.Add(_profile);
        top.Children.Add(profileRow);
        top.Children.Add(_question);
        top.Children.Add(_instruction);
        top.Children.Add(_example);
        top.Children.Add(buttons);
        root.Children.Add(top);
        Grid.SetRow(_result, 1);
        root.Children.Add(_result);
        Content = root;

        Loc.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            Loc.Changed -= OnLanguageChanged;
            _cts?.Cancel();
            _current = null;
        };
        // Al volver a la ventana se recogen los cambios hechos en Configuración (proveedor, perfiles)
        Activated += (_, _) =>
        {
            FillProfiles();
            UpdateTexts();
        };
        FillProfiles();
        UpdateTexts();
    }

    // El correo se inserta en la cuenta desde la que se pulsó el botón IA por última vez
    public static void ShowFor(Window owner, AppSettings settings, CoreWebView2Environment environment, Action saveSettings, MailSession session)
    {
        if (_current is { } existing)
        {
            existing._session = session;
            if (existing.WindowState == WindowState.Minimized)
            {
                existing.WindowState = WindowState.Normal;
            }

            existing.Activate();
            existing._instruction.Focus();
            return;
        }

        _current = new AiComposeWindow(owner, settings, environment, saveSettings, session);
        _current.Show();
        _current._instruction.Focus();
    }

    private void BuildResult()
    {
        _result.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _result.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _result.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _result.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _result.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var subjectLabel = new TextBlock { FontWeight = FontWeights.SemiBold };
        subjectLabel.SetResourceReference(TextBlock.TextProperty, "L.AiCompose.Subject");
        var bodyLabel = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 0) };
        bodyLabel.SetResourceReference(TextBlock.TextProperty, "L.AiCompose.Body");

        var copySubject = new Button { Padding = new Thickness(14, 6, 14, 6) };
        copySubject.SetResourceReference(ContentProperty, "L.AiCompose.CopySubject");
        copySubject.Click += (_, _) => Copy(_subject.Text);
        var copyBody = new Button { Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(8, 0, 0, 0) };
        copyBody.SetResourceReference(ContentProperty, "L.AiCompose.CopyBody");
        copyBody.Click += (_, _) => Copy(_body.Text);
        var insert = new Button { Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(8, 0, 0, 0) };
        insert.SetResourceReference(ContentProperty, "L.AiCompose.Insert");
        insert.SetResourceReference(StyleProperty, "AccentButtonStyle");
        insert.Click += async (_, _) => await InsertAsync();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(copySubject);
        actions.Children.Add(copyBody);
        actions.Children.Add(insert);

        Add(subjectLabel, 0);
        Add(_subject, 1);
        Add(bodyLabel, 2);
        Add(_body, 3);
        Add(actions, 4);

        void Add(UIElement element, int row)
        {
            Grid.SetRow(element, row);
            _result.Children.Add(element);
        }
    }

    private AiProfile SelectedProfile => AiProfiles.Find(_settings, (_profile.SelectedItem as ComboBoxItem)?.Tag as string);

    private void FillProfiles()
    {
        _isFillingProfiles = true;
        var selectedId = (_profile.SelectedItem as ComboBoxItem)?.Tag as string ?? _settings.AiLastProfileId;
        _profile.Items.Clear();
        foreach (var profile in AiProfiles.All(_settings))
        {
            var item = new ComboBoxItem { Content = profile.Name, Tag = profile.Id };
            _profile.Items.Add(item);
            if (profile.Id == selectedId)
            {
                _profile.SelectedItem = item;
            }
        }

        // Si el perfil elegido se borró, vuelve al predeterminado
        if (_profile.SelectedItem is null)
        {
            _profile.SelectedIndex = 0;
        }

        _isFillingProfiles = false;
    }

    private bool UsesClaudeWeb => _settings.AiProvider == AiProvider.Claude && _settings.ClaudeConnection == ClaudeConnection.Web;

    private void UpdateTexts()
    {
        Title = Loc.Get("AiCompose.Title");
        _profileLabel.Text = Loc.Get("AiCompose.Profile");
        _providerText.Text = _settings.AiProvider == AiProvider.None
            ? Loc.Get("AiCompose.NoProvider")
            : Loc.Format("AiCompose.Using", UsesClaudeWeb ? "claude.ai" : AiProviders.GetDisplayName(_settings.AiProvider));
        var refining = _draft is not null;
        _question.Text = Loc.Get(refining ? "AiCompose.RefineQuestion" : "AiCompose.Question");
        _example.Text = Loc.Get(refining ? "AiCompose.RefineExample" : "AiCompose.Example");
        _generate.Content = Loc.Get(UsesClaudeWeb ? "AiCompose.CopyAndOpen" : refining ? "AiCompose.Refine" : "AiCompose.Write");
        _restart.Content = Loc.Get("AiCompose.Restart");
        _useCopied.Content = Loc.Get("AiCompose.UseCopied");
        _useCopied.Visibility = UsesClaudeWeb ? Visibility.Visible : Visibility.Collapsed;
        _restart.Visibility = refining ? Visibility.Visible : Visibility.Collapsed;
        _generate.IsEnabled = _settings.AiProvider != AiProvider.None && _cts is null;
    }

    private void OnLanguageChanged() => Dispatcher.BeginInvoke(UpdateTexts);

    private async Task GenerateAsync()
    {
        var instruction = _instruction.Text.Trim();
        var provider = _settings.AiProvider;
        if (instruction.Length == 0 || provider == AiProvider.None || _cts is not null)
        {
            return;
        }

        // Lo que hayas retocado a mano en el borrador cuenta para el siguiente cambio
        if (_draft is not null)
        {
            _draft = new MailDraft(_subject.Text.Trim(), _body.Text.Trim());
        }

        if (UsesClaudeWeb)
        {
            // También se copia por si claude.ai no rellena el chat (sesión caducada, cambios en la web)
            var prompt = MailDrafting.BuildStandalonePrompt(SelectedProfile, instruction, _draft);
            Copy(prompt);
            _status.Text = Loc.Get("AiCompose.CopiedForClaude");
            await ClaudeWebWindow.ShowAsync(_environment, prompt);
            return;
        }

        _cts = new CancellationTokenSource();
        _status.Text = Loc.Get("AiCompose.Writing");
        UpdateTexts();
        try
        {
            var model = _settings.AiModels.GetValueOrDefault(provider, "");
            var text = await AiService.GenerateAsync(provider, AiKeyStore.Get(provider) ?? "", model,
                MailDrafting.BuildSystemPrompt(SelectedProfile), MailDrafting.BuildPrompt(instruction, _draft), _cts.Token);
            _draft = MailDrafting.Parse(text);
            _subject.Text = _draft.Subject;
            _body.Text = _draft.Body;
            _result.Visibility = Visibility.Visible;
            _instruction.Clear();
            _status.Text = "";
        }
        catch (AiException ex)
        {
            _status.Text = ex.Message;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
        }

        UpdateTexts();
        _instruction.Focus();
    }

    // claude.ai no se lee por detrás: copias su respuesta y aquí se separan asunto y texto
    private void UseCopiedAnswer()
    {
        string text;
        try
        {
            text = Clipboard.ContainsText() ? Clipboard.GetText() : "";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            text = "";
        }

        // Si lo que hay es nuestra propia petición, aún no se ha copiado la respuesta
        if (text.Trim().Length == 0 || text.Contains(MailDrafting.SystemPrompt.Trim()[..60], StringComparison.Ordinal))
        {
            _status.Text = Loc.Get("AiCompose.NothingCopied");
            return;
        }

        _draft = MailDrafting.Parse(text);
        _subject.Text = _draft.Subject;
        _body.Text = _draft.Body;
        _result.Visibility = Visibility.Visible;
        _instruction.Clear();
        _status.Text = "";
        UpdateTexts();
    }

    private async Task InsertAsync()
    {
        var body = _body.Text.Trim();
        if (body.Length == 0)
        {
            return;
        }

        var result = await _session.InsertDraftAsync(_subject.Text.Trim(), body);
        _status.Text = Loc.Get(result switch
        {
            "ok" => "AiCompose.Inserted",
            "nosubject" => "AiCompose.InsertedNoSubject",
            _ => "AiCompose.NoCompose",
        });
        if (result is "ok" or "nosubject")
        {
            Owner?.Activate();
        }
    }

    private void Restart()
    {
        _draft = null;
        _subject.Clear();
        _body.Clear();
        _result.Visibility = Visibility.Collapsed;
        _status.Text = "";
        _instruction.Clear();
        UpdateTexts();
        _instruction.Focus();
    }

    private void Copy(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        try
        {
            Clipboard.SetText(text);
            _status.Text = Loc.Get("AiCompose.Copied");
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            // Otra app tenía el portapapeles bloqueado
            Log.Error("Copy to clipboard", ex);
        }
    }
}
