using System.Windows;
using System.Windows.Controls;
using SomeMail.Services;

namespace SomeMail.Views;

public sealed class SignatureDialog : Window
{
    private readonly TextBox _name = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _instructions = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Margin = new Thickness(0, 4, 0, 0),
    };
    private readonly Button _save = new() { IsDefault = true, Padding = new Thickness(18, 6, 18, 6) };

    private SignatureDialog(Window? owner, MailSignature? profile)
    {
        Owner = owner;
        Title = Loc.Get(profile is null ? "Signatures.NewTitle" : "Signatures.EditTitle");
        Icon = IconFactory.WindowIcon;
        Width = 560;
        Height = 460;
        MinHeight = 340;
        WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        ThemeService.ApplyWindowBackground(this);

        _name.Text = profile?.Name ?? "";
        _instructions.Text = profile?.Text ?? "";
        _name.TextChanged += (_, _) => UpdateSave();
        _instructions.TextChanged += (_, _) => UpdateSave();
        UpdateSave();
        _save.Content = Loc.Get("Profiles.Save");
        _save.SetResourceReference(StyleProperty, "AccentButtonStyle");
        _save.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = Loc.Get("Profiles.Cancel"), IsCancel = true, Padding = new Thickness(18, 6, 18, 6), Margin = new Thickness(8, 0, 0, 0) };

        var nameLabel = new TextBlock { Text = Loc.Get("Profiles.Name"), FontWeight = FontWeights.SemiBold };
        var instructionsLabel = new TextBlock { Text = Loc.Get("Signatures.Text"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) };
        var hint = new TextBlock { Text = Loc.Get("Signatures.TextHint"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(_save);
        buttons.Children.Add(cancel);

        var root = new Grid { Margin = new Thickness(20) };
        for (var i = 0; i < 6; i++)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = i == 4 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }

        UIElement[] rows = [nameLabel, _name, instructionsLabel, hint, _instructions, buttons];
        for (var i = 0; i < rows.Length; i++)
        {
            Grid.SetRow(rows[i], i);
            root.Children.Add(rows[i]);
        }

        Content = root;
        Loaded += (_, _) => _name.Focus();
    }

    private void UpdateSave() => _save.IsEnabled = _name.Text.Trim().Length > 0 && _instructions.Text.Trim().Length > 0;

    // Devuelve la firma editada (o una nueva), o null si se cancela
    public static MailSignature? Show(Window? owner, MailSignature? profile)
    {
        var dialog = new SignatureDialog(owner, profile);
        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var result = profile ?? new MailSignature();
        result.Name = dialog._name.Text.Trim();
        result.Text = dialog._instructions.Text.Trim();
        return result;
    }
}
