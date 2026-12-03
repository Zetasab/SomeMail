using Microsoft.Web.WebView2.Core;

namespace SomeMail.Services;

public static class BrowserSettings
{
    // No se toca el UserAgent: el de WebView2 ya es el de Edge, y falsearlo con una versión
    // que no cuadre con los Client Hints (Sec-CH-UA) es justo lo que hace que Google bloquee el login.
    public static void Apply(CoreWebView2Settings settings)
    {
        settings.IsStatusBarEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = false;
#if DEBUG
        settings.AreDevToolsEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
#endif
    }
}
