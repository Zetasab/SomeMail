using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SomeMail.Services;

public sealed class SavedWindowPlacement
{
    // En píxeles físicos y coordenadas de "workspace", tal como los da GetWindowPlacement
    public int Left { get; set; }

    public int Top { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public bool Maximized { get; set; }
}

// Se usa Get/SetWindowPlacement en vez de Left/Top/Width/Height de WPF porque guarda el tamaño
// "normal" aunque la ventana esté maximizada o minimizada y no depende de la escala de cada monitor.
public static class WindowPlacementService
{
    private const int MinVisibleWidth = 120;
    private const int MinVisibleHeight = 32;

    public static SavedWindowPlacement? Capture(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        var placement = WINDOWPLACEMENT.Create();
        if (!GetWindowPlacement(hwnd, ref placement))
        {
            return null;
        }

        var rect = placement.rcNormalPosition;
        if (rect.Right <= rect.Left || rect.Bottom <= rect.Top)
        {
            return null;
        }

        // Si está minimizada, lo que importa es cómo volverá al restaurarla
        var maximized = placement.showCmd == SW_SHOWMAXIMIZED
            || (placement.showCmd == SW_SHOWMINIMIZED && (placement.flags & WPF_RESTORETOMAXIMIZED) != 0);

        return new SavedWindowPlacement
        {
            Left = rect.Left,
            Top = rect.Top,
            Width = rect.Right - rect.Left,
            Height = rect.Bottom - rect.Top,
            Maximized = maximized,
        };
    }

    // Se llama en SourceInitialized: la ventana ya tiene HWND pero aún no se ha mostrado.
    // Solo fija el rectángulo normal; el estado maximizado lo aplica WPF con WindowState.
    public static bool TryRestore(Window window, SavedWindowPlacement saved)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || saved.Width <= 0 || saved.Height <= 0)
        {
            return false;
        }

        // Si ya no cae en ninguna pantalla visible se deja el tamaño y la posición por defecto
        if (FitToVisibleMonitor(saved) is not { } rect)
        {
            return false;
        }

        var placement = WINDOWPLACEMENT.Create();
        placement.showCmd = SW_HIDE;
        placement.rcNormalPosition = rect;
        return SetWindowPlacement(hwnd, ref placement);
    }

    // Comprueba que la barra de título cae en algún monitor (puede haber cambiado la configuración
    // de pantallas) y encaja la ventana en el área de trabajo de ese monitor si no cabe.
    private static RECT? FitToVisibleMonitor(SavedWindowPlacement saved)
    {
        // rcNormalPosition está en coordenadas de workspace: difieren de las de pantalla solo
        // cuando la barra de tareas del monitor principal está arriba o a la izquierda
        var offset = WorkspaceOffset();
        var screen = new RECT
        {
            Left = saved.Left + offset.X,
            Top = saved.Top + offset.Y,
            Right = saved.Left + saved.Width + offset.X,
            Bottom = saved.Top + saved.Height + offset.Y,
        };

        var titleBar = screen with { Bottom = screen.Top + MinVisibleHeight };
        var monitor = MonitorFromRect(ref titleBar, MONITOR_DEFAULTTONULL);
        if (monitor == IntPtr.Zero || GetMonitorInfo(monitor) is not { } info)
        {
            return null;
        }

        var work = info.rcWork;
        var visibleWidth = Math.Min(titleBar.Right, work.Right) - Math.Max(titleBar.Left, work.Left);
        var visibleHeight = Math.Min(titleBar.Bottom, work.Bottom) - Math.Max(titleBar.Top, work.Top);
        if (visibleWidth < MinVisibleWidth || visibleHeight < MinVisibleHeight / 2)
        {
            return null;
        }

        var width = Math.Min(saved.Width, work.Right - work.Left);
        var height = Math.Min(saved.Height, work.Bottom - work.Top);
        var left = Math.Clamp(screen.Left, work.Left, work.Right - width);
        var top = Math.Clamp(screen.Top, work.Top, work.Bottom - height);

        return new RECT
        {
            Left = left - offset.X,
            Top = top - offset.Y,
            Right = left + width - offset.X,
            Bottom = top + height - offset.Y,
        };
    }

    private static (int X, int Y) WorkspaceOffset()
    {
        var primary = MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY);
        return GetMonitorInfo(primary) is { } info
            ? (info.rcWork.Left - info.rcMonitor.Left, info.rcWork.Top - info.rcMonitor.Top)
            : (0, 0);
    }

    private static MONITORINFO? GetMonitorInfo(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(monitor, ref info) ? info : null;
    }

    private const int SW_HIDE = 0;
    private const int SW_SHOWMINIMIZED = 2;
    private const int SW_SHOWMAXIMIZED = 3;
    private const int WPF_RESTORETOMAXIMIZED = 0x2;
    private const uint MONITOR_DEFAULTTONULL = 0;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;

    [StructLayout(LayoutKind.Sequential)]
    private record struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT
    {
        public int length;
        public int flags;
        public int showCmd;
        public POINT ptMinPosition;
        public POINT ptMaxPosition;
        public RECT rcNormalPosition;

        public static WINDOWPLACEMENT Create() => new() { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT placement);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT placement);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref RECT rect, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
}
