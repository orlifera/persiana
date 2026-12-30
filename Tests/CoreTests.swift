import XCTest

final class CoreTests: XCTestCase {
    private func sun(_ iso: String, _ lat: Double, _ lon: Double) -> Sun { Sun(at: ISO8601DateFormatter().date(from: iso)!, latitude: lat, longitude: lon) }
    func testSun() {
        // Rome: at solar noon the height is 90 - latitude + declination.
        XCTAssertEqual(sun("2026-06-21T11:12:00Z", 41.9, 12.5).height, 71.5, accuracy: 0.3); XCTAssertEqual(sun("2026-12-21T11:08:00Z", 41.9, 12.5).height, 24.7, accuracy: 0.3)
        XCTAssertEqual(sun("2026-12-21T11:08:00Z", 41.9, 12.5).azimuth, 180, accuracy: 1)
        XCTAssertEqual(sun("2026-03-20T12:07:00Z", 0, 0).height, 90, accuracy: 1)
        let rise = sun("2026-03-20T05:14:00Z", 41.9, 12.5), set = sun("2026-03-20T17:22:00Z", 41.9, 12.5)
        XCTAssertEqual(rise.height, 0, accuracy: 1); XCTAssertEqual(rise.azimuth, 90, accuracy: 2); XCTAssertEqual(set.height, 0, accuracy: 1); XCTAssertEqual(set.azimuth, 270, accuracy: 2)
        let south = sun("2026-12-21T02:00:00Z", -33.9, 151.2); XCTAssertGreaterThan(south.height, 75); XCTAssertTrue(south.azimuth < 20 || south.azimuth > 340)
    }
    func testLight() {
        let am = Light(sun: Sun(height: 12, azimuth: 105), cloud: 0, night: true), pm = Light(sun: Sun(height: 12, azimuth: 255), cloud: 0, night: true)
        XCTAssertLessThan(am.lean, 0); XCTAssertGreaterThan(pm.lean, 0); XCTAssertEqual(am.lean, -pm.lean, accuracy: 1e-9)
        let grey = Light(sun: Sun(height: 40, azimuth: 180), cloud: 1, night: true), clear = Light(sun: Sun(height: 40, azimuth: 180), cloud: 0, night: true)
        XCTAssertLessThan(grey.strength, 0.2); XCTAssertGreaterThan(grey.softness, clear.softness); XCTAssertEqual(clear.warmth, 0); XCTAssertGreaterThan(am.warmth, 0.4)
        XCTAssertEqual(Light(sun: Sun(height: -30, azimuth: 0), cloud: 0, night: false).strength, 0); XCTAssertEqual(Light(sun: Sun(height: -30, azimuth: 0), cloud: 0, night: true).warmth, -1)
        // Sunset comes without a jump: the sun has faded out before the moon fades in.
        for n in [true, false] { XCTAssertLessThan(Light(sun: Sun(height: -0.99, azimuth: 270), cloud: 0, night: n).strength, 0.01); XCTAssertLessThan(Light(sun: Sun(height: -1.01, azimuth: 270), cloud: 0, night: n).strength, 0.01) }
    }
    func testMeteo() throws {
        XCTAssertEqual(Meteo.city(of: "Europe/Rome"), "Rome"); XCTAssertEqual(Meteo.city(of: "America/New_York"), "New York"); XCTAssertEqual(Meteo.city(of: "America/Argentina/Buenos_Aires"), "Buenos Aires"); XCTAssertNil(Meteo.city(of: "GMT")); XCTAssertNil(Meteo.city(of: "Etc/UTC"))
        XCTAssertEqual(Meteo.search("São Paulo & co").absoluteString, "https://geocoding-api.open-meteo.com/v1/search?count=1&name=S%C3%A3o%20Paulo%20%26%20co")
        XCTAssertTrue(Meteo.clouds(Place(name: "x", latitude: 41.89193, longitude: 12.51133)).absoluteString.contains("latitude=41.9&longitude=12.5"))
        XCTAssertEqual(try Meteo.place(Data(#"{"results":[{"name":"Rome","latitude":41.9,"longitude":12.5,"id":1}]}"#.utf8))?.name, "Rome"); XCTAssertNil(try Meteo.place(Data(#"{"generationtime_ms":0.5}"#.utf8)))
        XCTAssertEqual(try Meteo.cover(Data(#"{"current":{"time":"x","cloud_cover":75}}"#.utf8)), 0.75); XCTAssertThrowsError(try Meteo.cover(Data("{}".utf8)))
    }
    func testStore() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        Store(folder: d).update { $0.pattern = .leaves }; XCTAssertEqual(Store(folder: d).state.pattern, .leaves)
        try Data(#"{"moon":false}"#.utf8).write(to: d.appendingPathComponent("state.json")); XCTAssertFalse(Store(folder: d).state.moon); XCTAssertEqual(Store(folder: d).state.pattern, .blinds)
    }
    func testADamagedFileIsKept() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let file = d.appendingPathComponent("state.json"); try Data("oops".utf8).write(to: file)
        let s = Store(folder: d); XCTAssertEqual(s.state, AppState())
        var told = 0; s.onChange.append { told += 1 }
        s.update { $0.moon = false }; s.update { $0.moon = false }; XCTAssertEqual(told, 1, "the same value again is not a change")
        XCTAssertEqual(try String(contentsOf: file.appendingPathExtension("damaged"), encoding: .utf8), "oops"); XCTAssertFalse(Store(folder: d).state.moon)
        XCTAssertEqual(try FileManager.default.attributesOfItem(atPath: file.path)[.posixPermissions] as? Int, 0o600)
    }
    func testAnEmptySettingsFileKeepsEveryDefault() throws { XCTAssertEqual(try JSONDecoder().decode(AppState.self, from: Data("{}".utf8)), AppState()) }
}
