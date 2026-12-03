using System.Runtime.InteropServices;
using Windows.ApplicationModel.Activation;

namespace SomeMail.Services;

// Distingue la app instalada como MSIX (con identidad de paquete) de la ejecución desde bin\
public static class PackageInfo
{
    private const int AppModelErrorNoPackage = 15700;

    public static bool IsPackaged { get; } = DetectPackage();

    public static bool WasLaunchedByStartupTask()
    {
        if (!IsPackaged)
        {
            return false;
        }

        try
        {
            return Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
        }
        catch (Exception ex)
        {
            Log.Error("Read activation kind", ex);
            return false;
        }
    }

    private static bool DetectPackage()
    {
        var length = 0;
        return GetCurrentPackageFullName(ref length, IntPtr.Zero) != AppModelErrorNoPackage;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);
}
