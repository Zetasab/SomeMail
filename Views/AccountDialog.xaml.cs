using System.Windows;
using System.Windows.Controls;
using SomeMail.Models;
using SomeMail.Services;

namespace SomeMail.Views;

public partial class AccountDialog : Window
{
    private bool _nameEditedByUser;
    private bool _isSettingName;

    private AccountDialog(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        Icon = IconFactory.WindowIcon;
        ThemeService.ApplyWindowBackground(this);
        // La plantilla de tarjeta muestra como icono lo que haya en Tag
        GmailOption.Tag = ProviderIcons.Get(MailProvider.Gmail);
        OutlookOption.Tag = ProviderIcons.Get(MailProvider.Outlook);
        NameBox.TextChanged += OnNameChanged;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    public string AccountName => NameBox.Text.Trim();

    public MailProvider Provider => OutlookOption.IsChecked == true ? MailProvider.Outlook : MailProvider.Gmail;

    public static AccountDialog ForNewAccount(Window owner)
    {
        var dialog = new AccountDialog(owner);
        dialog.HeaderText.Text = "Nueva cuenta";
        dialog.GmailOption.Checked += dialog.OnProviderChecked;
        dialog.OutlookOption.Checked += dialog.OnProviderChecked;
        dialog.GmailOption.IsChecked = true;
        return dialog;
    }

    public static AccountDialog ForRename(Window owner, Account account)
    {
        var dialog = new AccountDialog(owner);
        dialog.HeaderText.Text = "Renombrar cuenta";
        dialog.ProviderPanel.Visibility = Visibility.Collapsed;
        dialog._nameEditedByUser = true;
        dialog.NameBox.Text = account.Name;
        return dialog;
    }

    // Mientras no escribas un nombre propio, se propone el del servicio elegido
    private void OnProviderChecked(object sender, RoutedEventArgs e)
    {
        if (_nameEditedByUser)
        {
            return;
        }

        _isSettingName = true;
        NameBox.Text = MailProviders.GetDisplayName(Provider);
        _isSettingName = false;
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isSettingName)
        {
            _nameEditedByUser = true;
        }

        SaveButton.IsEnabled = AccountName.Length > 0;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (AccountName.Length > 0)
        {
            DialogResult = true;
        }
    }
}
