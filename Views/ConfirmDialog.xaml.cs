using System.Windows;
using SomeMail.Services;

namespace SomeMail.Views;

public partial class ConfirmDialog : Window
{
    private ConfirmDialog()
    {
        InitializeComponent();
        Icon = IconFactory.WindowIcon;
        ThemeService.ApplyWindowBackground(this);
    }

    public static bool Ask(Window owner, string header, string message, string confirmText)
    {
        var dialog = new ConfirmDialog { Owner = owner };
        dialog.HeaderText.Text = header;
        dialog.MessageText.Text = message;
        dialog.ConfirmButton.Content = confirmText;
        return dialog.ShowDialog() == true;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
