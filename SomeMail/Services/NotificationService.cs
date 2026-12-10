using Microsoft.Toolkit.Uwp.Notifications;
using SomeMail.Models;

namespace SomeMail.Services;

public sealed class NotificationService : IDisposable
{
    private const string AccountArgument = "account";

    public NotificationService() => ToastNotificationManagerCompat.OnActivated += OnActivated;

    // Se dispara en un hilo de fondo
    public event Action<string>? AccountActivated;

    public void ShowNewMail(Account account, int unread, int added, bool silent)
    {
        try
        {
            var builder = new ToastContentBuilder()
                .AddArgument(AccountArgument, account.Id)
                .AddText(account.Name)
                .AddText(added == 1 ? Loc.Get("Toast.OneNew") : Loc.Format("Toast.ManyNew", added))
                .AddAttributionText(Loc.Format("Unread.Count", unread));

            var customIcon = AccountIcons.GetPath(account.Id);
            var iconPath = File.Exists(customIcon) ? customIcon : ProviderIcons.GetToastLogoPath(account.Provider);
            if (iconPath is not null)
            {
                builder.AddAppLogoOverride(new Uri(iconPath));
            }

            if (silent)
            {
                builder.AddAudio(new ToastAudio { Silent = true });
            }

            builder.Show();
        }
        catch (Exception ex)
        {
            Log.Error("Show toast", ex);
        }
    }

    // Al pulsarla se abre la página de la versión en el navegador; no descarga nada por su cuenta
    public void ShowUpdate(UpdateInfo update)
    {
        try
        {
            var releasePage = new Uri(update.ReleaseUrl);
            new ToastContentBuilder()
                .SetProtocolActivation(releasePage)
                .AddText(Loc.Format("Update.ToastTitle", update.Version))
                .AddText(Loc.Get("Update.ToastBody"))
                .AddButton(new ToastButton()
                    .SetContent(Loc.Get("Settings.UpdateDownload"))
                    .SetProtocolActivation(releasePage))
                .Show();
        }
        catch (Exception ex)
        {
            Log.Error("Show update toast", ex);
        }
    }

    public void Dispose() => ToastNotificationManagerCompat.OnActivated -= OnActivated;

    private void OnActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var arguments = ToastArguments.Parse(e.Argument);
        if (arguments.TryGetValue(AccountArgument, out var accountId))
        {
            AccountActivated?.Invoke(accountId);
        }
    }
}
