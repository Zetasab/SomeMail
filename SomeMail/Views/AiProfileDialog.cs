using System.Windows;
using System.Windows.Controls;
using SomeMail.Services;

namespace SomeMail.Views;

public sealed class AiProfileDialog : Window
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

    private AiProfileDialog(Window? owner, AiProfile? profile)
    {
        Owner = owner;
        Title = Loc.Get(profile is null ? "Profiles.NewTitle" : "Profiles.EditTitle");
        Icon = IconFactory.WindowIcon;
        Width = 560;
        Height = 520;
        MinHeight = 380;
        WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        ThemeService.ApplyWindowBackground(this);

        _name.Text = profile?.Name ?? "";
        _instructions.Text = profile?.Instructions ?? "";
        _name.TextChanged += (_, _) => _save.IsEnabled = _name.Text.Trim().Length > 0;
        _save.IsEnabled = _name.Text.Trim().Length > 0;
        _save.Content = Loc.Get("Profiles.Save");
        _save.SetResourceReference(StyleProperty, "AccentButtonStyle");
        _save.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = Loc.Get("Profiles.Cancel"), IsCancel = true, Padding = new Thickness(18, 6, 18, 6), Margin = new Thickness(8, 0, 0, 0) };

        var nameLabel = new TextBlock { Text = Loc.Get("Profiles.Name"), FontWeight = FontWeights.SemiBold };
        var instructionsLabel = new TextBlock { Text = Loc.Get("Profiles.Instructions"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) };
        var hint = new TextBlock { Text = Loc.Get("Profiles.InstructionsHint"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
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

    // Devuelve el perfil editado (o uno nuevo), o null si se cancela
    public static AiProfile? Show(Window? owner, AiProfile? profile)
    {
        var dialog = new AiProfileDialog(owner, profile);
        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var result = profile ?? new AiProfile();
        result.Name = dialog._name.Text.Trim();
        result.Instructions = dialog._instructions.Text.Trim();
        return result;
    }
}
