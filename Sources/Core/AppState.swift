import Foundation

enum Pattern: Int, Codable, CaseIterable { case blinds, panes, leaves }
struct Place: Codable, Equatable { var name: String, latitude, longitude: Double }

struct AppState: Codable, Equatable {
    var on = true, pattern = Pattern.blinds, strength = 0.6, moon = true, weather = true
    /// nil uses the city of the time zone.
    var place: Place?
    init() {}
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self), o = AppState()
        on = try c.decodeIfPresent(Bool.self, forKey: .on) ?? o.on; pattern = try c.decodeIfPresent(Pattern.self, forKey: .pattern) ?? o.pattern; strength = try c.decodeIfPresent(Double.self, forKey: .strength) ?? o.strength
        moon = try c.decodeIfPresent(Bool.self, forKey: .moon) ?? o.moon; weather = try c.decodeIfPresent(Bool.self, forKey: .weather) ?? o.weather; place = try c.decodeIfPresent(Place.self, forKey: .place)
    }
}

/// Open-Meteo: free, without an account.
enum Meteo {
    /// "Europe/Rome" gives "Rome".
    static func city(of zone: String) -> String? { let p = zone.split(separator: "/"); return p.count > 1 && p[0] != "Etc" ? p.last!.replacingOccurrences(of: "_", with: " ") : nil }
    static func search(_ city: String) -> URL { url("geocoding-api.open-meteo.com", "/v1/search", ["name": city, "count": "1"]) }
    /// Rounded to about 10 km, which is enough for clouds.
    static func clouds(_ p: Place) -> URL { url("api.open-meteo.com", "/v1/forecast", ["latitude": String(format: "%.1f", p.latitude), "longitude": String(format: "%.1f", p.longitude), "current": "cloud_cover"]) }
    static func place(_ d: Data) throws -> Place? { struct R: Decodable { struct P: Decodable { var name: String, latitude, longitude: Double }; var results: [P]? }; return try JSONDecoder().decode(R.self, from: d).results?.first.map { Place(name: $0.name, latitude: $0.latitude, longitude: $0.longitude) } }
    static func cover(_ d: Data) throws -> Double { struct R: Decodable { struct C: Decodable { var cloud_cover: Double }; var current: C }; return try JSONDecoder().decode(R.self, from: d).current.cloud_cover / 100 }
    private static func url(_ h: String, _ p: String, _ q: [String: String]) -> URL { var c = URLComponents(); c.scheme = "https"; c.host = h; c.path = p; c.queryItems = q.sorted { $0.key < $1.key }.map { URLQueryItem(name: $0.key, value: $0.value) }; return c.url! }
}
