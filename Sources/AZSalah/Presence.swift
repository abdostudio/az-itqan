import AppKit

/// Whether the person is in front of the Mac, and whether a screen is filled by a full-screen app.
enum Presence {
    /// Display asleep or screen locked: whoever is praying can't have seen the adhan here.
    static var away: Bool {
        if CGDisplayIsAsleep(CGMainDisplayID()) != 0 { return true }
        let session = CGSessionCopyCurrentDictionary() as? [String: Any]
        return session?["CGSSessionScreenIsLocked"] as? Bool == true
    }

    /// A normal window covers this screen (everything below the camera): the menu bar is gone,
    /// so anything drawn under the notch would sit on top of the person's work.
    static func isFullScreen(_ screen: NSScreen) -> Bool {
        guard let primary = NSScreen.screens.first else { return false }
        let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
        let safeTop = max(screen.safeAreaInsets.top, 0)
        let top = primary.frame.maxY - screen.frame.maxY // window bounds are measured from the top
        return list.contains { w in
            guard w[kCGWindowLayer as String] as? Int == 0,
                  let d = w[kCGWindowBounds as String] as? [String: CGFloat],
                  let x = d["X"], let y = d["Y"], let width = d["Width"], let height = d["Height"] else { return false }
            // Starts at the very top (or right under the camera) and reaches the bottom. A merely
            // maximised window starts lower, under the menu bar.
            return abs(x - screen.frame.minX) < 2 && width >= screen.frame.width - 2
                && y >= top - 1 && y - top <= safeTop + 0.5 && y + height >= top + screen.frame.height - 1
        }
    }
}
