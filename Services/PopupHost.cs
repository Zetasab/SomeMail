using Microsoft.Web.WebView2.Core;
using SomeMail.Views;

namespace SomeMail.Services;

public static class PopupHost
{
    // Las ventanas nuevas internas (login, "abrir en ventana nueva") se crean con el mismo perfil
    // para que compartan la sesión; las externas van donde diga la configuración.
    public static async void HandleNewWindowRequested(
        CoreWebView2Environment environment,
        string profileName,
        CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (LinkPolicy.TryGetExternalTarget(e.Uri, out var target) && LinkRouter.OpensInBrowser)
        {
            e.Handled = true;
            LinkPolicy.OpenInDefaultBrowser(target);
            return;
        }

        var deferral = e.GetDeferral();
        try
        {
            var popup = new PopupWindow(environment, profileName, e.WindowFeatures);
            popup.Show();
            e.NewWindow = await popup.InitializeAsync();
            e.Handled = true;
        }
        catch (Exception ex)
        {
            Log.Error("Open popup", ex);
        }
        finally
        {
            deferral.Complete();
        }
    }

    public static async void OpenInPopup(CoreWebView2Environment environment, string profileName, Uri uri)
    {
        try
        {
            var popup = new PopupWindow(environment, profileName, features: null);
            popup.Show();
            var core = await popup.InitializeAsync();
            core.Navigate(uri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            Log.Error("Open link in popup", ex);
        }
    }
}
