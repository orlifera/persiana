using System.Globalization;
using System.Text.Json;

namespace Persiana.Core;

public enum Pattern { Blinds, Panes, Leaves }
public sealed record Place(string Name, double Latitude, double Longitude);

public sealed record AppState
{
    public bool On { get; init; } = true;
    public Pattern Pattern { get; init; } = Pattern.Blinds;
    public double Strength { get; init; } = 0.6;
    public bool Moon { get; init; } = true;
    public bool Weather { get; init; } = true;
    /// Null uses the city of the time zone.
    public Place? Place { get; init; }
}

/// Open-Meteo: free, without an account.
public static class Meteo
{
    /// "Europe/Rome" gives "Rome".
    public static string? City(string zone) { var p = zone.Split('/', StringSplitOptions.RemoveEmptyEntries); return p.Length > 1 && p[0] != "Etc" ? p[^1].Replace('_', ' ') : null; }
    /// Windows has names of its own for time zones. With the country, "W. Europe Standard Time" is Rome and not Berlin.
    public static string? CityOfWindows(string zone, string? country) =>
        TimeZoneInfo.TryConvertWindowsIdToIanaId(zone, country, out var iana) || TimeZoneInfo.TryConvertWindowsIdToIanaId(zone, out iana) ? City(iana) : City(zone);
    public static Uri Search(string city) => new($"https://geocoding-api.open-meteo.com/v1/search?count=1&name={Uri.EscapeDataString(city)}");
    /// Rounded to about 10 km, which is enough for clouds.
    public static Uri Clouds(Place p) => new(string.Create(CultureInfo.InvariantCulture, $"https://api.open-meteo.com/v1/forecast?current=cloud_cover&latitude={p.Latitude:F1}&longitude={p.Longitude:F1}"));
    public static Place? Found(string json)
    {
        using var d = JsonDocument.Parse(json);
        if (!d.RootElement.TryGetProperty("results", out var r) || r.ValueKind != JsonValueKind.Array || r.GetArrayLength() == 0) return null;
        return new(r[0].GetProperty("name").GetString() ?? "", r[0].GetProperty("latitude").GetDouble(), r[0].GetProperty("longitude").GetDouble());
    }
    /// From 0 to 1.
    public static double Cover(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.GetProperty("current").GetProperty("cloud_cover").GetDouble() / 100; }
}
