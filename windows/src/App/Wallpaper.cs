using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kit;
using Persiana.Core;

namespace Persiana;

/// What Windows shows on one display: a picture and how it fits, or no picture and only the colour.
readonly record struct Paper(string? File, DateTime Changed, Fit Fit, uint Color);

/// Reads the user's wallpaper and draws it again, pixel for pixel where possible. It never changes it.
static class Wallpaper
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        Native.RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(Fit fit);
        Fit GetPosition();
    }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaper { }

    /// Windows keeps its own copy of the picture here. It serves when the original is gone.
    public static readonly string Copies = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes");

    /// One for each of the displays, or null while Explorer gives no answer.
    public static Paper[]? Read(Box[] screens)
    {
        IDesktopWallpaper? w = null;
        try
        {
            w = (IDesktopWallpaper)new DesktopWallpaper(); var fit = w.GetPosition(); uint color = w.GetBackgroundColor(), n = w.GetMonitorDevicePathCount();
            var all = new Paper[screens.Length]; for (int i = 0; i < all.Length; i++) all[i] = Of(null, fit, color, w);
            for (uint k = 0; k < n; k++)
                try
                {
                    var id = w.GetMonitorDevicePathAt(k); var r = w.GetMonitorRECT(id);
                    int i = Array.IndexOf(screens, new Box(r.Left, r.Top, r.Width, r.Height)); if (i >= 0) all[i] = Of(id, fit, color, w);
                }
                catch (COMException) { } // a display that is no longer connected
            return all;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException) { return null; }
        finally { if (w != null) Marshal.ReleaseComObject(w); }
    }
    static Paper Of(string? monitor, Fit fit, uint color, IDesktopWallpaper w)
    {
        string? file = null; try { file = w.GetWallpaper(monitor); } catch (COMException) { }
        if (string.IsNullOrEmpty(file)) return new(null, default, fit, color);
        if (!File.Exists(file)) file = Path.Combine(Copies, "TranscodedWallpaper");
        return new(file, File.GetLastWriteTimeUtc(file), fit, color);
    }

    /// The display as Windows draws it, blue first. Null while the file can't be read, for example because it is being written.
    public static uint[]? Draw(Paper p, Box screen, Box all)
    {
        var visual = new DrawingVisual(); int w = screen.Width, h = screen.Height;
        try
        {
            using (var c = visual.RenderOpen())
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)p.Color, (byte)(p.Color >> 8), (byte)(p.Color >> 16))), null, new Rect(0, 0, w, h));
                if (p.File != null)
                {
                    var i = Load(p.File); var b = Fitting.Place(p.Fit, i.PixelWidth, i.PixelHeight, screen, all);
                    RenderOptions.SetBitmapScalingMode(visual, b.Width == i.PixelWidth && b.Height == i.PixelHeight ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
                    if (p.Fit == Fit.Tile) for (int y = b.Y; y < h; y += b.Height) for (int x = b.X; x < w; x += b.Width) c.DrawImage(i, new Rect(x, y, b.Width, b.Height));
                    else c.DrawImage(i, new Rect(b.X, b.Y, b.Width, b.Height));
                }
            }
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(visual); var pixels = new uint[w * h]; r.CopyPixels(pixels, w * 4, 0); return pixels;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or COMException or ArgumentException or OverflowException) { Host.Log($"could not read the wallpaper: {e.Message}"); return null; }
    }
    static BitmapSource Load(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var f = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; f.Freeze(); return f;
    }
}
