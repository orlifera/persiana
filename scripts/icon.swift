// Draws the app icon: swift scripts/icon.swift   (writes Resources/icon.icns and site/icon.png)
import AppKit

func draw(_ px: Int) -> Data {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let t = NSAffineTransform(); t.scale(by: CGFloat(px) / 1024); t.concat()
    func c(_ v: Int, _ a: CGFloat = 1) -> NSColor { NSColor(srgbRed: CGFloat(v >> 16) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: a) }
    let tile = NSRect(x: 100, y: 100, width: 824, height: 824)
    NSBezierPath(roundedRect: tile, xRadius: 186, yRadius: 186).addClip()
    NSGradient(colors: [c(0xb4583a), c(0x7d3426)])!.draw(in: tile, angle: -90)
    // Light through a blind, leaning as it does late in the day, cut by the frame of the window.
    let glow = NSShadow(); glow.shadowColor = c(0xffc987, 0.7); glow.shadowBlurRadius = 22 * CGFloat(px) / 1024; glow.set()
    for i in 0..<6 {
        for (x, w) in [(178.0, 236.0), (440.0, 236.0)] {
            let y = 196 + CGFloat(i) * 108, k = 0.30, p = NSBezierPath(), x0 = x + (y - 196) * k, x1 = x + (y + 78 - 196) * k
            p.move(to: NSPoint(x: x0, y: y)); p.line(to: NSPoint(x: x0 + w, y: y)); p.line(to: NSPoint(x: x1 + w, y: y + 78)); p.line(to: NSPoint(x: x1, y: y + 78)); p.close()
            c(0xffe2b0, 0.72 + 0.056 * CGFloat(i)).setFill(); p.fill()
        }
    }
    NSGraphicsContext.restoreGraphicsState(); return r.representation(using: .png, properties: [:])!
}
let set = FileManager.default.temporaryDirectory.appendingPathComponent("persiana.iconset"); try? FileManager.default.removeItem(at: set); try! FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
for s in [16, 32, 128, 256, 512] { try! draw(s).write(to: set.appendingPathComponent("icon_\(s)x\(s).png")); try! draw(s * 2).write(to: set.appendingPathComponent("icon_\(s)x\(s)@2x.png")) }
let p = Process(); p.executableURL = URL(fileURLWithPath: "/usr/bin/iconutil"); p.arguments = ["-c", "icns", set.path, "-o", "Resources/icon.icns"]; try! p.run(); p.waitUntilExit()
try! draw(256).write(to: URL(fileURLWithPath: "site/icon.png"))
