namespace SomeMail.Models;

public enum MailProvider
{
    Gmail,
    Outlook,
}

public static class MailProviders
{
    public static string GetDisplayName(MailProvider provider) => provider switch
    {
        MailProvider.Gmail => "Gmail",
        MailProvider.Outlook => "Outlook",
        _ => throw new ArgumentOutOfRangeException(nameof(provider)),
    };

    public static Uri GetStartUri(MailProvider provider) => provider switch
    {
        MailProvider.Gmail => new Uri("https://mail.google.com/mail/"),
        MailProvider.Outlook => new Uri("https://outlook.live.com/mail/"),
        _ => throw new ArgumentOutOfRangeException(nameof(provider)),
    };

    public static bool IsMailboxPage(MailProvider provider, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        return provider switch
        {
            MailProvider.Gmail => host == "mail.google.com",
            MailProvider.Outlook => host == "outlook.live.com",
            _ => false,
        };
    }
}
