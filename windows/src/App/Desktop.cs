using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Kit;
using Persiana.Core;
using Forms = System.Windows.Forms;

namespace Persiana;

/// A window on every display, under the icons, with the wallpaper and the light on it. Windows has no see-through
/// windows there, so the wallpaper is drawn again. All of it lives on its own thread: a child of Explorer's window shares
/// Explorer's input, and neither must wait for the other.
sealed class Desktop
{
    /// One display.
    sealed unsafe class Pane : Forms.NativeWindow, IDisposable
    {
        public readonly Box Screen; public Paper Paper; readonly Shade shade; readonly IntPtr dc, bitmap, old; readonly uint* bits; readonly Action lost;
        uint[] wall; bool closing;
        int W => Screen.Width; int H => Screen.Height;
        Span<uint> Picture => new(bits, W * H);

        public Pane(IntPtr host, Box screen, Paper paper, uint[] wall, Action lost)
        {
            Screen = screen; Paper = paper; this.wall = wall; this.lost = lost; shade = new Shade(W, H);
            var i = new Native.BITMAPINFO { Size = 40, Width = W, Height = -H, Planes = 1, Bits = 32 };
            dc = Native.CreateCompatibleDC(IntPtr.Zero); bitmap = Native.CreateDIBSection(dc, ref i, 0, out var p, IntPtr.Zero, 0); if (bitmap == IntPtr.Zero) { Native.DeleteDC(dc); throw new OutOfMemoryException("no room for a picture of the desktop"); }
            old = Native.SelectObject(dc, bitmap); bits = (uint*)p;
            var at = new Native.POINT { X = screen.X, Y = screen.Y }; Native.ScreenToClient(host, ref at);
            CreateHandle(new Forms.CreateParams
            {
                Caption = "Persiana light", Parent = host, X = at.X, Y = at.Y, Width = W, Height = H, Style = unchecked((int)(Native.WS_CHILD | Native.WS_DISABLED | Native.WS_CLIPSIBLINGS)),
                ExStyle = (int)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | 4 /* no word to the parent */),
            });
            // Since Windows 11 24H2 Explorer's desktop has no surface of its own to draw on. A layered window brings one along.
            Native.SetLayeredWindowAttributes(Handle, 0, 255, Native.LWA_ALPHA);
        }
        /// Right under the icons, if they are in the same window.
        public void Show(IntPtr host)
        {
            var icons = Native.FindWindowEx(host, IntPtr.Zero, "SHELLDLL_DefView", null);
            Native.SetWindowPos(Handle, icons == IntPtr.Zero ? Native.HWND_TOP : icons, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }
        /// Whether it is still between the icons and Explorer's own wallpaper.
        public bool InPlace(IntPtr host)
        {
            var h = Native.FindWindowEx(host, IntPtr.Zero, "SHELLDLL_DefView", null); if (h == IntPtr.Zero) return true;
            while ((h = Native.GetWindow(h, Native.GW_HWNDNEXT)) != IntPtr.Zero && Native.ClassName(h) != "WorkerW") if (h == Handle) return true;
            return false;
        }
        public void Change(Paper p, uint[] w) { Paper = p; wall = w; }
        public void Paint(Shade.Values v) { Native.GdiFlush(); shade.Paint(v, wall, Picture); Blit([new(0, 0, W, H)]); }
        public void Move(float time)
        {
            var changed = new List<Box>(); Native.GdiFlush(); shade.Move(time, wall, Picture, (x0, y0, x1, y1) => changed.Add(new(x0, y0, x1 - x0, y1 - y0))); Blit(changed);
        }
        void Blit(List<Box> all)
        {
            var to = Native.GetDC(Handle); if (to == IntPtr.Zero) return;
            foreach (var b in all) Native.BitBlt(to, b.X, b.Y, b.Width, b.Height, dc, b.X, b.Y, Native.SRCCOPY);
            Native.ReleaseDC(Handle, to);
        }
        protected override void WndProc(ref Forms.Message m)
        {
            switch (m.Msg)
            {
                case Native.WM_PAINT:
                    var to = Native.BeginPaint(Handle, out var p); var r = p.Rect;
                    Native.BitBlt(to, r.Left, r.Top, r.Width, r.Height, dc, r.Left, r.Top, Native.SRCCOPY); Native.EndPaint(Handle, ref p); return;
                case Native.WM_ERASEBKGND: m.Result = 1; return;
                case Native.WM_NCHITTEST: m.Result = -1; return; // nothing here to click on
                case Native.WM_NCDESTROY: base.WndProc(ref m); if (!closing) lost(); return;
            }
            base.WndProc(ref m);
        }
        public void Dispose()
        {
            closing = true; DestroyHandle(); Native.SelectObject(dc, old); Native.DeleteObject(bitmap); Native.DeleteDC(dc);
        }
    }

