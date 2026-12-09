using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SomeMail.Models;
using SomeMail.Services;

namespace SomeMail.ViewModels;

public sealed class AccountItem(Account account, ImageSource icon) : INotifyPropertyChanged
{
    private ImageSource _icon = icon;
    private BitmapSource? _customIcon;
    private int _unread;
    private bool _isAsleep;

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
            OnPropertyChanged(nameof(StateText));
        }
    }

    public ImageSource Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayIcon));
        }
    }

    // Icono elegido por el usuario; el del servicio pasa entonces a un badge pequeño
    public BitmapSource? CustomIcon
    {
        get => _customIcon;
        set
        {
            _customIcon = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasCustomIcon));
            OnPropertyChanged(nameof(DisplayIcon));
        }
    }

    public bool HasCustomIcon => CustomIcon is not null;

    public ImageSource DisplayIcon => CustomIcon ?? Icon;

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

    public bool IsAsleep
    {
        get => _isAsleep;
        set
        {
            if (_isAsleep == value)
            {
                return;
            }

            _isAsleep = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAwake));
            OnPropertyChanged(nameof(StateText));
        }
    }

    public bool IsAwake => !IsAsleep;

    public string StateText => IsAsleep ? Loc.Format("Account.AsleepState", Name) : Name;

    public void RefreshLocalizedText() => OnPropertyChanged(nameof(StateText));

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
