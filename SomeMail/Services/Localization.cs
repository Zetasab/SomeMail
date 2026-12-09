using System.Globalization;
using System.Windows;

namespace SomeMail.Services;

public enum AppLanguage
{
    System,
    Spanish,
    English,
}

// Los textos se publican como recursos de la aplicación para que el XAML los use con
// DynamicResource y cambien al momento, sin reiniciar
public static class Loc
{
    private const string KeyPrefix = "L.";

    // Se guarda al arrancar porque "Según Windows" debe seguir el idioma del sistema, no el que elija la app
    private static readonly CultureInfo SystemUICulture = CultureInfo.CurrentUICulture;

    private static readonly Dictionary<string, (string Es, string En)> Texts = new()
    {
        // Ventana principal
        ["Sidebar.Accounts"] = ("Cuentas", "Accounts"),
        ["Sidebar.Collapse"] = ("Contraer barra lateral", "Collapse sidebar"),
        ["Sidebar.Expand"] = ("Expandir barra lateral", "Expand sidebar"),
        ["Sidebar.Settings"] = ("Configuración", "Settings"),
        ["Sidebar.AddAccount"] = ("Añadir cuenta", "Add account"),
        ["Sidebar.AddAccountTip"] = ("Añadir una cuenta de Gmail u Outlook", "Add a Gmail or Outlook account"),
        ["Empty.Title"] = ("Aún no hay cuentas", "No accounts yet"),
        ["Empty.Body"] = ("Añade Gmail u Outlook y tendrás cada uno aquí con su sesión iniciada.",
            "Add Gmail or Outlook and you'll have each one here, already signed in."),
        ["AllAsleep.Title"] = ("Todas las cuentas están en reposo", "All accounts are asleep"),
        ["AllAsleep.Body"] = ("Elige una en la barra lateral para despertarla.", "Pick one in the sidebar to wake it up."),
        ["Account.Sleep"] = ("Poner en reposo", "Put to sleep"),
        ["Account.SleepTip"] = ("Poner en reposo (libera memoria)", "Put to sleep (frees memory)"),
        ["Account.Wake"] = ("Despertar", "Wake up"),
        ["Account.Reload"] = ("Recargar", "Reload"),
        ["Account.Edit"] = ("Editar…", "Edit…"),
        ["Account.Mute"] = ("Silenciar avisos", "Mute notifications"),
        ["Account.ResetZoom"] = ("Restablecer zoom", "Reset zoom"),
        ["Account.MoveUp"] = ("Subir", "Move up"),
        ["Account.MoveDown"] = ("Bajar", "Move down"),
        ["Account.Delete"] = ("Eliminar cuenta…", "Remove account…"),
        ["Account.AsleepState"] = ("{0} · en reposo", "{0} · asleep"),
        ["Delete.Title"] = ("¿Eliminar «{0}»?", "Remove “{0}”?"),
        ["Delete.Body"] = ("Se cerrará la sesión y se borrarán las cookies y los datos guardados de esta cuenta en este equipo. Tu correo no se toca.",
            "You'll be signed out and this account's cookies and saved data will be erased from this computer. Your mail isn't touched."),
        ["Delete.Confirm"] = ("Eliminar", "Remove"),
        ["Unread.Count"] = ("{0} sin leer", "{0} unread"),
        ["Error.WebViewMissing"] = ("No se encuentra el runtime de Microsoft Edge WebView2. Instálalo desde la web de Microsoft y vuelve a abrir SomeMail.",
            "The Microsoft Edge WebView2 runtime can't be found. Install it from Microsoft's website and open SomeMail again."),
        ["Error.WebViewStart"] = ("No se pudo iniciar el motor web (WebView2).", "The web engine (WebView2) couldn't start."),
        ["Error.SaveAccounts"] = ("No se pudo guardar la lista de cuentas.", "The account list couldn't be saved."),

        // Bandeja y notificaciones
        ["Tray.Open"] = ("Abrir SomeMail", "Open SomeMail"),
        ["Tray.Exit"] = ("Salir", "Exit"),
        ["Toast.OneNew"] = ("Tienes 1 correo nuevo", "You have 1 new email"),
        ["Toast.ManyNew"] = ("Tienes {0} correos nuevos", "You have {0} new emails"),

        // Diálogos
        ["Dialog.Cancel"] = ("Cancelar", "Cancel"),
        ["Dialog.Save"] = ("Guardar", "Save"),
        ["AccountDialog.New"] = ("Nueva cuenta", "New account"),
        ["AccountDialog.Edit"] = ("Editar cuenta", "Edit account"),
        ["AccountDialog.Service"] = ("Servicio", "Service"),
        ["AccountDialog.Name"] = ("Nombre", "Name"),
        ["AccountDialog.Icon"] = ("Icono", "Icon"),
        ["AccountDialog.IconHint"] = ("Opcional. Sirve para distinguir cuentas del mismo servicio.",
            "Optional. Helps tell apart accounts from the same service."),
        ["AccountDialog.ChooseIcon"] = ("Elegir imagen…", "Choose image…"),
        ["AccountDialog.RemoveIcon"] = ("Quitar", "Remove"),
        ["AccountDialog.IconError"] = ("No se pudo abrir esa imagen.", "That image couldn't be opened."),
        ["AccountDialog.Images"] = ("Imágenes", "Images"),

        // Configuración
        ["Settings.Title"] = ("Configuración", "Settings"),
        ["Settings.Appearance"] = ("Aspecto", "Appearance"),
        ["Settings.Mode"] = ("Modo", "Mode"),
        ["Settings.ModeHint"] = ("Claro, oscuro o el mismo que Windows. También se aplica a las webs que lo admiten.",
            "Light, dark or the same as Windows. Also applies to websites that support it."),
        ["Settings.ModeSystem"] = ("Según Windows", "Same as Windows"),
        ["Settings.ModeLight"] = ("Claro", "Light"),
        ["Settings.ModeDark"] = ("Oscuro", "Dark"),
        ["Settings.Theme"] = ("Tema", "Theme"),
        ["Settings.ThemeHint"] = ("Color de acento y fondo de la ventana.", "Accent color and window background."),
        ["Theme.windows"] = ("Windows", "Windows"),
        ["Theme.midnight"] = ("Medianoche", "Midnight"),
        ["Theme.forest"] = ("Bosque", "Forest"),
        ["Theme.ember"] = ("Brasa", "Ember"),
        ["Settings.General"] = ("General", "General"),
        ["Settings.Language"] = ("Idioma", "Language"),
        ["Settings.LanguageHint"] = ("Idioma de la app. Las webs de correo usan el de tu cuenta.",
            "App language. Mail websites use your account's language."),
        ["Settings.LanguageSystem"] = ("Según Windows", "Same as Windows"),
        ["Settings.StartWithWindows"] = ("Iniciar con Windows", "Start with Windows"),
        ["Settings.StartWithWindowsHint"] = ("Arranca minimizada en la bandeja al encender el equipo.",
            "Starts minimized to the tray when you turn on the computer."),
        ["Settings.StartupBlocked"] = ("Windows lo tiene desactivado. Actívalo en Configuración de Windows › Aplicaciones › Inicio.",
            "Windows has it turned off. Turn it on in Windows Settings › Apps › Startup."),
        ["Settings.StartupFailed"] = ("No se pudo activar. Comprueba que hay espacio en el disco y vuelve a intentarlo.",
            "Couldn't turn it on. Check there's free disk space and try again."),
        ["Settings.OnClose"] = ("Al cerrar la ventana", "When closing the window"),
        ["Settings.OnCloseHint"] = ("En la bandeja sigue avisándote de los correos nuevos.",
            "In the tray it keeps notifying you of new emails."),
        ["Settings.CloseToTray"] = ("Minimizar a la bandeja", "Minimize to tray"),
        ["Settings.CloseExit"] = ("Salir de la app", "Exit the app"),
        ["Settings.Hotkey"] = ("Atajo para mostrar u ocultar", "Shortcut to show or hide"),
        ["Settings.HotkeyHint"] = ("Ctrl + Alt + M desde cualquier aplicación.", "Ctrl + Alt + M from any app."),
        ["Settings.HotkeyTaken"] = ("Otra aplicación ya usa esta combinación.", "Another app is already using this shortcut."),
        ["Settings.Notifications"] = ("Notificaciones", "Notifications"),
        ["Settings.UnreadCount"] = ("Contador de no leídos", "Unread count"),
        ["Settings.UnreadCountHint"] = ("En la barra de tareas, en el icono de la bandeja y en el título de la ventana.",
            "On the taskbar, the tray icon and the window title."),
        ["Settings.Sound"] = ("Sonido", "Sound"),
        ["Settings.SoundDefault"] = ("Sonido de Windows", "Windows sound"),
        ["Settings.SoundSilent"] = ("Sin sonido", "No sound"),
        ["Settings.PerAccount"] = ("Por cuenta", "Per account"),
        ["Settings.PerAccountHint"] = ("El zoom (Ctrl + rueda o Ctrl +/−) se recuerda en cada cuenta.",
            "Zoom (Ctrl + wheel or Ctrl +/−) is remembered for each account."),
        ["Settings.NoAccounts"] = ("Todavía no hay cuentas.", "No accounts yet."),
        ["Settings.Alerts"] = ("Avisos", "Alerts"),
        ["Settings.Navigation"] = ("Navegación", "Navigation"),
        ["Settings.ExternalLinks"] = ("Abrir enlaces externos", "Open external links"),
        ["Settings.ExternalLinksHint"] = ("Enlaces que no son de Google ni de Microsoft.", "Links that aren't from Google or Microsoft."),
        ["Settings.LinksBrowser"] = ("Navegador predeterminado", "Default browser"),
        ["Settings.LinksInApp"] = ("Ventana de la app", "App window"),
        ["Settings.Performance"] = ("Rendimiento", "Performance"),
        ["Settings.AutoReload"] = ("Recargar cuentas automáticamente", "Reload accounts automatically"),
        ["Settings.AutoReloadHint"] = ("Evita que Gmail u Outlook se queden colgados tras muchas horas abiertos. Nunca recarga la cuenta que estás usando.",
            "Keeps Gmail or Outlook from hanging after many hours open. Never reloads the account you're using."),
        ["Settings.ReloadNever"] = ("Nunca", "Never"),
        ["Settings.ReloadEvery"] = ("Cada {0} horas", "Every {0} hours"),
        ["Settings.Suspend"] = ("Suspender cuentas en segundo plano", "Suspend background accounts"),
        ["Settings.SuspendHint"] = ("Ahorra memoria con las cuentas que llevas 15 minutos sin abrir. Sus avisos pueden llegar con retraso hasta que vuelvas a abrirlas.",
            "Saves memory on accounts you haven't opened for 15 minutes. Their notifications may be delayed until you open them again."),
        ["Settings.Cache"] = ("Caché", "Cache"),
        ["Settings.CacheHint"] = ("Borra los archivos temporales de todas las cuentas. No cierra ninguna sesión.",
            "Deletes temporary files for all accounts. Doesn't sign you out."),
        ["Settings.ClearCache"] = ("Borrar caché", "Clear cache"),
        ["Settings.Clearing"] = ("Borrando…", "Clearing…"),
        ["Settings.Cleared"] = ("Caché borrada.", "Cache cleared."),
        ["Settings.Privacy"] = ("Todo se guarda solo en este equipo, en %LOCALAPPDATA%\\MiCorreo. SomeMail no tiene telemetría ni servidores propios.",
            "Everything is stored only on this computer, in %LOCALAPPDATA%\\MiCorreo. SomeMail has no telemetry or servers of its own."),
    };

    public static event Action? Changed;

    public static bool IsSpanish { get; private set; }

    public static void Apply(AppLanguage language)
    {
        var spanish = language switch
        {
            AppLanguage.Spanish => true,
            AppLanguage.English => false,
            _ => SystemUICulture.TwoLetterISOLanguageName == "es",
        };

        var resources = Application.Current.Resources;
        foreach (var (key, text) in Texts)
        {
            resources[KeyPrefix + key] = spanish ? text.Es : text.En;
        }

        var changed = spanish != IsSpanish;
        IsSpanish = spanish;
        if (changed)
        {
            Changed?.Invoke();
        }
    }

    public static string Get(string key) =>
        Texts.TryGetValue(key, out var text) ? (IsSpanish ? text.Es : text.En) : key;

    public static string Format(string key, object? arg) => string.Format(Get(key), arg);
}
