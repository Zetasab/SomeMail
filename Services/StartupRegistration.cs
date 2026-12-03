using Microsoft.Win32;
using Windows.ApplicationModel;

namespace SomeMail.Services;

// Instalada como MSIX se usa la StartupTask del manifiesto (Windows ignora la clave Run para apps
// empaquetadas); ejecutada desde bin\ se usa la clave Run del usuario. El estado real vive en el
// sistema y no en settings.json, para no desincronizarse si se cambia desde el Administrador de tareas.
public static class StartupRegistration
{
    public const string MinimizedArgument = "--minimized";
    public const string StartupTaskId = "SomeMailStartup";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SomeMail";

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

        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {MinimizedArgument}");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        return enabled;
    }

    // Una entrada Run creada por la versión de desarrollo arrancaría el exe de bin\ además del instalado
    public static void RemoveLegacyRunEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static bool IsOn(StartupTaskState state) =>
        state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
}
