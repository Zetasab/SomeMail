using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using SomeMail.Models;

namespace SomeMail.ViewModels;

public sealed class AccountItem(Account account, ImageSource icon) : INotifyPropertyChanged
{
    private ImageSource _icon = icon;
    private int _unread;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Account Account { get; } = account;

    public string Name
    {
        get => Account.Name;
        set
        {
            if (Account.Name == value)
            {
                return;
            }

            Account.Name = value;
            OnPropertyChanged();
        }
    }

    public ImageSource Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            OnPropertyChanged();
        }
    }

    public int Unread
    {
        get => _unread;
        set
        {
            if (_unread == value)
            {
                return;
            }

            _unread = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasUnread));
            OnPropertyChanged(nameof(UnreadText));
        }
    }

    public bool HasUnread => Unread > 0;

    public bool NotificationsMuted
    {
        get => Account.NotificationsMuted;
        set
        {
            if (Account.NotificationsMuted == value)
            {
                return;
            }

            Account.NotificationsMuted = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NotificationsEnabled));
        }
    }

    public bool NotificationsEnabled
    {
        get => !NotificationsMuted;
        set => NotificationsMuted = !value;
    }

    public double ZoomFactor
    {
        get => Account.ZoomFactor;
        set
        {
            if (Math.Abs(Account.ZoomFactor - value) < 0.001)
            {
                return;
            }

            Account.ZoomFactor = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ZoomText));
        }
    }

    public string ZoomText => $"{Math.Round(ZoomFactor * 100)} %";

    public string UnreadText => Unread > 999 ? "999+" : Unread.ToString();

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
