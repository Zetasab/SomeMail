using System.Text.Json;
using System.Text.Json.Serialization;

namespace SomeMail.Services;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public enum CloseAction
{
    MinimizeToTray,
    Exit,
}

public enum NotificationSound
{
    Default,
    Silent,
}

public enum ExternalLinkTarget
{
    DefaultBrowser,
    InApp,
}

public sealed class AppSettings
{
    public bool SidebarCollapsed { get; set; }

    public ThemePreference ThemeMode { get; set; } = ThemePreference.System;

    public string AccentTheme { get; set; } = ThemeService.DefaultThemeId;

    public AppLanguage Language { get; set; } = AppLanguage.System;

    public CloseAction CloseAction { get; set; } = CloseAction.MinimizeToTray;

    public bool GlobalHotkeyEnabled { get; set; } = true;

    public bool ShowUnreadCount { get; set; } = true;

    public NotificationSound NotificationSound { get; set; } = NotificationSound.Default;

    public ExternalLinkTarget ExternalLinks { get; set; } = ExternalLinkTarget.DefaultBrowser;

    // 0 = nunca
    public int AutoReloadHours { get; set; }

    public bool SuspendBackgroundAccounts { get; set; }

    // null = primera vez: tamaño y posición por defecto
    public SavedWindowPlacement? WindowPlacement { get; set; }
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public AppSettings Load()
    {
        try
        {
            return File.Exists(AppPaths.SettingsFile)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), JsonOptions) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            Log.Error("Load settings", ex);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Root);
            File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Save settings", ex);
        }
    }
}
