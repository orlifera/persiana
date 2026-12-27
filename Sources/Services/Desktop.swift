import AppKit
import Metal
import QuartzCore

/// Draws one Metal fragment shader, on the screen or into a picture.
final class Painter {
    let device: MTLDevice
    /// Seconds of GPU work in the last `picture`.
    private(set) var lastCost = 0.0
    private let queue: MTLCommandQueue, pipeline: MTLRenderPipelineState
    init(source: String) throws {
        guard let d = MTLCreateSystemDefaultDevice(), let q = d.makeCommandQueue() else { throw CocoaError(.featureUnsupported) }
        device = d; queue = q
        // Compiled when the app starts, so building it does not need the separate Metal toolchain.
        let lib = try d.makeLibrary(source: "#include <metal_stdlib>\nusing namespace metal;\nvertex float4 corner(uint i [[vertex_id]]) { return float4(i == 1 ? 3 : -1, i == 2 ? 3 : -1, 0, 1); }\n" + source, options: nil)
        let p = MTLRenderPipelineDescriptor(); p.vertexFunction = lib.makeFunction(name: "corner"); p.fragmentFunction = lib.makeFunction(name: "paint"); p.colorAttachments[0].pixelFormat = .bgra8Unorm
        pipeline = try d.makeRenderPipelineState(descriptor: p)
    }
    private func encode(_ t: MTLTexture, _ u: [Float]) -> MTLCommandBuffer? {
        let r = MTLRenderPassDescriptor(); r.colorAttachments[0].texture = t; r.colorAttachments[0].loadAction = .clear; r.colorAttachments[0].storeAction = .store
        guard let b = queue.makeCommandBuffer(), let e = b.makeRenderCommandEncoder(descriptor: r) else { return nil }
        let all = [Float(t.width), Float(t.height)] + u
        e.setRenderPipelineState(pipeline); e.setFragmentBytes(all, length: all.count * 4, index: 0); e.drawPrimitives(type: .triangle, vertexStart: 0, vertexCount: 3); e.endEncoding(); return b
    }
    func draw(on layer: CAMetalLayer, _ u: [Float]) { autoreleasepool { guard let d = layer.nextDrawable(), let b = encode(d.texture, u) else { return }; b.present(d); b.commit() } }
    func picture(width: Int, height: Int, _ u: [Float]) -> CGImage? {
        let t = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: .bgra8Unorm, width: width, height: height, mipmapped: false); t.usage = [.renderTarget]; t.storageMode = .shared
        guard let x = device.makeTexture(descriptor: t), let b = encode(x, u) else { return nil }
        b.commit(); b.waitUntilCompleted(); lastCost = b.gpuEndTime - b.gpuStartTime
        var raw = [UInt8](repeating: 0, count: width * height * 4); x.getBytes(&raw, bytesPerRow: width * 4, from: MTLRegionMake2D(0, 0, width, height), mipmapLevel: 0)
        guard let p = CGDataProvider(data: Data(raw) as CFData) else { return nil }
        return CGImage(width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: [.byteOrder32Little, CGBitmapInfo(rawValue: CGImageAlphaInfo.premultipliedFirst.rawValue)], provider: p, decode: nil, shouldInterpolate: true, intent: .defaultIntent)
    }
}

/// A layer on every desktop, under the icons. It draws only while someone can see it.
@MainActor final class Desktop {
    private var windows: [NSWindow] = [], timer: Timer?, away = false
    private let painter: Painter, opaque: Bool, raise: Int, values: () -> [Float]
    /// Pictures per second. 0 draws only when `redraw` is called.
    var rate: Double = 0 { didSet { if rate != oldValue { schedule() } } }
    var shown = true { didSet { if shown != oldValue { build() } } }
    private(set) var frames = 0
    /// Pixels per point. Soft pictures need fewer than one, and the work goes down with the square of it.
    private let scale: Double

    /// `raise` lifts the layer over other live wallpapers, still under the icons.
    init(painter: Painter, opaque: Bool, raise: Int, scale: Double = 1, values: @escaping () -> [Float]) {
        self.painter = painter; self.opaque = opaque; self.raise = raise; self.scale = scale; self.values = values
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in MainActor.assumeIsolated { self?.build() } }
        NotificationCenter.default.addObserver(forName: NSWindow.didChangeOcclusionStateNotification, object: nil, queue: .main) { [weak self] _ in MainActor.assumeIsolated { self?.schedule() } }
        let ws = NSWorkspace.shared.notificationCenter, far = DistributedNotificationCenter.default()
        func watch(_ c: NotificationCenter, _ n: Notification.Name, _ gone: Bool) { c.addObserver(forName: n, object: nil, queue: .main) { [weak self] _ in MainActor.assumeIsolated { self?.away = gone; self?.schedule() } } }
        for (n, g) in [(NSWorkspace.screensDidSleepNotification, true), (NSWorkspace.screensDidWakeNotification, false), (NSWorkspace.sessionDidResignActiveNotification, true), (NSWorkspace.sessionDidBecomeActiveNotification, false)] { watch(ws, n, g) }
        for (n, g) in [("com.apple.screenIsLocked", true), ("com.apple.screenIsUnlocked", false)] { watch(far, .init(n), g) }
        build()
    }
    private func build() {
        windows.forEach { $0.orderOut(nil) }; windows = []
        guard shown else { schedule(); return }
        windows = NSScreen.screens.map { s in
            let w = NSWindow(contentRect: s.frame, styleMask: .borderless, backing: .buffered, defer: false)
            w.isReleasedWhenClosed = false; w.level = NSWindow.Level(Int(CGWindowLevelForKey(.desktopWindow)) + raise); w.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle, .fullScreenNone]
            w.ignoresMouseEvents = true; w.hasShadow = false; w.isOpaque = opaque; w.backgroundColor = opaque ? .black : .clear
            let l = CAMetalLayer(), v = NSView(frame: CGRect(origin: .zero, size: s.frame.size))
            l.device = painter.device; l.pixelFormat = .bgra8Unorm; l.isOpaque = opaque; l.framebufferOnly = true; l.colorspace = CGColorSpace(name: CGColorSpace.sRGB); l.drawableSize = CGSize(width: s.frame.width * scale, height: s.frame.height * scale)
            v.layer = l; v.wantsLayer = true; w.contentView = v; w.setFrame(s.frame, display: false); w.orderFront(nil); return w
        }
        redraw(all: true); schedule()
    }
    private func visible(_ w: NSWindow) -> Bool {
        #if DEBUG
        if ProcessInfo.processInfo.environment["ALWAYS_VISIBLE"] != nil { return true } // to measure it behind other windows
        #endif
        return w.occlusionState.contains(.visible)
    }
    func redraw(all: Bool = false) {
        guard !away else { return }; let u = values()
        for w in windows where all || visible(w) { if let l = w.contentView?.layer as? CAMetalLayer { painter.draw(on: l, u); frames += 1 } }
    }
    private func schedule() {
        let run = rate > 0 && !away && windows.contains(where: visible)
        timer?.invalidate(); timer = nil
        guard run else { if !away { redraw() }; return }
        let t = Timer(timeInterval: 1 / rate, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.redraw() } }; RunLoop.main.add(t, forMode: .common); timer = t
    }
}
func savePNG(_ i: CGImage?, _ path: String) { if let i { try? NSBitmapImageRep(cgImage: i).representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path)) } }
