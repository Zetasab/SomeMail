using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web;

namespace SomeMail.Services;

public static partial class LinkPolicy
{
    private static readonly string[] InternalDomains =
    [
        "google.com",
        "gmail.com",
        "googleusercontent.com",
        "gstatic.com",
        "googleapis.com",
        // El login de Google pasa por aquí para fijar cookies
        "accounts.youtube.com",
        "live.com",
        "live.net",
        "outlook.com",
        "office.com",
        "office.net",
        "office365.com",
        "microsoft.com",
        "microsoftonline.com",
        "microsoftonline-p.com",
        "msauth.net",
        "msftauth.net",
        "msauthimages.net",
        "onedrive.com",
        "sharepoint.com",
    ];

    // Dominios de país de Google (google.es, google.co.uk, google.com.mx) que aparecen durante el login
    [GeneratedRegex(@"(^|\.)google\.(com?\.)?[a-z]{2}$")]
    private static partial Regex GoogleCountryDomainRegex();

    public static bool IsInternalHost(string host)
    {
        host = host.ToLowerInvariant().TrimEnd('.');
        return InternalDomains.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal))
            || GoogleCountryDomainRegex().IsMatch(host);
    }

    public static bool TryGetExternalTarget(string? rawUri, out Uri target)
    {
        target = null!;
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeMailto)
        {
            target = uri;
            return true;
        }

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        {
            return false;
        }

        if (!IsInternalHost(uri.Host))
        {
            target = uri;
            return true;
        }

        if (TryUnwrapGoogleRedirect(uri, out var inner) && !IsInternalHost(inner.Host))
        {
            target = inner;
            return true;
        }

        return false;
    }

    public static void OpenInDefaultBrowser(Uri uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            Log.Error("Open external link", ex);
        }
    }

    // Gmail envuelve los enlaces en google.com/url?q=...; se desenvuelven para no mostrar la página de aviso de redirección
    private static bool TryUnwrapGoogleRedirect(Uri uri, out Uri inner)
    {
        inner = null!;
        var host = uri.Host.ToLowerInvariant();
        if (uri.AbsolutePath != "/url" || (host != "www.google.com" && host != "google.com"))
        {
            return false;
        }

        var query = HttpUtility.ParseQueryString(uri.Query);
        var value = query["q"] ?? query["url"];
        return Uri.TryCreate(value, UriKind.Absolute, out inner!)
            && (inner.Scheme == Uri.UriSchemeHttps || inner.Scheme == Uri.UriSchemeHttp);
    }
}
