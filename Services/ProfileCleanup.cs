using System.Text.RegularExpressions;
using SomeMail.Models;

namespace SomeMail.Services;

public static partial class ProfileCleanup
{
    // WebView2 antepone "WV2Profile_" al nombre del perfil en la carpeta
    private const string ProfileDirPrefix = "WV2Profile_";

    [GeneratedRegex("^WV2Profile_acc[0-9a-f]{32}$", RegexOptions.IgnoreCase)]
    private static partial Regex AccountProfileDirRegex();

    // Profile.Delete() solo marca el perfil y WebView2 lo borra al cerrar; si algo falla
    // (app cerrada a la fuerza, cuenta que nunca llegó a inicializarse) se limpia aquí al arrancar.
    public static void RemoveOrphanedProfiles(IEnumerable<Account> accounts)
    {
        if (!Directory.Exists(AppPaths.ProfilesDir))
        {
            return;
        }

        var keep = accounts.Select(a => ProfileDirPrefix + a.ProfileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in Directory.EnumerateDirectories(AppPaths.ProfilesDir))
        {
            var name = Path.GetFileName(dir);
            if (!AccountProfileDirRegex().IsMatch(name) || keep.Contains(name))
            {
                continue;
            }

            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Error($"Delete orphaned profile {name}", ex);
            }
        }
    }
}
