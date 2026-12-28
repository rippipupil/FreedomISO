using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Carga el icono real de cada programa. Devuelve null si no tiene o no se puede leer.</summary>
static class Icons
{
    const int Pixels = 80;

    public static ImageSource? Load(AppItem app)
    {
        if (string.IsNullOrEmpty(app.Icon)) return null;
        try
        {
            var (file, index) = DesktopEntry.SplitIcon(app.Icon!);
            if (!File.Exists(file)) return null;
            return Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" ? FromImage(file) : FromIcon(file, index);
        }
        catch (Exception) { return null; }
    }

    static ImageSource FromImage(string file)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = Pixels;
        image.UriSource = new Uri(file);
        image.EndInit();
        image.Freeze();
        return image;
    }

    static ImageSource? FromIcon(string file, int index)
    {
        var handles = new IntPtr[1];
        var count = PrivateExtractIconsW(file, index, Pixels, Pixels, handles, new uint[1], 1, 0);
        if (count is 0 or uint.MaxValue || handles[0] == IntPtr.Zero) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { DestroyIcon(handles[0]); }
    }

    /// <summary>Un dibujo negro sobre transparente no se vería en la ventana negra: necesita un fondo claro.</summary>
    public static bool IsDarkGlyph(ImageSource image)
    {
        if (image is not BitmapSource source) return false;
        var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var stride = bitmap.PixelWidth * 4;
        var data = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(data, stride, 0);
        int solid = 0, dark = 0;
        for (var i = 0; i < data.Length; i += 4)
        {
            if (data[i + 3] < 128) continue;
            solid++;
            if (data[i] < 60 && data[i + 1] < 60 && data[i + 2] < 60) dark++;
        }
        return solid > 0 && solid < data.Length / 4 * 0.9 && dark > solid * 0.95;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint PrivateExtractIconsW(string file, int index, int cx, int cy, [Out] IntPtr[] icons, [Out] uint[] ids, uint count, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
}
