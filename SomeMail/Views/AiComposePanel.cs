using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using SomeMail.Services;

namespace SomeMail.Views;

// Panel lateral para redactar un correo con IA. Hay uno por cuenta, así cada cuenta guarda su propia conversación.
// Describes qué quieres y a quién, devuelve asunto y texto, y después se pueden pedir cambios sobre el borrador.
public sealed class AiComposePanel : UserControl
{
    private readonly AppSettings _settings;
    private readonly CoreWebView2Environment _environment;
    private readonly Action _saveSettings;
    private readonly MailSession _session;
    private readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _close = new() { Width = 32, Height = 32, Padding = new Thickness(0) };
    private readonly Button _useCopied = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
    private readonly ComboBox _profile = new() { Margin = new Thickness(10, 0, 0, 0) };
    private readonly TextBlock _profileLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private bool _isFillingProfiles;
    private readonly TextBlock _providerText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBlock _question = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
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
    private readonly Button _generate = new() { Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 0, 8, 8) };
    private readonly Button _restart = new() { Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 6, 0), FontSize = 14 };
    private readonly TextBlock _restartText = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBox _subject = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _body = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Margin = new Thickness(0, 4, 0, 0),
    };
    private readonly Grid _result = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) };
    private MailDraft? _draft;

    // Correo al que se contesta ("Contestar con IA"); null para un correo nuevo
    private MailContent? _replyTo;
    private readonly Border _replyBanner = new() { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 4, 4, 4), Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };
    private readonly TextBlock _replyText = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private Button? _replyCloseTip;

    private readonly TabControl _tabs = new();
    private readonly TabItem _composeTab = new();
    private readonly TabItem _explainTab = new();

    // Explicar correo: el correo abierto y la conversación sobre él
    private readonly TextBlock _mailTitle = new() { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 8) };
    private readonly TextBlock _explainEmpty = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
    private readonly StackPanel _chat = new();
    private readonly ScrollViewer _chatScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock _explainStatus = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBox _ask = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 56,
        MaxHeight = 140,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };
    private readonly TextBlock _askHint = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _askButton = new() { Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 8, 8, 0) };
    private readonly Button _openAgain = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 8, 8, 0) };
    private readonly StackPanel _askArea = new();
    private readonly List<ChatTurn> _history = [];
    private MailContent? _mail;
    private CancellationTokenSource? _explainCts;

    // "Usar respuesta copiada" solo tiene sentido después de mandar la petición a claude.ai
    private bool _awaitingClaude;

    // La última respuesta ya usada: si sigue en el portapapeles no se vuelve a coger
    private string? _lastUsedAnswer;
    private CancellationTokenSource? _cts;

    public AiComposePanel(AppSettings settings, CoreWebView2Environment environment, Action saveSettings, MailSession session)
    {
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

        _providerText.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _example.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _status.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _generate.SetResourceReference(StyleProperty, "AccentButtonStyle");
        _close.SetResourceReference(StyleProperty, "GhostButtonStyle");
        var closeGlyph = new TextBlock { Text = "", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        closeGlyph.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        _close.Content = closeGlyph;
        _close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        var restartGlyph = new TextBlock { Text = "\uE72C", FontSize = 14, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        restartGlyph.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        var restartContent = new StackPanel { Orientation = Orientation.Horizontal };
        restartContent.Children.Add(restartGlyph);
        restartContent.Children.Add(_restartText);
        _restart.Content = restartContent;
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

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(_close, Dock.Right);
        header.Children.Add(_close);
        DockPanel.SetDock(_restart, Dock.Right);
        header.Children.Add(_restart);
        header.Children.Add(_title);

        // En un panel estrecho los botones bajan de línea en vez de cortarse
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_generate);
        buttons.Children.Add(_useCopied);

        BuildResult();

        var profileRow = new DockPanel { Margin = new Thickness(0, 10, 0, 14) };
        DockPanel.SetDock(_profileLabel, Dock.Left);
        profileRow.Children.Add(_profileLabel);
        profileRow.Children.Add(_profile);

        // Al contestar: a qué correo, con una X para pasar a correo nuevo
        var replyClose = new Button { Width = 28, Height = 28, Padding = new Thickness(0), Margin = new Thickness(8, 0, 0, 0) };
        replyClose.SetResourceReference(StyleProperty, "GhostButtonStyle");
        var replyCloseGlyph = new TextBlock { Text = "\uE711", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        replyCloseGlyph.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        replyClose.Content = replyCloseGlyph;
        replyClose.Click += (_, _) => StartNew();
        _replyCloseTip = replyClose;
        var replyRow = new DockPanel();
        DockPanel.SetDock(replyClose, Dock.Right);
        replyRow.Children.Add(replyClose);
        replyRow.Children.Add(_replyText);
        _replyBanner.Child = replyRow;
        _replyBanner.SetResourceReference(Border.BackgroundProperty, "SubtleFillColorSecondaryBrush");

        var top = new StackPanel();
        top.Children.Add(_replyBanner);
        top.Children.Add(profileRow);
        top.Children.Add(_question);
        top.Children.Add(_instruction);
        top.Children.Add(_example);
        top.Children.Add(buttons);
        top.Children.Add(_status);

        var compose = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        compose.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        compose.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        compose.Children.Add(top);
        Grid.SetRow(_result, 1);
        compose.Children.Add(_result);

        _composeTab.Content = compose;
        _explainTab.Content = BuildExplain();
        _tabs.Items.Add(_composeTab);
        _tabs.Items.Add(_explainTab);
        _tabs.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == _tabs)
            {
                UpdateTexts();
            }
        };

        var root = new Grid { Margin = new Thickness(16, 12, 16, 16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(header);
        Grid.SetRow(_providerText, 1);
        _providerText.Margin = new Thickness(0, 0, 0, 8);
        root.Children.Add(_providerText);
        Grid.SetRow(_tabs, 2);
        root.Children.Add(_tabs);
        Content = root;

        Loc.Changed += OnLanguageChanged;
        Refresh();
    }

    public MailSession Session => _session;

    public bool IsOpen { get; set; }

    public event EventHandler? CloseRequested;

    // Recoge lo cambiado en Configuración (proveedor, perfiles) y el nombre de la cuenta
    public void Refresh()
    {
        FillProfiles();
        UpdateTexts();
    }

    public void FocusInput() => Dispatcher.BeginInvoke(() => _instruction.Focus(), System.Windows.Threading.DispatcherPriority.Input);

    public void Detach()
    {
        Loc.Changed -= OnLanguageChanged;
        _cts?.Cancel();
        _explainCts?.Cancel();
    }

    public bool IsComposeTabSelected => _tabs.SelectedItem == _composeTab;

    public MailContent? ExplainedMail => _mail;

    public void SelectCompose() => _tabs.SelectedItem = _composeTab;

    public bool IsReplying => _replyTo is not null;

    // Correo nuevo: si venías de contestar, se empieza de cero
    public void StartNew()
    {
        _tabs.SelectedItem = _composeTab;
        if (_replyTo is not null)
        {
            _replyTo = null;
            Restart();
        }
    }

    // Contestar al correo abierto: si es otro distinto del que estabas contestando, se empieza de cero
    public void StartReply(MailContent mail)
    {
        _tabs.SelectedItem = _composeTab;
        if (_replyTo != mail)
        {
            _replyTo = mail;
            Restart();
        }

        FocusInput();
    }

    // Explica el correo abierto. Si es el mismo que ya estaba, se sigue con esa conversación
    public async Task ExplainAsync(MailContent mail)
    {
        _tabs.SelectedItem = _explainTab;
        if (mail == _mail && (_history.Count > 0 || _explainCts is not null))
        {
            FocusAsk();
            return;
        }

        _explainCts?.Cancel();
        _mail = mail;
        _history.Clear();
        _chat.Children.Clear();
        _explainStatus.Text = "";
        UpdateTexts();
        await AskAsync(Loc.Get("AiExplain.FirstQuestion"), showQuestion: false);
    }

    private UIElement BuildExplain()
    {
        _explainEmpty.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _explainStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _askHint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _askButton.SetResourceReference(StyleProperty, "AccentButtonStyle");
        _askButton.Click += async (_, _) => await AskFromBoxAsync();
        _openAgain.Click += async (_, _) => await OpenExplainInClaudeAsync();
        _ask.PreviewKeyDown += async (_, e) =>
        {
            // Enter pregunta; Mayús+Enter hace salto de línea
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                await AskFromBoxAsync();
            }
        };
        _chatScroll.Content = _chat;

        var askButtons = new WrapPanel();
        askButtons.Children.Add(_askButton);
        askButtons.Children.Add(_openAgain);
        _askArea.Margin = new Thickness(0, 8, 0, 0);
        _askArea.Children.Add(_ask);
        _askArea.Children.Add(_askHint);
        _askArea.Children.Add(askButtons);

        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Add(_mailTitle, 0);
        Add(_explainEmpty, 1);
        Add(_chatScroll, 2);
        Add(_explainStatus, 3);
        Add(_askArea, 4);
        return grid;

        void Add(UIElement element, int row)
        {
            Grid.SetRow(element, row);
            grid.Children.Add(element);
        }
    }

    private void FocusAsk() => Dispatcher.BeginInvoke(() => _ask.Focus(), System.Windows.Threading.DispatcherPriority.Input);

    private async Task AskFromBoxAsync()
    {
        var question = _ask.Text.Trim();
        if (question.Length == 0 || _mail is null || _explainCts is not null)
        {
            return;
        }

        _ask.Clear();
        await AskAsync(question, showQuestion: true);
    }

    private async Task AskAsync(string question, bool showQuestion)
    {
        var provider = _settings.AiProvider;
        if (_mail is not { } mail)
        {
            return;
        }

        if (provider == AiProvider.None)
        {
            _explainStatus.Text = Loc.Get("AiCompose.NoProvider");
            return;
        }

        if (UsesClaudeWeb)
        {
            await OpenExplainInClaudeAsync();
            return;
        }

        if (showQuestion)
        {
            AddBubble(question, fromUser: true);
        }

        var cts = new CancellationTokenSource();
        _explainCts = cts;
        _explainStatus.Text = Loc.Get("AiExplain.Thinking");
        UpdateTexts();
        try
        {
            var model = _settings.AiModels.GetValueOrDefault(provider, "");
            var answer = await AiService.GenerateAsync(provider, AiKeyStore.Get(provider) ?? "", model,
                MailDrafting.BuildExplainSystemPrompt(), MailDrafting.BuildExplainPrompt(mail, _history, question), cts.Token);
            // Mientras pensaba se pudo pedir explicar otro correo
            if (_mail != mail)
            {
                return;
            }

            _history.Add(new ChatTurn(true, question));
            _history.Add(new ChatTurn(false, answer.Trim()));
            AddBubble(answer.Trim(), fromUser: false);
            _explainStatus.Text = "";
        }
        catch (AiException ex)
        {
            if (_mail == mail)
            {
                _explainStatus.Text = ex.Message;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            if (_explainCts == cts)
            {
                _explainCts = null;
            }

            cts.Dispose();
        }

        UpdateTexts();
        FocusAsk();
    }

    // Con claude.ai la conversación sigue en su ventana: aquí solo se abre con el correo ya puesto
    private async Task OpenExplainInClaudeAsync()
    {
        if (_mail is not { } mail)
        {
            return;
        }

        var prompt = MailDrafting.BuildExplainStandalonePrompt(mail, Loc.Get("AiExplain.FirstQuestion"));
        Copy(prompt);
        _explainStatus.Text = Loc.Get("AiExplain.OpenedInClaude");
        UpdateTexts();
        await ClaudeWebWindow.ShowAsync(_environment, prompt);
    }

    private void AddBubble(string text, bool fromUser)
    {
        var box = new TextBox
        {
            Text = fromUser ? text : MailDrafting.ToPlainText(text),
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            Padding = new Thickness(0),
            MinHeight = 0,
        };
        var bubble = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = fromUser ? new Thickness(40, 4, 0, 4) : new Thickness(0, 4, 20, 4),
            HorizontalAlignment = fromUser ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            BorderThickness = new Thickness(1),
            Child = box,
        };
        bubble.SetResourceReference(Border.BackgroundProperty, fromUser ? "SubtleFillColorSecondaryBrush" : "ControlFillColorDefaultBrush");
        bubble.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        _chat.Children.Add(bubble);
        _chatScroll.ScrollToEnd();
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

        var insert = new Button { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
        insert.SetResourceReference(ContentProperty, "L.AiCompose.Insert");
        insert.SetResourceReference(StyleProperty, "AccentButtonStyle");
        insert.Click += async (_, _) => await InsertAsync();
        var copySubject = new Button { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
        copySubject.SetResourceReference(ContentProperty, "L.AiCompose.CopySubject");
        copySubject.Click += (_, _) => Copy(_subject.Text);
        var copyBody = new Button { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
        copyBody.SetResourceReference(ContentProperty, "L.AiCompose.CopyBody");
        copyBody.Click += (_, _) => Copy(_body.Text);
        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(insert);
        actions.Children.Add(copySubject);
        actions.Children.Add(copyBody);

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
        _title.Text = Loc.Format("AiCompose.PanelTitle", _session.Account.Name);
        _close.ToolTip = Loc.Get("AiCompose.Close");
        _profileLabel.Text = Loc.Get("AiCompose.Profile");
        _providerText.Text = _settings.AiProvider == AiProvider.None
            ? Loc.Get("AiCompose.NoProvider")
            : Loc.Format("AiCompose.Using", UsesClaudeWeb ? "claude.ai" : AiProviders.GetDisplayName(_settings.AiProvider));
        var refining = _draft is not null;
        var replying = _replyTo is not null;
        _question.Text = Loc.Get(refining ? "AiCompose.RefineQuestion" : replying ? "AiCompose.ReplyQuestion" : "AiCompose.Question");
        _example.Text = Loc.Get(refining ? "AiCompose.RefineExample" : replying ? "AiCompose.ReplyExample" : "AiCompose.Example");
        _replyBanner.Visibility = replying ? Visibility.Visible : Visibility.Collapsed;
        _replyText.Text = replying ? Loc.Format("AiCompose.ReplyingTo", _replyTo!.Subject.Length > 0 ? _replyTo.Subject : Loc.Get("AiExplain.NoSubject")) : "";
        if (_replyCloseTip is not null)
        {
            _replyCloseTip.ToolTip = Loc.Get("AiCompose.ReplyCancel");
        }
        _generate.Content = Loc.Get(UsesClaudeWeb ? "AiCompose.CopyAndOpen" : refining ? "AiCompose.Refine" : "AiCompose.Write");
        _restartText.Text = Loc.Get("AiCompose.Restart");
        _useCopied.Content = Loc.Get("AiCompose.UseCopied");
        _useCopied.Visibility = UsesClaudeWeb && _awaitingClaude ? Visibility.Visible : Visibility.Collapsed;
        _restart.Visibility = refining && IsComposeTabSelected ? Visibility.Visible : Visibility.Collapsed;

        _composeTab.Header = Loc.Get("AiCompose.TabWrite");
        _explainTab.Header = Loc.Get("AiCompose.TabExplain");
        var hasMail = _mail is not null;
        _mailTitle.Text = hasMail ? Loc.Format("AiExplain.Mail", _mail!.Subject.Length > 0 ? _mail.Subject : Loc.Get("AiExplain.NoSubject")) : "";
        _mailTitle.Visibility = hasMail ? Visibility.Visible : Visibility.Collapsed;
        _explainEmpty.Text = Loc.Get("AiExplain.Empty");
        _explainEmpty.Visibility = hasMail ? Visibility.Collapsed : Visibility.Visible;
        _askButton.Content = Loc.Get("AiExplain.Ask");
        _askHint.Text = Loc.Get("AiExplain.AskHint");
        _openAgain.Content = Loc.Get("AiExplain.OpenAgain");
        _askArea.Visibility = hasMail ? Visibility.Visible : Visibility.Collapsed;
        // Con claude.ai se sigue preguntando allí: no hay caja de preguntas, solo el botón de volver a abrir
        _ask.Visibility = UsesClaudeWeb ? Visibility.Collapsed : Visibility.Visible;
        _askHint.Visibility = _ask.Visibility;
        _askButton.Visibility = _ask.Visibility;
        _askButton.IsEnabled = _explainCts is null && _settings.AiProvider != AiProvider.None;
        _openAgain.Visibility = UsesClaudeWeb ? Visibility.Visible : Visibility.Collapsed;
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
            var prompt = MailDrafting.BuildStandalonePrompt(SelectedProfile, instruction, _draft, _replyTo);
            Copy(prompt);
            _status.Text = Loc.Get("AiCompose.CopiedForClaude");
            _awaitingClaude = true;
            UpdateTexts();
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
                MailDrafting.BuildSystemPrompt(SelectedProfile), MailDrafting.BuildPrompt(instruction, _draft, _replyTo), _cts.Token);
            ShowDraft(MailDrafting.Parse(text));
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

    private void ShowDraft(MailDraft draft)
    {
        _draft = draft;
        _subject.Text = draft.Subject;
        _body.Text = draft.Body;
        _result.Visibility = Visibility.Visible;
        _instruction.Clear();
        _status.Text = "";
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

        // Tras "Empezar de nuevo" puede seguir copiada la respuesta del correo anterior
        if (_lastUsedAnswer is not null && text.Trim() == _lastUsedAnswer)
        {
            _status.Text = Loc.Get("AiCompose.AlreadyUsed");
            return;
        }

        _lastUsedAnswer = text.Trim();
        _awaitingClaude = false;
        ShowDraft(MailDrafting.Parse(text));
        UpdateTexts();
    }

    private async Task InsertAsync()
    {
        var body = _body.Text.Trim();
        if (body.Length == 0)
        {
            return;
        }

        var result = await _session.InsertDraftAsync(_subject.Text.Trim(), body, reply: _replyTo is not null);
        _status.Text = Loc.Get(result switch
        {
            "ok" => "AiCompose.Inserted",
            "nosubject" => "AiCompose.InsertedNoSubject",
            _ => "AiCompose.NoCompose",
        });
        if (result is "ok" or "nosubject")
        {
            _session.View.Focus();
        }
    }

    private void Restart()
    {
        _draft = null;
        _awaitingClaude = false;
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
