using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace SomeMail.Services;

public sealed record AccentTheme(
    string Id,
    Color? Accent,
    Color? DarkBackground,
    Color? LightBackground);

public static class ThemeService
{
    public const string DefaultThemeId = "windows";

    public static IReadOnlyList<AccentTheme> Themes { get; } =
    [
        new(DefaultThemeId, null, null, null),
        new("midnight", Color.FromRgb(0x8B, 0x7C, 0xF6), Color.FromRgb(0x15, 0x13, 0x1F), Color.FromRgb(0xF3, 0xF1, 0xFA)),
        new("forest", Color.FromRgb(0x3F, 0xA6, 0x72), Color.FromRgb(0x0F, 0x18, 0x14), Color.FromRgb(0xEF, 0xF5, 0xF1)),
        new("ember", Color.FromRgb(0xE2, 0x70, 0x3A), Color.FromRgb(0x1B, 0x13, 0x10), Color.FromRgb(0xFA, 0xF3, 0xEE)),
    ];

    // Claves de los pinceles de acento del tema Fluent; al definirlas en Application.Resources
    // tienen prioridad sobre las del diccionario Fluent fusionado
    private static readonly string[] AccentFillKeys =
    [
        "AccentFillColorDefaultBrush",
        "AccentFillColorSecondaryBrush",
        "AccentFillColorTertiaryBrush",
    ];

    private static readonly string[] AccentTextKeys =
    [
        "AccentTextFillColorPrimaryBrush",
        "AccentTextFillColorSecondaryBrush",
        "AccentTextFillColorTertiaryBrush",
    ];

    private const string TextOnAccentKey = "TextOnAccentFillColorPrimaryBrush";

    private static Brush? _windowBackground;

    public static AccentTheme Find(string id) => Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];

    public static void Apply(AppSettings settings)
    {
        var app = Application.Current;
        var mode = settings.ThemeMode switch
        {
            ThemePreference.Light => ThemeMode.Light,
            ThemePreference.Dark => ThemeMode.Dark,
            _ => ThemeMode.System,
        };

        // Volver a asignarlo, aunque sea el mismo, recarga los estilos Fluent de toda la app
        // (y, entre otras cosas, devuelve arriba el scroll de Configuración)
        if (!app.ThemeMode.Equals(mode))
        {
            app.ThemeMode = mode;
        }

        foreach (var key in AccentFillKeys.Concat(AccentTextKeys).Append(TextOnAccentKey))
        {
            app.Resources.Remove(key);
        }

        var theme = Find(settings.AccentTheme);
        var isDark = IsDark(settings.ThemeMode);
        if (theme.Accent is { } accent)
        {
            app.Resources[AccentFillKeys[0]] = CreateBrush(accent);
            app.Resources[AccentFillKeys[1]] = CreateBrush(accent, 0.9);
            app.Resources[AccentFillKeys[2]] = CreateBrush(accent, 0.8);
            foreach (var key in AccentTextKeys)
            {
                app.Resources[key] = CreateBrush(accent);
            }

            app.Resources[TextOnAccentKey] = Brushes.White;
        }

        var background = isDark ? theme.DarkBackground : theme.LightBackground;
        _windowBackground = background is { } color ? CreateBrush(color) : null;
        foreach (Window window in app.Windows)
        {
            ApplyWindowBackground(window);
        }
    }

    // Las ventanas creadas después (diálogos, popups) también deben recibir el fondo del tema
    public static void ApplyWindowBackground(Window window)
    {
        if (_windowBackground is null)
        {
            window.ClearValue(Control.BackgroundProperty);
        }
        else
        {
            window.Background = _windowBackground;
        }
    }

    public static bool IsDark(ThemePreference preference) =>
        preference == ThemePreference.Dark || (preference == ThemePreference.System && !SystemUsesLightTheme());

    public static Color GetSystemAccentColor()
    {
        // DWM guarda el color de acento como DWORD en formato ABGR
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr)
        {
            return Color.FromRgb((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16));
        }

        return Color.FromRgb(0x00, 0x78, 0xD4);
    }

    private static bool SystemUsesLightTheme() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not int value
        || value != 0;

    private static SolidColorBrush CreateBrush(Color color, double opacity = 1)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }
}
