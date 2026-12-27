#if DEBUG
import AppKit
import SwiftUI

/// Draws the panel into a file without showing it, for the pictures in the README. Not part of release builds.
@MainActor enum Snapshot {
    static func take(to path: String) {
        let v = NSHostingView(rootView: PanelView().background(Color(nsColor: .windowBackgroundColor))), w = NSWindow(contentRect: CGRect(origin: .zero, size: v.fittingSize), styleMask: .borderless, backing: .buffered, defer: false)
        w.contentView = v
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            let v = w.contentView!; v.layoutSubtreeIfNeeded()
            let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(v.bounds.width * 2), pixelsHigh: Int(v.bounds.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
            r.size = v.bounds.size; v.cacheDisplay(in: v.bounds, to: r)
            try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path)); exit(0)
        }
    }
}
#endif
