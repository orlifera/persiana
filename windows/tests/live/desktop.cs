// What live.ps1 needs besides kit.ps1: sets the wallpaper as Settings does, finds windows inside Explorer's, compares pictures.
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
public static class Desk {
  public delegate bool Each(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, Each e, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder t, int n);
  [StructLayout(LayoutKind.Sequential)] public struct R { public int Left, Top, Right, Bottom; }
  [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface I {
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] string f);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i);
    uint GetMonitorDevicePathCount();
    R GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string m);
    void SetBackgroundColor(uint c); uint GetBackgroundColor(); void SetPosition(int p); int GetPosition();
    void SetSlideshow(IntPtr items); IntPtr GetSlideshow(); void SetSlideshowOptions(int o, uint tick); void GetSlideshowOptions(out int o, out uint tick);
    void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string m, int direction); int GetStatus(); void Enable(bool on);
  }
  [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class C { }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr c, ref Guid g, out IntPtr o);
  [DllImport("shell32.dll", PreserveSig = false)] static extern void SHCreateShellItemArrayFromShellItem(IntPtr i, ref Guid g, out IntPtr o);
  static I Get() { return (I)new C(); }
  /// file "" is no picture, only the colour (0xBBGGRR). fit: 0 centre, 1 tile, 2 stretch, 3 fit, 4 fill, 5 span.
  public static void Set(string file, int fit, uint color) { var w = Get(); w.SetPosition(fit); w.SetBackgroundColor(color); w.SetWallpaper(null, file); }
  /// The picture, how it fits, the colour, whether it is on, and the number of displays.
  public static string State() { var w = Get(); return w.GetWallpaper(null) + "|" + w.GetPosition() + "|" + w.GetBackgroundColor().ToString("X6") + "|" + w.GetStatus() + "|" + w.GetMonitorDevicePathCount(); }
  public static void Slideshow(string folder) {
    Guid item = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), array = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"); IntPtr i, a;
    SHCreateItemFromParsingName(folder, IntPtr.Zero, ref item, out i); SHCreateShellItemArrayFromShellItem(i, ref array, out a); var w = Get(); w.SetSlideshow(a); w.SetSlideshowOptions(0, 86400000);
  }
  public static void Next() { Get().AdvanceSlideshow(null, 0); }
  static string Name(IntPtr h) { var b = new StringBuilder(256); GetClassName(h, b, 256); return b.ToString(); }
  /// The windows of a process inside the desktop, as "parent class > left,top,right,bottom".
  public static string[] Under(uint pid) {
    var l = new List<string>(); EnumWindows((top, _) => { var n = Name(top); if (n == "Progman" || n == "WorkerW") EnumChildWindows(top, (h, __) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { R r; GetWindowRect(h, out r); l.Add(Name(GetParent(h)) + " > " + r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom); } return true; }, IntPtr.Zero); return true; }, IntPtr.Zero); return l.ToArray();
  }
  public static string Tree() { var s = new StringBuilder(); EnumWindows((top, _) => { var n = Name(top); if (n == "Progman" || n == "WorkerW") { s.AppendLine(n + " visible " + IsWindowVisible(top)); EnumChildWindows(top, (h, __) => { R r; GetWindowRect(h, out r); s.AppendLine("  " + Name(h) + " in " + Name(GetParent(h)) + " " + r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom + " visible " + IsWindowVisible(h)); return true; }, IntPtr.Zero); } return true; }, IntPtr.Zero); return s.ToString(); }
  [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint p, IntPtr v, uint f);
  /// "Animation effects" in Settings.
  public static void Animations(bool on) { SystemParametersInfo(0x1043, 0, (IntPtr)(on ? 1 : 0), 3); }
  /// The rectangle where two pictures differ: left, top, width, height.
  public static int[] Changed(int[] a, int[] b, int width, int x0, int y0, int x1, int y1) {
    int l = x1, t = y1, r = x0, e = y0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (((a[y * width + x] ^ b[y * width + x]) & 0xF0F0F0) != 0) { l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); e = Math.Max(e, y); } return new[] { l, t, r - l, e - t };
  }
  /// The share of pixels in a rectangle, in percent, where a colour differs by more than `by`.
  public static double Off(int[] a, int[] b, int width, int x0, int y0, int x1, int y1, int by) {
    long off = 0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int p = a[y * width + x], q = b[y * width + x]; for (int s = 0; s < 24; s += 8) if (Math.Abs((p >> s & 255) - (q >> s & 255)) > by) { off++; break; } }
    return 100.0 * off / ((long)(x1 - x0) * (y1 - y0));
  }
  /// The share of areas of 8 x 8 pixels, in percent, whose average colour differs by more than `by`.
  public static double Areas(int[] a, int[] b, int width, int x0, int y0, int x1, int y1, int by) {
    int all = 0, off = 0; for (int y = y0; y + 8 <= y1; y += 8) for (int x = x0; x + 8 <= x1; x += 8) { all++; for (int s = 0; s < 24; s += 8) { int d = 0; for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) d += (a[(y + j) * width + x + i] >> s & 255) - (b[(y + j) * width + x + i] >> s & 255); if (Math.Abs(d) > by * 64) { off++; break; } } }
    return Math.Round(100.0 * off / all, 2);
  }
}
