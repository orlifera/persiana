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
        // A DrawingVisual ignores the scaling mode, and fine detail turns into speckles. A group heeds it.
        var visual = new DrawingVisual(); var group = new DrawingGroup(); int w = screen.Width, h = screen.Height;
        try
        {
            using (var c = group.Open())
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)p.Color, (byte)(p.Color >> 8), (byte)(p.Color >> 16))), null, new Rect(0, 0, w, h));
                if (p.File != null)
                {
                    var i = Load(p.File); var b = Fitting.Place(p.Fit, i.PixelWidth, i.PixelHeight, screen, all);
                    RenderOptions.SetBitmapScalingMode(group, b.Width == i.PixelWidth && b.Height == i.PixelHeight ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
                    if (p.Fit == Fit.Tile) for (int y = b.Y; y < h; y += b.Height) for (int x = b.X; x < w; x += b.Width) c.DrawImage(i, new Rect(x, y, b.Width, b.Height));
                    else c.DrawImage(i, new Rect(b.X, b.Y, b.Width, b.Height));
                }
            }
            using (var c = visual.RenderOpen()) c.DrawDrawing(group);
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(visual); var pixels = new uint[w * h]; r.CopyPixels(pixels, w * 4, 0); return pixels;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or COMException or ArgumentException or OverflowException) { Host.Log($"could not read the wallpaper: {e.Message}"); return null; }
    }
    /// Upright and in the colours of the screen, as Windows does it: photos carry a note on how they were held, and often a colour profile.
    static BitmapSource Load(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var f = BitmapDecoder.Create(s, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0]; BitmapSource i = f; int turn = 1;
        try { if (f.Metadata is BitmapMetadata m && m.GetQuery("System.Photo.Orientation") is ushort o) turn = o; } catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or COMException) { }
        try { if (f.ColorContexts is { Count: > 0 } c) i = new ColorConvertedBitmap(i, c[0], new ColorContext(PixelFormats.Bgra32), PixelFormats.Bgra32); } catch (Exception e) when (e is NotSupportedException or FileFormatException or ArgumentException or COMException or IOException) { i = f; }
        if (turn is > 1 and <= 8)
        {
            var g = new TransformGroup(); if (turn is 2 or 4 or 5 or 7) g.Children.Add(new ScaleTransform(-1, 1));
            g.Children.Add(new RotateTransform(turn switch { 3 or 4 => 180, 6 or 7 => 90, 5 or 8 => 270, _ => 0 })); i = new TransformedBitmap(i, g);
        }
        i = new CachedBitmap(i, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); i.Freeze(); return i;
    }
}
