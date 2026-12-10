using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SomeMail.Services;

// Claves de API cifradas con DPAPI: solo tu usuario de Windows en este equipo puede leerlas
public static class AiKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SomeMail.AiKeys.v1");

    public static string? Get(AiProvider provider) =>
        Load().TryGetValue(provider.ToString(), out var key) && key.Length > 0 ? key : null;

    public static void Set(AiProvider provider, string? key)
    {
        var keys = Load();
        if (string.IsNullOrWhiteSpace(key))
        {
            keys.Remove(provider.ToString());
        }
        else
        {
            keys[provider.ToString()] = key.Trim();
        }

        Directory.CreateDirectory(AppPaths.Root);
        var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(keys), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(AppPaths.AiKeysFile, data);
    }

    // Para enseñar qué clave hay guardada sin mostrarla
    public static string? GetHint(AiProvider provider) =>
        Get(provider) is { Length: >= 8 } key ? "…" + key[^4..] : null;

    private static Dictionary<string, string> Load()
    {
        try
        {
            if (!File.Exists(AppPaths.AiKeysFile))
            {
                return [];
            }

            var json = ProtectedData.Unprotect(File.ReadAllBytes(AppPaths.AiKeysFile), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            Log.Error("Load AI keys", ex);
            return [];
        }
    }
}
