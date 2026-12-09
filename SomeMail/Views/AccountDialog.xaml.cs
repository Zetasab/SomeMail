using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using SomeMail.Models;
using SomeMail.Services;

namespace SomeMail.Views;

public partial class AccountDialog : Window
{
    private bool _nameEditedByUser;
    private bool _isSettingName;
    private BitmapSource? _customIcon;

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

    // Solo tiene sentido si IconChanged: null quiere decir que se quitó
    public BitmapSource? CustomIcon => _customIcon;

    public bool IconChanged { get; private set; }

    public static AccountDialog ForNewAccount(Window owner)
    {
        var dialog = new AccountDialog(owner);
        dialog.HeaderText.Text = Loc.Get("AccountDialog.New");
        dialog.GmailOption.Checked += dialog.OnProviderChecked;
        dialog.OutlookOption.Checked += dialog.OnProviderChecked;
        dialog.GmailOption.IsChecked = true;
        dialog.UpdateIconPreview();
        return dialog;
    }

    public static AccountDialog ForEdit(Window owner, Account account, BitmapSource? customIcon)
    {
        var dialog = new AccountDialog(owner);
        dialog.HeaderText.Text = Loc.Get("AccountDialog.Edit");
        dialog.ProviderPanel.Visibility = Visibility.Collapsed;
        dialog._nameEditedByUser = true;
        dialog.NameBox.Text = account.Name;
        dialog.GmailOption.IsChecked = account.Provider == MailProvider.Gmail;
        dialog.OutlookOption.IsChecked = account.Provider == MailProvider.Outlook;
        dialog._customIcon = customIcon;
        dialog.UpdateIconPreview();
        return dialog;
    }

    // Mientras no escribas un nombre propio, se propone el del servicio elegido
    private void OnProviderChecked(object sender, RoutedEventArgs e)
    {
        UpdateIconPreview();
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

    private void OnChooseIconClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Filter = Loc.Get("AccountDialog.Images") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff",
        };
        if (picker.ShowDialog(this) != true)
        {
            return;
        }

        var icon = AccountIcons.TryCreateFromFile(picker.FileName);
        if (icon is null)
        {
            IconHint.SetResourceReference(TextBlock.TextProperty, "L.AccountDialog.IconError");
            return;
        }

        _customIcon = icon;
        IconChanged = true;
        UpdateIconPreview();
    }

    private void OnRemoveIconClick(object sender, RoutedEventArgs e)
    {
        _customIcon = null;
        IconChanged = true;
        UpdateIconPreview();
    }

    private void UpdateIconPreview()
    {
        var providerIcon = ProviderIcons.Get(Provider);
        IconPreview.Source = _customIcon ?? providerIcon;
        ProviderBadgeImage.Source = providerIcon;
        var hasCustom = _customIcon is not null;
        ProviderBadge.Visibility = hasCustom ? Visibility.Visible : Visibility.Collapsed;
        RemoveIconButton.Visibility = hasCustom ? Visibility.Visible : Visibility.Collapsed;
        IconHint.SetResourceReference(TextBlock.TextProperty, "L.AccountDialog.IconHint");
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (AccountName.Length > 0)
        {
            DialogResult = true;
        }
    }
}
