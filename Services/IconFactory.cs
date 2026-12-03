using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SomeMail.Models;

namespace SomeMail.Services;

// Icono provisional dibujado por código hasta que exista el definitivo de la app
public static class IconFactory
{
    private static readonly Color AppAccent = Color.FromRgb(0x3B, 0x6E, 0xF6);
    private static readonly Color UnreadDot = Color.FromRgb(0xF9, 0x73, 0x16);
    private static readonly Color BadgeRed = Color.FromRgb(0xD9, 0x30, 0x25);
    private static readonly Typeface SemiBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public static BitmapSource WindowIcon { get; } = CreateAppIcon(64, showUnreadDot: false);

    public static DrawingImage GmailLogo { get; } = CreateGmailLogo();

    public static BitmapSource RenderToBitmap(ImageSource image, int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(image, new Rect(0, 0, size, size));
        }

        return Render(visual, size);
    }

    // Logo de Gmail (versión 2020) en su viewBox original 52,42 88x66, centrado en un lienzo cuadrado
    private static DrawingImage CreateGmailLogo()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(52, 31, 88, 88))));
        AddPath(group, "#4285F4", "M58 108h14V74L52 59v43c0 3.32 2.69 6 6 6");
        AddPath(group, "#34A853", "M120 108h14c3.32 0 6-2.69 6-6V59l-20 15");
        AddPath(group, "#FBBC04", "M120 48v26l20-15v-8c0-7.42-8.47-11.65-14.4-7.2");
        AddPath(group, "#EA4335", "M72 74V48l24 18 24-18v26L96 92");
        AddPath(group, "#C5221F", "M52 51v8l20 15V48l-5.6-4.2c-5.94-4.45-14.4-.22-14.4 7.2");

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void AddPath(DrawingGroup group, string color, string data)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        group.Children.Add(new GeometryDrawing(brush, null, Geometry.Parse(data)));
    }

    public static BitmapSource CreateAppIcon(int size, bool showUnreadDot)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            double s = size;
            dc.DrawRoundedRectangle(new SolidColorBrush(AppAccent), null, new Rect(0, 0, s, s), s * 0.24, s * 0.24);

            var pen = new Pen(Brushes.White, s * 0.075)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
            };
            var envelope = new Rect(s * 0.2, s * 0.3, s * 0.6, s * 0.42);
            dc.DrawRoundedRectangle(null, pen, envelope, s * 0.05, s * 0.05);

            var flap = new StreamGeometry();
            using (var g = flap.Open())
            {
                g.BeginFigure(new Point(envelope.Left + s * 0.04, envelope.Top + s * 0.05), false, false);
                g.LineTo(new Point(envelope.Left + envelope.Width / 2, envelope.Top + envelope.Height * 0.55), true, true);
                g.LineTo(new Point(envelope.Right - s * 0.04, envelope.Top + s * 0.05), true, true);
            }

            flap.Freeze();
            dc.DrawGeometry(null, pen, flap);

            if (showUnreadDot)
            {
                var r = s * 0.18;
                dc.DrawEllipse(new SolidColorBrush(UnreadDot), new Pen(Brushes.White, s * 0.05), new Point(s - r, r), r, r);
            }
        }

        return Render(visual, size);
    }

    public static BitmapSource CreateTaskbarBadge(int count)
    {
        const int size = 32;
        var text = count > 99 ? "99+" : count.ToString(CultureInfo.InvariantCulture);
        var fontSize = text.Length switch { 1 => 20, 2 => 16, _ => 12 };

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawEllipse(new SolidColorBrush(BadgeRed), null, new Point(size / 2.0, size / 2.0), size / 2.0, size / 2.0);
            var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, SemiBold, fontSize, Brushes.White, 1.0);
            dc.DrawText(formatted, new Point((size - formatted.Width) / 2, (size - formatted.Height) / 2));
        }

        return Render(visual, size);
    }

    public static ImageSource CreateProviderFallback(MailProvider provider)
    {
        var (color, letter) = provider switch
        {
            MailProvider.Gmail => (Color.FromRgb(0xEA, 0x43, 0x35), "G"),
            _ => (Color.FromRgb(0x0F, 0x6C, 0xBD), "O"),
        };

        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(color), null, new RectangleGeometry(new Rect(0, 0, 32, 32), 8, 8)));
        var formatted = new FormattedText(letter, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Bold, 19, Brushes.White, 1.0);
        var glyph = formatted.BuildGeometry(new Point((32 - formatted.Width) / 2, (32 - formatted.Height) / 2));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, glyph));

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static BitmapSource Render(Visual visual, int size)
    {
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