    const double Rate = 12; // pictures per second, for the leaves
    readonly Dispatcher own; readonly Func<double> time; readonly DispatcherTimer frame, check, soon; readonly List<Pane> panes = []; readonly FileSystemWatcher? copies;
    IntPtr host; Shade.Values? wanted, drawn; bool moving, away, covered, silent;

    /// `time` is the clock of the leaves, in seconds.
    public Desktop(Func<double> time)
    {
        this.time = time; Dispatcher? d = null; using var ready = new ManualResetEventSlim();
        var t = new Thread(() => { d = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "desktop" }; t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait();
        own = d!; own.UnhandledException += (_, e) => { Host.Log($"unhandled on the desktop: {e.Exception}"); e.Handled = true; };
        DispatcherTimer Timer(double seconds, Action a) { var x = new DispatcherTimer(DispatcherPriority.Normal, own) { Interval = TimeSpan.FromSeconds(seconds) }; x.Tick += (_, _) => a(); return x; }
        frame = Timer(1 / Rate, Frame); check = Timer(5, Check); soon = Timer(0.3, () => { soon!.Stop(); Check(); });
        try
        {
            copies = new FileSystemWatcher(Wallpaper.Copies) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
            copies.Changed += (_, _) => Look(); copies.Created += (_, _) => Look(); copies.Renamed += (_, _) => Look(); copies.EnableRaisingEvents = true;
        }
        catch (ArgumentException) { } // no such folder: the check every few seconds is enough
    }

    /// The light from now on. Null takes the windows away, and Windows' own wallpaper is back.
    public void Show(Shade.Values? v, bool moves) => own.BeginInvoke(() =>
    {
        wanted = v; moving = moves;
        if (v == null) { Clear(); check.Stop(); frame.Stop(); soon.Stop(); return; }
        if (panes.Count == 0) Check(); else if (!away && drawn?.Near(v.Value) != true) Paint();
        check.Start(); Schedule();
    });
    /// Nobody is looking: the screen is locked or switched off.
    public void Away(bool on) => own.BeginInvoke(() => { away = on; Schedule(); if (!on && wanted != null) { Check(); Paint(); } });
    /// The wallpaper, the displays or Explorer may have changed. Several calls in a row count as one.
    public void Look() => own.BeginInvoke(() => { if (wanted == null) return; soon.Stop(); soon.Start(); });
    public void Close() => own.Invoke(Clear);

    void Clear()
    {
        if (panes.Count == 0) return;
        foreach (var p in panes) p.Dispose(); panes.Clear(); drawn = null;
        if (Native.IsWindow(host)) Native.RedrawWindow(host, IntPtr.Zero, IntPtr.Zero, Native.RDW_INVALIDATE | Native.RDW_ERASE | Native.RDW_ALLCHILDREN);
        GC.Collect();
    }
    void Paint() { if (wanted is not { } v) return; drawn = v; foreach (var p in panes) p.Paint(v with { Time = (float)time() }); }

    /// Makes the windows if they are missing, and follows the wallpaper.
    void Check()
    {
        if (wanted == null || away) return;
        var screens = Display.All().Select(d => new Box(d.Bounds.Left, d.Bounds.Top, d.Bounds.Width, d.Bounds.Height)).Where(b => b.Width > 0 && b.Height > 0).ToArray(); if (screens.Length == 0) return;
        var papers = Wallpaper.Read(screens); if (papers == null) { Say("Explorer does not tell the wallpaper"); return; }
        var all = Box.Around(screens); var under = panes.Count > 0 && Native.IsWindow(host) && panes.All(p => Native.IsWindow(p.Handle)) ? host : FindHost();
        if (under == IntPtr.Zero) { Clear(); Say("Explorer's desktop is not there"); return; }
        if (under != host || !panes.Select(p => p.Screen).SequenceEqual(screens))
        {
            var walls = new uint[screens.Length][];
            for (int i = 0; i < walls.Length; i++) { if (Wallpaper.Draw(papers[i], screens[i], all) is not { } w) { Say("no picture yet"); return; } walls[i] = w; }
            Clear(); host = under; for (int i = 0; i < screens.Length; i++) panes.Add(new Pane(host, screens[i], papers[i], walls[i], Lost));
            // Painted while hidden, so that nothing black is ever seen.
            Paint(); foreach (var p in panes) p.Show(host); silent = false; Host.Log($"light on {panes.Count} display(s), {string.Join(", ", papers.Select(p => p.File == null ? "a colour" : p.Fit.ToString()).Distinct())}"); GC.Collect(); Schedule(); return;
        }
        foreach (var p in panes) if (!p.InPlace(host)) p.Show(host);
        bool changed = false;
        for (int i = 0; i < screens.Length; i++) if (panes[i].Paper != papers[i] && Wallpaper.Draw(papers[i], screens[i], all) is { } w) { panes[i].Change(papers[i], w); changed = true; }
        if (changed) { Paint(); GC.Collect(); }
    }
    void Say(string problem) { if (!silent) Host.Log(problem + ", trying again"); silent = true; }
    /// Explorer has gone and took the windows with it.
    void Lost() => own.BeginInvoke(() => { if (wanted == null) return; Clear(); host = IntPtr.Zero; soon.Stop(); soon.Start(); });

    void Schedule()
    {
        bool run = wanted != null && moving && !away && panes.Count > 0; if (run == frame.IsEnabled) return;
        if (run) { covered = false; next = default; frame.Interval = TimeSpan.FromSeconds(1 / Rate); frame.Start(); } else frame.Stop();
    }
    DateTime next;
    /// Leaves move while some of the desktop can be seen. Otherwise this only looks once a second whether it can again.
    void Frame()
    {
        if (DateTime.UtcNow >= next)
        {
            next = DateTime.UtcNow.AddSeconds(0.9); bool was = covered; covered = Covered();
            if (covered != was) frame.Interval = TimeSpan.FromSeconds(covered ? 1 : 1 / Rate);
        }
        if (covered) return; float t = (float)time(); foreach (var p in panes) p.Move(t);
    }
    static bool Covered()
    {
        var windows = new List<Box>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsCloaked(h)) return true;
            // See-through windows cover nothing, and the desktop itself is a window too.
            if (((long)Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE) & (Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT)) != 0 || Native.ClassName(h) is "Progman" or "WorkerW") return true;
            Native.GetWindowRect(h, out var r); if (r.Width > 50 && r.Height > 50) windows.Add(new(r.Left, r.Top, r.Width, r.Height)); return true;
        }, IntPtr.Zero);
        return Display.All().All(d => new Box(d.Work.Left, d.Work.Top, d.Work.Width, d.Work.Height).Covered(windows));
    }

    /// The window to put ours in: behind the icons, in front of Explorer's wallpaper.
    static IntPtr FindHost()
    {
        var progman = Native.FindWindow("Progman", null); if (progman == IntPtr.Zero) return IntPtr.Zero;
        // Not documented, but every live wallpaper uses it: Explorer gives the wallpaper a window of its own, a WorkerW, if it has none yet.
        Native.SendMessageTimeout(progman, 0x052C, 0xD, 1, 0, 1000, out _); Native.SendMessageTimeout(progman, 0x052C, 0, 0, 0, 1000, out _);
        // Windows 11 24H2 and later: the icons and the wallpaper are both in Progman, and there is room between them.
        if (Native.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null) != IntPtr.Zero) return Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero ? progman : IntPtr.Zero;
        // Before that: the WorkerW follows the window with the icons.
        var found = IntPtr.Zero;
        Native.EnumWindows((h, _) => { if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) found = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return found == IntPtr.Zero; }, IntPtr.Zero);
        return found;
    }
}
