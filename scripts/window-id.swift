// Prints the id of the largest window of a process, for screencapture -l. Usage: window-id <pid>
import CoreGraphics
let pid = Int(CommandLine.arguments[1])!
let list = CGWindowListCopyWindowInfo([.optionAll], kCGNullWindowID) as! [[String: Any]]
func area(_ w: [String: Any]) -> Double {
    let b = w[kCGWindowBounds as String] as! [String: Double]
    return b["Width"]! * b["Height"]!
}
let own = list.filter { ($0[kCGWindowOwnerPID as String] as! Int) == pid }
if let window = own.max(by: { area($0) < area($1) }) { print(window[kCGWindowNumber as String]!) }
