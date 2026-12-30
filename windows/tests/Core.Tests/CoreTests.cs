using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Persiana.Core;
using Xunit;

public class CoreTests
{
    static DateTimeOffset Time(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);
    static Sun At(string iso, double lat, double lon) => Sun.At(Time(iso), lat, lon);
    static void Near(double expected, double actual, double by) => Assert.InRange(actual, expected - by, expected + by);

    // The same numbers as Tests/CoreTests.swift.
    [Fact] public void WhereTheSunIs()
    {
        // Rome: at solar noon the height is 90 - latitude + declination.
        Near(71.5, At("2026-06-21T11:12:00Z", 41.9, 12.5).Height, 0.3); Near(24.7, At("2026-12-21T11:08:00Z", 41.9, 12.5).Height, 0.3);
        Near(180, At("2026-12-21T11:08:00Z", 41.9, 12.5).Azimuth, 1); Near(90, At("2026-03-20T12:07:00Z", 0, 0).Height, 1);
        Sun rise = At("2026-03-20T05:14:00Z", 41.9, 12.5), set = At("2026-03-20T17:22:00Z", 41.9, 12.5);
        Near(0, rise.Height, 1); Near(90, rise.Azimuth, 2); Near(0, set.Height, 1); Near(270, set.Azimuth, 2);
        var south = At("2026-12-21T02:00:00Z", -33.9, 151.2); Assert.True(south.Height > 75); Assert.True(south.Azimuth is < 20 or > 340);
    }
    [Fact] public void HowTheLightFalls()
    {
        Light am = Light.From(new(12, 105), 0, true), pm = Light.From(new(12, 255), 0, true);
        Assert.True(am.Lean < 0); Assert.True(pm.Lean > 0); Near(am.Lean, -pm.Lean, 1e-9);
        Light grey = Light.From(new(40, 180), 1, true), clear = Light.From(new(40, 180), 0, true);
        Assert.True(grey.Strength < 0.2); Assert.True(grey.Softness > clear.Softness); Assert.Equal(0, clear.Warmth); Assert.True(am.Warmth > 0.4);
        Assert.Equal(0, Light.From(new(-30, 0), 0, false).Strength); Assert.Equal(-1, Light.From(new(-30, 0), 0, true).Warmth);
        // Sunset comes without a jump: the sun has faded out before the moon fades in.
        foreach (var n in new[] { true, false }) { Assert.True(Light.From(new(-0.99, 270), 0, n).Strength < 0.01); Assert.True(Light.From(new(-1.01, 270), 0, n).Strength < 0.01); }
    }
    [Fact] public void WhatThePanelSays()
    {
        static string Say(double height, double cloud, bool moon = true) { var s = new Sun(height, 200); return Light.From(s, cloud, moon).Summary(s); }
        Assert.Equal("Clear sunlight", Say(40, 0)); Assert.Equal("Low, warm sun", Say(10, 0)); Assert.Equal("Soft light through clouds", Say(40, 0.8));
        Assert.Equal("Moonlight", Say(-30, 0)); Assert.Equal("The sun is down", Say(-30, 0, false)); Assert.Equal("Too cloudy for shadows", Say(-0.9, 1));
    }
    [Fact] public void Weather()
    {
        Assert.Equal("Rome", Meteo.City("Europe/Rome")); Assert.Equal("New York", Meteo.City("America/New_York")); Assert.Equal("Buenos Aires", Meteo.City("America/Argentina/Buenos_Aires")); Assert.Null(Meteo.City("GMT")); Assert.Null(Meteo.City("Etc/UTC"));
        Assert.Equal("https://geocoding-api.open-meteo.com/v1/search?count=1&name=S%C3%A3o%20Paulo%20%26%20co", Meteo.Search("São Paulo & co").AbsoluteUri);
        var old = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = new("it-IT"); Assert.EndsWith("?current=cloud_cover&latitude=41.9&longitude=12.5", Meteo.Clouds(new("x", 41.89193, 12.51133)).AbsoluteUri); } finally { CultureInfo.CurrentCulture = old; }
        Assert.Equal(new Place("Rome", 41.9, 12.5), Meteo.Found("""{"results":[{"name":"Rome","latitude":41.9,"longitude":12.5,"id":1}]}""")); Assert.Null(Meteo.Found("""{"generationtime_ms":0.5}""")); Assert.Null(Meteo.Found("""{"results":[]}"""));
        Assert.Equal(0.75, Meteo.Cover("""{"current":{"time":"x","cloud_cover":75}}""")); Assert.ThrowsAny<Exception>(() => Meteo.Cover("{}")); Assert.ThrowsAny<JsonException>(() => Meteo.Found("<html>"));
    }
    [Fact] public void CityOfAWindowsTimeZone()
    {
        Assert.Equal("Rome", Meteo.CityOfWindows("W. Europe Standard Time", "IT")); Assert.Equal("Berlin", Meteo.CityOfWindows("W. Europe Standard Time", null)); Assert.Equal("Berlin", Meteo.CityOfWindows("W. Europe Standard Time", "JP"));
        Assert.Equal("New York", Meteo.CityOfWindows("Eastern Standard Time", "US")); Assert.Null(Meteo.CityOfWindows("UTC", "US")); Assert.Null(Meteo.CityOfWindows("Made-up Time", null));
    }

    /// The Mac app's own reference pictures: the light on a plain wall, drawn by Metal.
    [Theory]
    [InlineData("light-blind", "2026-06-21T09:00:00Z", 0, 0)]
    [InlineData("light-panes-evening", "2026-06-21T17:30:00Z", 0.4, 1)]
    [InlineData("light-leaves", "2026-06-21T09:00:00Z", 0, 2)]
    public void SamePictureAsTheMac(string name, string time, double cloud, int pattern)
    {
        var (w, h, mac) = Png(Path.Combine(Root(), "Tests/Screens", name + ".png")); Assert.Equal((960, 600), (w, h));
        var mine = Draw(w, h, Light.From(At(time, 41.9, 12.5), cloud, true).Values(20, 0.8, pattern)); int worst = 0, off = 0, low = 255, high = 0;
        for (int i = 0; i < mine.Length; i++) for (int s = 0; s < 24; s += 8)
        {
            int a = (int)(mac[i] >> s & 255), d = Math.Abs(a - (int)(mine[i] >> s & 255)); worst = Math.Max(worst, d); if (d > 2) off++; low = Math.Min(low, a); high = Math.Max(high, a);
        }
        Assert.True(high - low > 60, "the reference is empty"); Assert.True(off < 60 && worst < 40, $"{off} values are off, the worst by {worst}");
    }
    static uint[] Wall(int n) { var a = new uint[n]; Array.Fill(a, 0xFFB8A894u); return a; }   // the wall of Snapshot.swift: 0.72, 0.66, 0.58
    static uint[] Draw(int w, int h, Shade.Values v) { var r = new uint[w * h]; new Shade(w, h).Paint(v, Wall(w * h), r); return r; }

    [Fact] public void NoLightLeavesThePictureAlone()
    {
        var random = new Random(1); var wall = new uint[333 * 201]; for (int i = 0; i < wall.Length; i++) wall[i] = 0xFF000000 | (uint)random.Next(1 << 24);
        var r = new uint[wall.Length]; new Shade(333, 201).Paint(Light.From(new(40, 200), 0, true).Values(3, 0, 2), wall, r); Assert.Equal(wall, r);
    }
    [Fact] public void MovingLeavesGiveTheSamePictureAsAWholeNewOne()
    {
        const int w = 1001, h = 603; var v = Light.From(new(40, 150), 0, true).Values(5, 0.8, 2); var wall = Wall(w * h); var r = new uint[w * h]; var s = new Shade(w, h); s.Paint(v, wall, r); var first = r.ToArray();
        long area = 0; foreach (var t in new[] { 5.1f, 5.2f, 9f, 60f }) s.Move(t, wall, r, (x0, y0, x1, y1) => { Assert.True(x0 >= 0 && y0 >= 0 && x1 <= w && y1 <= h && x1 > x0 && y1 > y0); area += (x1 - x0) * (y1 - y0); });
        Assert.Equal(Draw(w, h, v with { Time = 60 }), r); Assert.NotEqual(first, r); Assert.InRange(area, w * h / 10, w * h * 4);
    }
    [Fact] public void SmallChangesAreNotDrawn()
    {
        var v = Light.From(new(40, 150), 0, true).Values(5, 0.8, 0); Assert.True(v.Near(v with { Time = 99, Lean = v.Lean + 1e-5f })); Assert.False(v.Near(v with { Lean = v.Lean + 1e-3f })); Assert.False(v.Near(v with { Pattern = 1 }));
        // A minute of sun can be seen, a second can't.
        Shade.Values Rome(string t) => Light.From(At(t, 41.9, 12.5), 0, true).Values(0, 0.8, 0);
        Assert.False(Rome("2026-06-21T09:00:00Z").Near(Rome("2026-06-21T09:01:00Z"))); Assert.True(Rome("2026-06-21T09:00:00Z").Near(Rome("2026-06-21T09:00:01Z")));
    }

    [Fact] public void HowAPictureFits()
    {
        Box s = new(0, 0, 1000, 500), two = new(1000, 100, 800, 600), all = Box.Around([s, two]); Assert.Equal(new Box(0, 0, 1800, 700), all);
        Assert.Equal(new Box(400, 200, 200, 100), Fitting.Place(Fit.Center, 200, 100, s, all)); Assert.Equal(new Box(-500, -250, 2000, 1000), Fitting.Place(Fit.Center, 2000, 1000, s, all));
        Assert.Equal(new Box(0, 0, 200, 100), Fitting.Place(Fit.Tile, 200, 100, s, all)); Assert.Equal(new Box(0, 0, 1000, 500), Fitting.Place(Fit.Stretch, 200, 300, s, all));
        Assert.Equal(new Box(250, 0, 500, 500), Fitting.Place(Fit.Fit, 200, 200, s, all)); Assert.Equal(new Box(0, -250, 1000, 1000), Fitting.Place(Fit.Fill, 200, 200, s, all));
        // One picture over both displays: 1800 x 1800, of which each shows its own part.
        Assert.Equal(new Box(0, -550, 1800, 1800), Fitting.Place(Fit.Span, 200, 200, s, all)); Assert.Equal(new Box(-1000, -650, 1800, 1800), Fitting.Place(Fit.Span, 200, 200, two, all));
    }
    [Fact] public void WhenWindowsCoverTheDesktop()
    {
        var s = new Box(0, 0, 1920, 1032); Assert.False(s.Covered([])); Assert.True(s.Covered([new(-8, -8, 1936, 1048)]));
        Assert.True(s.Covered([new(0, 0, 960, 1032), new(960, 0, 960, 1032)])); Assert.False(s.Covered([new(0, 0, 960, 1032), new(1100, 0, 820, 1032)])); Assert.False(s.Covered([new(1920, 0, 1920, 1032)]));
    }

    static string Temporary() => Directory.CreateTempSubdirectory().FullName;
    [Fact] public void SettingsAreKept()
    {
        var d = Temporary(); int told = 0; var s = new Store<AppState>(d); s.Changed += () => told++;
        s.Update(x => x with { Pattern = Pattern.Leaves, Place = new("Rome", 41.9, 12.5) }); s.Update(x => x with { Pattern = Pattern.Leaves }); Assert.Equal(1, told);
        Assert.Equal(s.State, new Store<AppState>(d).State); Assert.Equal("Rome", new Store<AppState>(d).State.Place!.Name);
        File.WriteAllText(Path.Combine(d, "state.json"), """{"moon":false}"""); Assert.Equal(new AppState { Moon = false }, new Store<AppState>(d).State);
        File.WriteAllText(Path.Combine(d, "state.json"), "{}"); Assert.Equal(new AppState(), new Store<AppState>(d).State);
    }
    [Fact] public void ADamagedFileIsKept()
    {
        var d = Temporary(); var f = Path.Combine(d, "state.json"); File.WriteAllText(f, "oops"); var s = new Store<AppState>(d); Assert.Equal(new AppState(), s.State);
        s.Update(x => x with { Moon = false }); Assert.Equal("oops", File.ReadAllText(f + ".damaged")); Assert.False(new Store<AppState>(d).State.Moon);
    }

    static string Root() { var d = AppContext.BaseDirectory; while (!Directory.Exists(Path.Combine(d, "Tests", "Screens"))) d = Path.GetDirectoryName(d)!; return d; }
    /// Reads the kind of PNG that the references are: 8 bits, with alpha, not interlaced. Blue comes first in the result.
    static (int, int, uint[]) Png(string file)
    {
        var b = File.ReadAllBytes(file); int w = 0, h = 0; using var packed = new MemoryStream();
        for (int i = 8; i < b.Length;)
        {
            int n = BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(i)); var kind = System.Text.Encoding.ASCII.GetString(b, i + 4, 4); var data = b.AsSpan(i + 8, n);
            if (kind == "IHDR") { w = BinaryPrimitives.ReadInt32BigEndian(data); h = BinaryPrimitives.ReadInt32BigEndian(data[4..]); Assert.Equal(new byte[] { 8, 6, 0, 0, 0 }, data[8..].ToArray()); }
            if (kind == "IDAT") packed.Write(data); i += n + 12;
        }
        packed.Position = 0; using var z = new ZLibStream(packed, CompressionMode.Decompress); var result = new uint[w * h]; byte[] line = new byte[w * 4], above = new byte[w * 4];
        for (int y = 0; y < h; y++)
        {
            int filter = z.ReadByte(); z.ReadExactly(line);
            for (int i = 0; i < line.Length; i++)
            {
                int left = i < 4 ? 0 : line[i - 4], up = above[i], corner = i < 4 ? 0 : above[i - 4], p = left + up - corner, pa = Math.Abs(p - left), pb = Math.Abs(p - up), pc = Math.Abs(p - corner);
                line[i] += (byte)(filter switch { 1 => left, 2 => up, 3 => (left + up) / 2, 4 => pa <= pb && pa <= pc ? left : pb <= pc ? up : corner, _ => 0 });
            }
            for (int x = 0; x < w; x++) result[y * w + x] = 0xFF000000 | (uint)(line[x * 4] << 16 | line[x * 4 + 1] << 8 | line[x * 4 + 2]);
            (line, above) = (above, line);
        }
        return (w, h, result);
    }
}
