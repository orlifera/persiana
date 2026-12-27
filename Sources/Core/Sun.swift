import Foundation

/// Where the sun is, worked out on this Mac (the usual low-precision formulas, good to a fraction of a degree).
struct Sun: Equatable {
    /// Degrees above the horizon, and degrees clockwise from north.
    var height, azimuth: Double
    init(height: Double, azimuth: Double) { self.height = height; self.azimuth = azimuth }
    init(at date: Date, latitude: Double, longitude: Double) {
        let r = Double.pi / 180, n = date.timeIntervalSince1970 / 86400 + 2440587.5 - 2451545
        let g = (357.529 + 0.98560028 * n) * r, q = 280.459 + 0.98564736 * n, l = (q + 1.915 * sin(g) + 0.020 * sin(2 * g)) * r, e = (23.439 - 0.00000036 * n) * r
        let ra = atan2(cos(e) * sin(l), cos(l)), dec = asin(sin(e) * sin(l))
        let sidereal = (18.697374558 + 24.06570982441908 * n) * 15 + longitude, h = sidereal * r - ra, p = latitude * r
        height = asin(sin(p) * sin(dec) + cos(p) * cos(dec) * cos(h)) / r
        let a = atan2(-sin(h), tan(dec) * cos(p) - sin(p) * cos(h)) / r; azimuth = a < 0 ? a + 360 : a
    }
}

/// How the light falls into the room.
struct Light: Equatable {
    /// 0 to 1: how strong the pattern is, and how soft its edges are.
    var strength, softness: Double
    /// Sideways lean and vertical stretch of the pattern, and where it lies across the screen.
    var lean, stretch, place: Double
    /// 0 is white midday light, 1 is the orange of a low sun, -1 is moonlight.
    var warmth: Double

    init(sun: Sun, cloud: Double, night: Bool) {
        let c = min(1, max(0, cloud)), up = min(1, max(0, (sun.height + 1) / 7)), h = max(2, sun.height)
        // The window faces the sun's side of the day: light comes from the left in the morning and from the right in the evening.
        let side = sin((sun.azimuth - 180) * .pi / 180)
        if sun.height > -1 {
            strength = up * (1 - 0.88 * c * c); softness = 0.15 + 0.75 * c
            lean = side * 0.75; stretch = 0.75 + 0.5 * h / 60; place = -side * 0.28; warmth = max(0, 1 - h / 28)
        } else {
            // Moonlight, always from the same side. It fades in once the sun is well down.
            strength = night ? 0.65 * min(1, (-1 - sun.height) / 7) * (1 - 0.8 * c) : 0; softness = 0.35 + 0.5 * c; lean = -0.4; stretch = 1; place = 0.12; warmth = -1
        }
    }
}
