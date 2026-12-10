using System.Diagnostics;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace SomeMail.Services;

// Instalada como MSIX se usa la StartupTask del manifiesto (Windows ignora la clave Run para apps
// empaquetadas); como exe suelto se usa la clave Run del usuario. El estado real vive en el
// sistema y no en settings.json, para no desincronizarse si se cambia desde el Administrador de tareas.
public static class StartupRegistration
{
    public const string MinimizedArgument = "--minimized";
    public const string StartupTaskId = "SomeMailStartup";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SomeMail";

    // Publicada en un solo archivo no hay SomeMail.dll al lado; en bin\ sí, y ahí el exe no funciona copiado solo
    public static bool IsSingleFileExe => !File.Exists(Path.Combine(AppContext.BaseDirectory, "SomeMail.dll"));

    public static async Task<bool> IsEnabledAsync()
    {
        if (PackageInfo.IsPackaged)
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            return IsOn(task.State);
        }

        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string;
    }

    // Devuelve el estado final: Windows puede negarse si el usuario lo desactivó en el Administrador de tareas
    public static async Task<bool> SetEnabledAsync(bool enabled)
    {
        if (PackageInfo.IsPackaged)
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (!enabled)
            {
                task.Disable();
                return false;
            }

            return IsOn(await task.RequestEnableAsync());
        }

        if (enabled)
        {
            var exe = await Task.Run(PrepareStartupExe);
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            key.SetValue(ValueName, BuildRunCommand(exe));
        }
        else
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            await Task.Run(RemoveInstalledCopyIfUnused);
        }

        return enabled;
    }

    // Con el arranque activado, abrir una versión más nueva del exe actualiza la copia instalada,
    // y la entrada se corrige si apunta a otro sitio
    public static void RefreshRunEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        if (key?.GetValue(ValueName) is not string current)
        {
            return;
        }

        var command = BuildRunCommand(PrepareStartupExe());
        if (current != command)
        {
            key.SetValue(ValueName, command);
        }
    }

    // Una entrada Run creada por la versión de desarrollo arrancaría el exe de bin\ además del instalado
    public static void RemoveLegacyRunEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    // También la usa el acceso directo del menú Inicio
    public static string EnsureInstalledCopy() => PrepareStartupExe();

    // La copia se borra solo cuando ya no la usan ni el arranque con Windows ni el acceso del menú Inicio
    public static void RemoveInstalledCopyIfUnused()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
        {
            if (key?.GetValue(ValueName) is string || File.Exists(StartMenuShortcut.ShortcutPath))
            {
                return;
            }
        }

        RemoveInstalledCopy();
    }

    // El exe suelto se copia a una ruta fija: así moverlo o borrarlo de Descargas no rompe el arranque
    private static string PrepareStartupExe()
    {
        var current = Environment.ProcessPath!;
        if (!IsSingleFileExe || IsRunningFromInstallDir(current))
        {
            return current;
        }

        var target = AppPaths.InstalledExe;
        if (File.Exists(target) && GetVersion(current) <= GetVersion(target))
        {
            return target;
        }

        Directory.CreateDirectory(AppPaths.InstallDir);
        var temp = target + ".tmp";
        File.Copy(current, temp, overwrite: true);
        File.Move(temp, target, overwrite: true);
        return target;
    }

    private static void RemoveInstalledCopy()
    {
        // No se puede borrar el exe que está en marcha; se queda y la próxima vez se reutiliza
        if (IsRunningFromInstallDir(Environment.ProcessPath!) || !File.Exists(AppPaths.InstalledExe))
        {
            return;
        }

        try
        {
            File.Delete(AppPaths.InstalledExe);
            if (!Directory.EnumerateFileSystemEntries(AppPaths.InstallDir).Any())
            {
                Directory.Delete(AppPaths.InstallDir);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Remove installed copy", ex);
        }
    }

    private static bool IsRunningFromInstallDir(string exePath) =>
        string.Equals(Path.GetFullPath(exePath), Path.GetFullPath(AppPaths.InstalledExe), StringComparison.OrdinalIgnoreCase);

    private static Version GetVersion(string exePath) =>
        Version.TryParse(FileVersionInfo.GetVersionInfo(exePath).FileVersion, out var version) ? version : new Version(0, 0);

    private static string BuildRunCommand(string exePath) => $"\"{exePath}\" {MinimizedArgument}";

    private static bool IsOn(StartupTaskState state) =>
        state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
}
