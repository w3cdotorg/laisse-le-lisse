// Lists, reads and sets the main display's mode (plan 7, native full-screen investigation).
// Usage: display-mode list | display-mode current | display-mode set <pointsW>x<pointsH>
// "set" picks the HiDPI mode of that point size (pixels = 2x points) at the current refresh rate.
// Build: swiftc -O tools/display-mode.swift -o tools/display-mode (the binary is not committed).
import CoreGraphics
import Foundation

// The built-in panel, not the main display: with the external monitor as main, the main one has no HiDPI 1280x832.
var ids = [CGDirectDisplayID](repeating: 0, count: 8)
var count: UInt32 = 0
CGGetOnlineDisplayList(8, &ids, &count)
let display = ids.prefix(Int(count)).first(where: { CGDisplayIsBuiltin($0) != 0 }) ?? CGMainDisplayID()
let options = [kCGDisplayShowDuplicateLowResolutionModes: kCFBooleanTrue] as CFDictionary
let modes = (CGDisplayCopyAllDisplayModes(display, options) as? [CGDisplayMode] ?? []).filter { $0.isUsableForDesktopGUI() }

func describe(_ m: CGDisplayMode) -> String {
    "\(m.width)x\(m.height) points, \(m.pixelWidth)x\(m.pixelHeight) pixels, \(Int(m.refreshRate.rounded())) Hz"
}

let args = CommandLine.arguments
guard args.count >= 2 else { print("usage: display-mode list|current|set WxH"); exit(2) }
switch args[1] {
case "list":
    for m in modes { print(describe(m)) }
case "current":
    if let m = CGDisplayCopyDisplayMode(display) { print("\(m.width)x\(m.height) \(m.pixelWidth)x\(m.pixelHeight)") }
case "set":
    guard args.count == 3 else { print("usage: display-mode set WxH"); exit(2) }
    let parts = args[2].split(separator: "x").compactMap { Int($0) }
    guard parts.count == 2 else { print("bad size \(args[2])"); exit(2) }
    let rate = CGDisplayCopyDisplayMode(display)?.refreshRate ?? 0
    let candidates = modes.filter { $0.width == parts[0] && $0.height == parts[1] && $0.pixelWidth == 2 * parts[0] }
    guard let mode = candidates.first(where: { abs($0.refreshRate - rate) < 1 }) ?? candidates.first else {
        print("no HiDPI mode \(args[2])"); exit(1)
    }
    var config: CGDisplayConfigRef?
    guard CGBeginDisplayConfiguration(&config) == .success else { print("begin failed"); exit(1) }
    guard CGConfigureDisplayWithDisplayMode(config, display, mode, nil) == .success else { CGCancelDisplayConfiguration(config); print("configure failed"); exit(1) }
    let err = CGCompleteDisplayConfiguration(config, .forSession)
    guard err == .success else { print("set failed: \(err.rawValue)"); exit(1) }
    print("set " + describe(mode))
default:
    print("usage: display-mode list|current|set WxH"); exit(2)
}
