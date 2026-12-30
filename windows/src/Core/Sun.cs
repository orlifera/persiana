using System;

namespace Persiana.Core;

/// Where the sun is, worked out on this PC (the usual low-precision formulas, good to a fraction of a degree).
/// Height is in degrees above the horizon, azimuth in degrees clockwise from north.
public readonly record struct Sun(double Height, double Azimuth)
{
    public static Sun At(DateTimeOffset date, double latitude, double longitude)
    {
        double r = Math.PI / 180, n = date.ToUnixTimeMilliseconds() / 86400e3 + 2440587.5 - 2451545;
        double g = (357.529 + 0.98560028 * n) * r, q = 280.459 + 0.98564736 * n, l = (q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * r, e = (23.439 - 0.00000036 * n) * r;
        double ra = Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)), dec = Math.Asin(Math.Sin(e) * Math.Sin(l));
        double sidereal = (18.697374558 + 24.06570982441908 * n) * 15 + longitude, h = sidereal * r - ra, p = latitude * r;
        double a = Math.Atan2(-Math.Sin(h), Math.Tan(dec) * Math.Cos(p) - Math.Sin(p) * Math.Cos(h)) / r;
        return new(Math.Asin(Math.Sin(p) * Math.Sin(dec) + Math.Cos(p) * Math.Cos(dec) * Math.Cos(h)) / r, a < 0 ? a + 360 : a);
    }
}

/// How the light falls into the room. Strength and Softness go from 0 to 1. Lean, Stretch and Shift say where the pattern
/// lies. Warmth is 0 for white midday light, 1 for the orange of a low sun, -1 for moonlight.
public readonly record struct Light(double Strength, double Softness, double Lean, double Stretch, double Shift, double Warmth)
{
    public static Light From(Sun sun, double cloud, bool night)
    {
        double c = Math.Clamp(cloud, 0, 1), up = Math.Clamp((sun.Height + 1) / 7, 0, 1), h = Math.Max(2, sun.Height);
        // The window faces the sun's side of the day: light comes from the left in the morning and from the right in the evening.
        double side = Math.Sin((sun.Azimuth - 180) * Math.PI / 180);
        if (sun.Height > -1) return new(up * (1 - 0.88 * c * c), 0.15 + 0.75 * c, side * 0.75, 0.75 + 0.5 * h / 60, -side * 0.28, Math.Max(0, 1 - h / 28));
        // Moonlight, always from the same side. It fades in once the sun is well down.
        return new(night ? 0.65 * Math.Min(1, (-1 - sun.Height) / 7) * (1 - 0.8 * c) : 0, 0.35 + 0.5 * c, -0.4, 1, 0.12, -1);
    }
    public string Summary(Sun sun) =>
        Strength < 0.02 ? sun.Height > -1 ? "Too cloudy for shadows" : "The sun is down"
        : Warmth < 0 ? "Moonlight" : Softness > 0.6 ? "Soft light through clouds" : sun.Height < 15 ? "Low, warm sun" : "Clear sunlight";

    /// What the shader needs. `strength` is the setting, `pattern` 0 for a blind, 1 for panes and 2 for leaves.
    public Shade.Values Values(double time, double strength, int pattern) =>
        new((float)time, (float)(Strength * strength * 1.3), (float)Softness, (float)Lean, (float)Stretch, (float)Shift, (float)Warmth, pattern);
}
