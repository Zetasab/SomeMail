namespace SomeMail.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiCorreo");

    public static string AccountsFile => Path.Combine(Root, "accounts.json");

    public static string SettingsFile => Path.Combine(Root, "settings.json");

    public static string AiKeysFile => Path.Combine(Root, "ai-keys.dat");

    public static string WebViewDataDir => Path.Combine(Root, "WebView2");

    // WebView2 guarda cada perfil en <UserDataFolder>\EBWebView\WV2Profile_<ProfileName>
    public static string ProfilesDir => Path.Combine(WebViewDataDir, "EBWebView");

    public static string IconsDir => Path.Combine(Root, "icons");

    public static string AccountIconsDir => Path.Combine(IconsDir, "accounts");

    // Copia fija del exe suelto para "Iniciar con Windows", como las apps que se instalan sin administrador
    public static string InstallDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "SomeMail");

    public static string InstalledExe => Path.Combine(InstallDir, "SomeMail.exe");

    public static string LogFile => Path.Combine(Root, "app.log");
}
