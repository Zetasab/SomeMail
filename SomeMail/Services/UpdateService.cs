using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace SomeMail.Services;

public sealed record UpdateInfo(Version Version, string ReleaseUrl);

// Mira en la web del proyecto (GitHub Pages) si hay una versión más nueva. Solo descarga
// version.json: no manda ningún dato y nunca descarga ni instala nada por su cuenta
public static class UpdateService
{
    public const string VersionUrl = "https://zetasab.github.io/SomeMail/version.json";
    private const string ReleasesUrl = "https://github.com/Zetasab/SomeMail/releases/latest";

    public static Version Current { get; } = Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0));

    // Después de Current: el User-Agent lo usa
    private static readonly HttpClient Http = CreateClient();

    // La última versión publicada, si es más nueva que esta
    public static UpdateInfo? Available { get; private set; }

    public static event Action? Changed;

    // null si no se pudo comprobar (sin conexión, web caída...)
    public static async Task<bool?> CheckAsync()
    {
        try
        {
            using var response = await Http.GetAsync(VersionUrl);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;

            if (!Version.TryParse(root.GetProperty("version").GetString(), out var latest))
            {
                return null;
            }

            var releaseUrl = root.TryGetProperty("releaseUrl", out var url) ? url.GetString() : null;
            var info = new UpdateInfo(Normalize(latest), IsSafeUrl(releaseUrl) ? releaseUrl! : ReleasesUrl);
            var available = info.Version > Current ? info : null;
            if (available != Available)
            {
                Available = available;
                Changed?.Invoke();
            }

            return available is not null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or KeyNotFoundException or InvalidOperationException)
        {
            Log.Error("Check for updates", ex);
            return null;
        }
    }

    // Solo se abren enlaces https del propio proyecto
    private static bool IsSafeUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host == "github.com" && uri.AbsolutePath.StartsWith("/Zetasab/SomeMail/", StringComparison.OrdinalIgnoreCase)
            || uri.Host == "zetasab.github.io" && uri.AbsolutePath.StartsWith("/SomeMail/", StringComparison.OrdinalIgnoreCase));

    // "1.1" y "1.1.0.0" deben ser iguales al comparar
    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"SomeMail/{Current}");
        // GitHub Pages cachea unos minutos: que no se quede con una versión vieja
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        return client;
    }
}
