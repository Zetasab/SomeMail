using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using SomeMail.Models;

namespace SomeMail.Services;

// Gmail usa un logo vectorial propio: su favicon cambia dinámicamente (variantes monocromas,
// contador de no leídos) y capturarlo daba iconos incorrectos. Outlook usa el favicon de su web.
public static class ProviderIcons
{
    private const int ToastLogoSize = 64;
    private static readonly Dictionary<MailProvider, ImageSource> Cache = [];

    public static event Action<MailProvider>? Updated;

    public static ImageSource Get(MailProvider provider)
    {
        if (Cache.TryGetValue(provider, out var cached))
        {
            return cached;
        }

        var image = provider == MailProvider.Gmail
            ? IconFactory.GmailLogo
            : TryLoad(GetFaviconPath(provider)) ?? IconFactory.CreateProviderFallback(provider);
        Cache[provider] = image;
        return image;
    }

    // Las notificaciones de Windows necesitan el logo como archivo en disco
    public static string? GetToastLogoPath(MailProvider provider)
    {
        if (provider != MailProvider.Gmail)
        {
            var favicon = GetFaviconPath(provider);
            return File.Exists(favicon) ? favicon : null;
        }

        var path = Path.Combine(AppPaths.IconsDir, "gmail-logo.png");
        if (File.Exists(path))
        {
            return path;
        }

        try
        {
            Directory.CreateDirectory(AppPaths.IconsDir);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(IconFactory.RenderToBitmap(IconFactory.GmailLogo, ToastLogoSize)));
            using var file = File.Create(path);
            encoder.Save(file);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Render Gmail toast logo", ex);
            return null;
        }
    }

    public static async Task TryCaptureAsync(CoreWebView2 core, MailProvider provider)
    {
        var path = GetFaviconPath(provider);
        // Solo en la bandeja de entrada: en el login el favicon es el genérico de Google/Microsoft
        if (provider == MailProvider.Gmail || File.Exists(path) || !MailProviders.IsMailboxPage(provider, core.Source))
        {
            return;
        }

        try
        {
            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null || stream.Length == 0)
            {
                return;
            }

            Directory.CreateDirectory(AppPaths.IconsDir);
            await using (var file = File.Create(path))
            {
                await stream.CopyToAsync(file);
            }

            Cache.Remove(provider);
            Updated?.Invoke(provider);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log.Error($"Capture favicon {provider}", ex);
        }
    }

    private static string GetFaviconPath(MailProvider provider) =>
        Path.Combine(AppPaths.IconsDir, provider.ToString().ToLowerInvariant() + ".png");

    private static ImageSource? TryLoad(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException)
        {
            Log.Error("Load provider icon", ex);
            return null;
        }
    }
}
