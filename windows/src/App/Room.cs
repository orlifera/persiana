using System;
using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Kit;
using Microsoft.Win32;
using Persiana.Core;
using Windows.System.Power;

namespace Persiana;

/// Knows where the sun stands and what the clouds do, and draws the light on the desktop.
sealed class Room
{
    readonly Store<AppState> store; readonly DateTime began = DateTime.UtcNow; readonly DateTimeOffset? fake; readonly double speed = 1; readonly double? sky, still;
    Desktop? desktop; DateTime asked = DateTime.MinValue; bool asking; int failed;
    public Place? Place { get; private set; }
    /// 0 to 1, or null while it is not known.
    public double? Cloud { get; private set; }
    public string? Problem { get; private set; }
    /// The words of the panel may have changed.
    public event Action? Changed;

    /// For tests: PERSIANA_TIME=2026-06-21T10:00:00Z starts the clock there, PERSIANA_SPEED=60 makes it run faster,
    /// PERSIANA_CLOUD=0.4 is the sky without asking the network, and PERSIANA_LEAVES=20 stops the leaves at that second.
    public Room(Store<AppState> store)
    {
        this.store = store; static double? Number(string key) => double.TryParse(Host.Env(key), CultureInfo.InvariantCulture, out var v) ? v : null;
        if (DateTimeOffset.TryParse(Host.Env("TIME"), CultureInfo.InvariantCulture, out var t)) fake = t;
        speed = Number("SPEED") ?? 1; sky = Number("CLOUD"); still = Number("LEAVES"); if (sky != null) { Cloud = sky; Place = store.State.Place; }
    }
    DateTimeOffset Clock => fake is { } f ? f + (DateTime.UtcNow - began) * speed : DateTimeOffset.UtcNow;
    /// Without a city: noon by the clock is taken as noon by the sun, halfway up the northern hemisphere.
    Place Spot => Place ?? new("", 45, TimeZoneInfo.Local.BaseUtcOffset.TotalSeconds / 240);
    Sun Sun => Sun.At(Clock, Spot.Latitude, Spot.Longitude);
    Light Light => Light.From(Sun, store.State.Weather ? Cloud ?? 0 : 0, store.State.Moon);
    public string Summary => Light.Summary(Sun) + (Place != null ? " in " + Place.Name : "");
    Shade.Values Values => Light.Values(Seconds, store.State.Strength, (int)store.State.Pattern);
    double Seconds => still ?? (DateTime.UtcNow - began).TotalSeconds;

    public void Start()
    {
        desktop = new Desktop(() => Seconds); store.Changed += Apply; Host.Every(60, Apply); Watch(); Apply();
        System.Windows.Application.Current.Exit += (_, _) => desktop.Close();
    }
    void Watch()
    {
        var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; bool locked = false, dark = false;
        void Away() => desktop!.Away(locked || dark);
        SystemEvents.SessionSwitch += (_, e) => ui.BeginInvoke(() =>
        {
            if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) locked = true;
            else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect) locked = false; else return;
            Apply(); Away();
        });
        SystemEvents.PowerModeChanged += (_, e) => { if (e.Mode == PowerModes.Resume) ui.BeginInvoke(Apply); };
        SystemEvents.DisplaySettingsChanged += (_, _) => desktop!.Look();
        try { PowerManager.EnergySaverStatusChanged += (_, _) => ui.BeginInvoke(Apply); } catch (COMException e) { Host.Log("no word about energy saver: " + e.Message); }
        Messages.On("TaskbarCreated", desktop!.Look); // Explorer has started again
        Messages.Watch((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (message is Native.WM_SETTINGCHANGE or Native.WM_SYSCOLORCHANGE) desktop.Look();
            else if (message == Native.WM_POWERBROADCAST && w == Native.PBT_POWERSETTINGCHANGE && l != IntPtr.Zero && Marshal.PtrToStructure<Native.POWERBROADCAST_SETTING>(l) is var s && s.PowerSetting == Native.GUID_CONSOLE_DISPLAY_STATE)
            {
                bool off = s.Data == 0; if (off != dark) { dark = off; Apply(); Away(); }
            }
            return IntPtr.Zero;
        });
        Native.RegisterPowerSettingNotification(Messages.Handle, ref Native.GUID_CONSOLE_DISPLAY_STATE, 0);
    }
    static bool Saving { get { try { return PowerManager.EnergySaverStatus == EnergySaverStatus.On; } catch (COMException) { return false; } } }

    void Apply()
    {
        var s = store.State; var light = Light;
        // Only leaves move. The rest changes with the sun, once a minute. Without any light there is nothing to draw at all.
        desktop?.Show(s.On && light.Strength > 0 ? Values : null, s.Pattern == Pattern.Leaves && light.Strength > 0.02 && still == null && !Theme.Still && !Saving);
        if (s.On) _ = Ask(); Changed?.Invoke();
    }

    /// Looks up the city once and the clouds every half hour.
    async Task Ask()
    {
        if (store.State.Place is { } p && p != Place) { Place = p; asked = DateTime.MinValue; }
        if (sky != null || asking || !store.State.Weather || DateTime.UtcNow - asked < TimeSpan.FromMinutes(30)) return;
        asking = true;
        try
        {
            if (Place == null && Meteo.CityOfWindows(TimeZoneInfo.Local.Id, Country) is { } city) Place = Meteo.Found(await Get(Meteo.Search(city)));
            if (Place is { } here) { Cloud = Meteo.Cover(await Get(Meteo.Clouds(here))); Problem = null; Host.Log(FormattableString.Invariant($"clouds {Cloud * 100:F0}%")); if (here != Place) { asking = false; await Ask(); return; } }
            asked = DateTime.UtcNow; failed = 0;
        }
        catch (Exception e) when (Offline(e)) { // Right after signing in the network is often not there yet: the first tries follow soon.
            asked = DateTime.UtcNow.AddMinutes(failed++ < 3 ? -29.5 : -25); Host.Log($"no weather: {e.GetBaseException().Message}"); Problem = "No weather right now. The light follows the sun only."; }
        finally { asking = false; }
        Apply();
    }
    /// The country in Settings, such as IT.
    static string? Country { get { using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\International\Geo"); return k?.GetValue("Name") as string is { Length: 2 } c ? c : null; } }

    public async Task Choose(string text)
    {
        var city = text.Trim(); Problem = null;
        if (city == "") { Place = null; asked = DateTime.MinValue; store.Update(s => s with { Place = null }); Apply(); return; }
        try { if (Meteo.Found(await Get(Meteo.Search(city))) is { } p) store.Update(s => s with { Place = p }); else Problem = $"Could not find “{city}”."; }
        catch (Exception e) when (Offline(e)) { Host.Log($"no city: {e.GetBaseException().Message}"); Problem = "Could not look up the city. Are you online?"; }
        Changed?.Invoke();
    }
    static bool Offline(Exception e) => e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or System.Collections.Generic.KeyNotFoundException or InvalidOperationException;
    static async Task<string> Get(Uri u)
    {
        using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Persiana"); return await c.GetStringAsync(u);
    }
}
