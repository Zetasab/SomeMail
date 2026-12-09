using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SomeMail.Services;

// Icono propio de una cuenta: se guarda una copia recortada en cuadrado, así no depende del archivo original
public static class AccountIcons
{
    private const int StoredSize = 128;

    public static string GetPath(string accountId) => Path.Combine(AppPaths.AccountIconsDir, accountId + ".png");

    public static BitmapSource? Load(string accountId)
    {
        var path = GetPath(accountId);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            // Desde memoria: BitmapImage cachea por ruta y no vería el icono nuevo si se reemplaza
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(File.ReadAllBytes(path));
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException)
        {
            Log.Error("Load account icon", ex);
            return null;
        }
    }

    public static BitmapSource? TryCreateFromFile(string sourcePath)
    {
        try
        {
            BitmapSource source;
            using (var stream = new MemoryStream(File.ReadAllBytes(sourcePath)))
            {
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                // Los .ico traen varios tamaños: el más grande es el que mejor se ve reducido
                source = decoder.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).First();
            }

            var side = Math.Min(source.PixelWidth, source.PixelHeight);
            var cropped = new CroppedBitmap(source, new Int32Rect(
                (source.PixelWidth - side) / 2, (source.PixelHeight - side) / 2, side, side));

            var size = Math.Min(side, StoredSize);
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawImage(cropped, new Rect(0, 0, size, size));
            }

            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException
            or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Log.Error("Read account icon", ex);
            return null;
        }
    }

    public static bool TrySave(string accountId, BitmapSource icon)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.AccountIconsDir);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(icon));
            using var file = File.Create(GetPath(accountId));
            encoder.Save(file);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Save account icon", ex);
            return false;
        }
    }

    public static void Delete(string accountId)
    {
        try
        {
            File.Delete(GetPath(accountId));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Delete account icon", ex);
        }
    }
}
