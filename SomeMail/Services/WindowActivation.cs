using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SomeMail.Services;

// Windows no deja que un proceso en segundo plano se ponga delante por su cuenta (foreground lock):
// Activate() falla en silencio y la ventana aparece detrás de las demás.
public static class WindowActivation
{
    private const int ASFW_ANY = -1;

    // Lo llama la segunda instancia, que sí tiene permiso porque la acaba de abrir el usuario,
    // para cedérselo a la instancia que ya estaba en la bandeja
    public static void AllowOtherProcessToActivate() => AllowSetForegroundWindow(ASFW_ANY);

    public static void BringToFront(Window window)
    {
        window.Activate();
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || GetForegroundWindow() == hwnd)
        {
            return;
        }

        // Si aún no tenemos permiso, al menos se sube por encima del resto en el orden Z
        window.Topmost = true;
        window.Topmost = false;
        SetForegroundWindow(hwnd);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
