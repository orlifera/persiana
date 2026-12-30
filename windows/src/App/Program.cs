using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kit;
using Persiana.Core;

namespace Persiana;

static class Program
{
    static Store<AppState> store = null!;
    static Room room = null!;
    static Flyout panel = null!;

    [STAThread]
    static int Main() => Host.Run("Persiana", Start, () => panel.Show());

    static void Start()
    {
        store = new(Host.DataFolder) { Problem = m => Host.Log("could not save: " + m) }; room = new(store);
        if (Host.Env("SNAPSHOT") is { } path) { Shot.Save(Content(), 340, path); return; }
        room.Start(); panel = new Flyout(340, Content);
        var tray = new Tray(Icon, Tip, panel.Toggle, faint: !store.State.On); store.Changed += () => tray.Set(Icon, Tip, !store.State.On);
        if (Host.Env("PANEL") != null) panel.Show();
    }
    const string Icon = "\uE706"; // a sun: the symbols of Windows have no blind
    static string Tip => store.State.On ? "Persiana, on" : "Persiana, off";

    /// The panel has grown or shrunk while open: its foot stays above the taskbar.
    static void Stand(DependencyObject inside)
    {
        if (Window.GetWindow(inside) is not { IsVisible: true } w || new System.Windows.Interop.WindowInteropHelper(w).Handle is var h && h == IntPtr.Zero) return;
        var d = Display.Of(h); Native.GetWindowRect(h, out var r); if (r.Left < d.Bounds.Left || d.Work.Top > d.Bounds.Top) return; // a taskbar at the top: it grows down
        Native.SetWindowPos(h, IntPtr.Zero, r.Left, d.Work.Bottom - r.Height - (int)(12 * d.Scale), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }
    static Action? stop; // the panel is built again each time it opens
    static UIElement Content()
    {
        var s = store.State; stop?.Invoke();
        TextBlock says = Ui.Text(""), problem = Ui.Text("", 13);
        problem.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        void Words() { says.Text = room.Summary; problem.Text = room.Problem ?? ""; problem.Visibility = room.Problem == null ? Visibility.Collapsed : Visibility.Visible; }
        says.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush"); Words(); problem.IsVisibleChanged += (_, _) => problem.Dispatcher.BeginInvoke(() => Stand(problem), System.Windows.Threading.DispatcherPriority.ContextIdle); room.Changed += Words; stop = () => room.Changed -= Words;

        var kinds = new UniformGrid { Rows = 1 };
        foreach (var (p, name) in new[] { (Pattern.Blinds, "Blind"), (Pattern.Panes, "Panes"), (Pattern.Leaves, "Leaves") })
        {
            var b = new ToggleButton { Content = name, IsChecked = s.Pattern == p, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 6, 0, 7), Margin = new Thickness(kinds.Children.Count == 0 ? 0 : 3, 0, kinds.Children.Count == 2 ? 0 : 3, 0) };
            b.Click += (_, _) => { foreach (ToggleButton o in kinds.Children) o.IsChecked = o == b; store.Update(x => x with { Pattern = p }); }; kinds.Children.Add(b);
        }
        var strength = Ui.Slider("Strength", s.Strength, 0.2, 1, Ui.Percent, v => store.Update(x => x with { Strength = v }));

        var city = new TextBox { Text = s.Place?.Name ?? "", MaxLength = 80, VerticalContentAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(city, "City");
        var hint = Ui.Text("City (from your time zone)", faint: true); hint.IsHitTestVisible = false; hint.Margin = new Thickness(12, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; 
        var set = Ui.Button("Set", () => { }); set.Margin = new Thickness(8, 0, 0, 0);
        void Typed() { hint.Visibility = city.Text == "" ? Visibility.Visible : Visibility.Collapsed; set.Visibility = city.Text.Trim() == (store.State.Place?.Name ?? "") ? Visibility.Collapsed : Visibility.Visible; }
        async void Choose() { set.IsEnabled = false; await room.Choose(city.Text); set.IsEnabled = true; if (store.State.Place is { } p && room.Problem == null) city.Text = p.Name; Typed(); }
        city.TextChanged += (_, _) => Typed(); city.KeyDown += (_, e) => { if (e.Key == Key.Enter) Choose(); }; set.Click += (_, _) => Choose(); Typed();
        var field = new Grid(); field.Children.Add(city); field.Children.Add(hint); var line = new DockPanel(); DockPanel.SetDock(set, Dock.Right); line.Children.Add(set); line.Children.Add(field);

        var on = Ui.Check("On", s.On, v => store.Update(x => x with { On = v })); on.MinWidth = 0;
        return Ui.Column(14,
            Ui.Between(Ui.Text("Persiana", 20, bold: true), on), says,
            kinds, strength, Ui.Divider(),
            Ui.Column(8, Ui.Check("Moonlight at night", s.Moon, v => store.Update(x => x with { Moon = v })), Ui.Check("Follow the clouds", s.Weather, v => store.Update(x => x with { Weather = v }))),
            line, problem, Ui.Divider(),
            Ui.Between(Ui.Check("Open when I sign in", Startup.On, v => Startup.On = v), Ui.Button("Quit", Host.Quit)));
    }
}
