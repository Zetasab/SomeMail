namespace SomeMail.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiCorreo");

    public static string AccountsFile => Path.Combine(Root, "accounts.json");

    public static string SettingsFile => Path.Combine(Root, "settings.json");

    public static string WebViewDataDir => Path.Combine(Root, "WebView2");

    // WebView2 guarda cada perfil en <UserDataFolder>\EBWebView\WV2Profile_<ProfileName>
    public static string ProfilesDir => Path.Combine(WebViewDataDir, "EBWebView");

    public static string IconsDir => Path.Combine(Root, "icons");

    public static string LogFile => Path.Combine(Root, "app.log");
}
