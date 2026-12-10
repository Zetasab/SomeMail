using System.Runtime.InteropServices;

namespace SomeMail.Services;

// El exe suelto no aparece en el buscador de Windows: el buscador encuentra las apps por sus
// accesos directos del menú Inicio. El acceso apunta a la copia de %LOCALAPPDATA%\Programs\SomeMail
// (la misma que usa "Iniciar con Windows") para no romperse si se mueve o se borra el exe descargado.
public static class StartMenuShortcut
{
    public static string ShortcutPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SomeMail.lnk");

    // Instalada como MSIX ya sale en el menú Inicio; en bin\ (desarrollo) no tiene sentido
    public static bool IsSupported => !PackageInfo.IsPackaged && StartupRegistration.IsSingleFileExe;

    public static void TrySync(bool enabled)
    {
        if (!IsSupported)
        {
            return;
        }

        try
        {
            if (enabled)
            {
                Create(StartupRegistration.EnsureInstalledCopy());
            }
            else
            {
                Remove();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or InvalidOperationException)
        {
            Log.Error("Sync Start menu shortcut", ex);
        }
    }

    private static void Create(string exePath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell is not available");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            // CreateShortcut abre el existente si ya hay uno: solo se reescribe si apunta a otro sitio
            dynamic link = shell.CreateShortcut(ShortcutPath);
            try
            {
                if (File.Exists(ShortcutPath)
                    && string.Equals((string)link.TargetPath, exePath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                link.TargetPath = exePath;
                link.WorkingDirectory = Path.GetDirectoryName(exePath);
                link.IconLocation = exePath + ",0";
                link.Description = "SomeMail";
                link.Save();
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void Remove()
    {
        if (File.Exists(ShortcutPath))
        {
            File.Delete(ShortcutPath);
        }

        StartupRegistration.RemoveInstalledCopyIfUnused();
    }
}
