import AppKit
import Observation

/// Knows where the sun stands and what the clouds do, and draws the light on the desktop.
@MainActor @Observable final class Room {
    static let shared = Room()
    private(set) var place: Place?
    /// 0 to 1, or nil while it is not known.
    private(set) var cloud: Double?
    private(set) var problem: String?
    @ObservationIgnored private(set) var desktop: Desktop?
    @ObservationIgnored private var asked = Date.distantPast
    @ObservationIgnored private var asking = false
    @ObservationIgnored private let began = Date.now

    /// Without a city: noon by the clock is taken as noon by the sun, halfway up the northern hemisphere.
    private var spot: Place { place ?? Place(name: "", latitude: 45, longitude: Double(TimeZone.current.secondsFromGMT() - Int(TimeZone.current.daylightSavingTimeOffset())) / 240) }
    var sun: Sun { Sun(at: clock, latitude: spot.latitude, longitude: spot.longitude) }
    var light: Light { Light(sun: sun, cloud: store.state.weather ? cloud ?? 0 : 0, night: store.state.moon) }
    var summary: String {
        let l = light; if l.strength < 0.02 { return sun.height > -1 ? "Too cloudy for shadows" : "The sun is down" }
        return l.warmth < 0 ? "Moonlight" : l.softness > 0.6 ? "Soft light through clouds" : sun.height < 15 ? "Low, warm sun" : "Clear sunlight"
    }
    func start() throws {
        desktop = Desktop(painter: try Painter(source: shadeShader), opaque: false, raise: 3, scale: 1) { let r = Room.shared; return r.light.values(time: Float(Date.now.timeIntervalSince(r.began)), strength: store.state.strength, pattern: store.state.pattern) }
        store.onChange.append { [weak self] in self?.apply() }
        NotificationCenter.default.addObserver(forName: .NSProcessInfoPowerStateDidChange, object: nil, queue: .main) { _ in MainActor.assumeIsolated { Room.shared.apply() } }
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { _ in MainActor.assumeIsolated { Room.shared.apply() } }
        every(60) { [weak self] in self?.apply() }; apply()
    }
    private func apply() {
        guard let desktop else { return }
        desktop.shown = store.state.on
        // Only leaves move. The rest changes with the sun, once a minute.
        desktop.rate = store.state.on && store.state.pattern == .leaves && light.strength > 0.02 && !ProcessInfo.processInfo.isLowPowerModeEnabled && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion ? 12 : 0
        if store.state.on { if desktop.rate == 0 { desktop.redraw() }; ask() }
    }
    #if DEBUG
    /// The chosen city and these clouds, without asking the network.
    func sample(cloud c: Double) { place = store.state.place; cloud = c }
    #endif
    /// Looks up the city once and the clouds every half hour.
    private func ask() {
        if let p = store.state.place, p != place { place = p; asked = .distantPast }
        guard !asking, store.state.weather, asked.timeIntervalSinceNow < -1800 else { return }; asking = true
        Task {
            defer { asking = false }
            do {
                if place == nil, let c = Meteo.city(of: TimeZone.current.identifier) { place = try Meteo.place(try await Self.get(Meteo.search(c))) }
                if let p = place { cloud = try Meteo.cover(try await Self.get(Meteo.clouds(p))); problem = nil }
                asked = .now
            } catch { asked = Date(timeIntervalSinceNow: -1500); problem = "No weather right now. The light follows the sun only." }
            desktop?.redraw()
        }
    }
    func choose(_ city: String) async {
        let c = city.trimmingCharacters(in: .whitespaces); problem = nil
        if c.isEmpty { place = nil; asked = .distantPast; store.update { $0.place = nil }; ask(); return }
        do { if let p = try Meteo.place(try await Self.get(Meteo.search(c))) { store.update { $0.place = p } } else { problem = "Could not find “\(c)”." } } catch { problem = "Could not look up the city. Are you online?" }
    }
    private static func get(_ u: URL) async throws -> Data {
        var r = URLRequest(url: u, timeoutInterval: 15); r.setValue("Persiana", forHTTPHeaderField: "User-Agent")
        let (d, a) = try await URLSession(configuration: .ephemeral).data(for: r); guard (a as? HTTPURLResponse)?.statusCode == 200 else { throw URLError(.badServerResponse) }; return d
    }
}
