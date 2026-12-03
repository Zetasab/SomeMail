using Microsoft.Web.WebView2.Core;

namespace SomeMail.Services;

// Decide dónde se abre un enlace externo según la configuración
public static class LinkRouter
{
    public static ExternalLinkTarget Target { get; set; } = ExternalLinkTarget.DefaultBrowser;

    public static bool OpensInBrowser => Target == ExternalLinkTarget.DefaultBrowser;

    public static void Open(Uri target, CoreWebView2Environment environment, string profileName)
    {
        // mailto no tiene sentido en una ventana web: siempre al programa predeterminado
        if (OpensInBrowser || target.Scheme == Uri.UriSchemeMailto)
        {
            LinkPolicy.OpenInDefaultBrowser(target);
            return;
        }

        PopupHost.OpenInPopup(environment, profileName, target);
    }
}
