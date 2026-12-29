import AppKit
let k = URL(fileURLWithPath: CommandLine.arguments[1])
for (n, s) in [("16x16", 16), ("16x16@2x", 32), ("32x32", 32), ("32x32@2x", 64), ("128x128", 128), ("128x128@2x", 256), ("256x256", 256), ("256x256@2x", 512), ("512x512", 512), ("512x512@2x", 1024)] {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: s, pixelsHigh: s, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let S = CGFloat(s), q = NSRect(x: S * 0.1, y: S * 0.1, width: S * 0.8, height: S * 0.8), p = NSBezierPath(roundedRect: q, xRadius: S * 0.18, yRadius: S * 0.18)
    NSGradient(starting: NSColor(red: 0.16, green: 0.17, blue: 0.20, alpha: 1), ending: NSColor(red: 0.05, green: 0.05, blue: 0.07, alpha: 1))!.draw(in: p, angle: -90)
    NSColor(red: 1.0, green: 0.84, blue: 0.16, alpha: 1).setFill()
    for (i, h) in [0.16, 0.34, 0.5, 0.28, 0.42, 0.2].enumerated() { let w = S * 0.055, x = S * 0.5 + (CGFloat(i) - 2.5) * S * 0.095 - w / 2, H = S * CGFloat(h); NSBezierPath(roundedRect: NSRect(x: x, y: S * 0.5 - H / 2, width: w, height: H), xRadius: w / 2, yRadius: w / 2).fill() }
    NSGraphicsContext.restoreGraphicsState()
    try! r.representation(using: .png, properties: [:])!.write(to: k.appendingPathComponent("icon_\(n).png"))
}
