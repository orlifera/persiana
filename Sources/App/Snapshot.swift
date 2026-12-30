#if DEBUG
import AppKit
import SwiftUI

/// Draws the panel into a file without showing it, for the pictures in the README. Not part of release builds.
@MainActor enum Snapshot {
    /// The light on a plain wall, always at the same moment.
    private static func light(to path: String) -> Never {
        let c = CGContext(data: nil, width: 960, height: 600, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!, r = CGRect(x: 0, y: 0, width: 960, height: 600)
        c.setFillColor(CGColor(srgbRed: 0.72, green: 0.66, blue: 0.58, alpha: 1)); c.fill(r)
        guard let i = try? Painter(source: shadeShader).picture(width: 960, height: 600, Room.shared.light.values(time: 20, strength: store.state.strength, pattern: store.state.pattern)) else { Shot.finish(nil, path) }
        c.draw(i, in: r); Shot.finish(NSBitmapImageRep(cgImage: c.makeImage()!).representation(using: .png, properties: [:]), path)
    }
    static func take(to path: String) {
        let env = ProcessInfo.processInfo.environment; Room.shared.sample(cloud: env["PERSIANA_CLOUD"].flatMap(Double.init) ?? 0)
        if env["PERSIANA_LIGHT"] != nil { light(to: path) }
        let v = NSHostingView(rootView: PanelView().background(Color(nsColor: .windowBackgroundColor))), w = NSWindow(contentRect: CGRect(origin: .zero, size: v.fittingSize), styleMask: .borderless, backing: .buffered, defer: false)
        w.contentView = v; Shot.save(w, to: path, fit: true)
    }
}
#endif
