using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SomeMail.Services;

// WebView2 es una ventana Win32 incrustada (HwndHost): WPF no puede recortarla con CornerRadius
// ni Clip ("airspace"), así que se recorta la propia ventana con una región redondeada.
public static class RoundedCorners
{
    public static void Attach(HwndHost host, double radius)
    {
        host.SizeChanged += (_, _) => Apply(host, radius);
        host.Loaded += (_, _) => Apply(host, radius);
    }

    public static void Apply(HwndHost host, double radius)
    {
        var hwnd = host.Handle;
        if (hwnd == IntPtr.Zero || PresentationSource.FromVisual(host)?.CompositionTarget is not { } target)
        {
            return;
        }

        // La región va en píxeles físicos: hay que aplicar la escala de DPI
        var scale = target.TransformToDevice;
        var width = (int)Math.Ceiling(host.ActualWidth * scale.M11);
        var height = (int)Math.Ceiling(host.ActualHeight * scale.M22);
        var diameter = (int)Math.Round(radius * 2 * scale.M11);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, diameter, diameter);
        // Si SetWindowRgn tiene éxito, el sistema pasa a ser dueño de la región y no hay que borrarla
        if (SetWindowRgn(hwnd, region, true) == 0)
        {
            DeleteObject(region);
        }
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}
