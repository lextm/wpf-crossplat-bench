// Prints the GPU and the screens as Metal and AppKit see them. A virtual machine's GPU is not in system_profiler.
import AppKit
import Metal

if let device = MTLCreateSystemDefaultDevice() {
    let families: [(String, MTLGPUFamily)] = [("apple5", .apple5), ("apple7", .apple7), ("apple8", .apple8), ("mac2", .mac2), ("metal3", .metal3)]
    print("GPU: \(device.name), families: \(families.filter { device.supportsFamily($0.1) }.map { $0.0 }), "
        + "unified memory: \(device.hasUnifiedMemory), 4 samples: \(device.supportsTextureSampleCount(4))")
} else {
    print("GPU: Metal has no device")
}
for screen in NSScreen.screens {
    print("Screen: \(screen.frame.size) points, scale \(screen.backingScaleFactor), up to \(screen.maximumFramesPerSecond) frames per second")
}
