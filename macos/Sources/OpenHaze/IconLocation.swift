import AppKit

/// Works out where the menu bar icon is on each display. `NSStatusItem` gives its
/// real position only on the display with the active window.
enum IconLocation {
    /// The icon keeps its distance from the right edge of the display. `icon` is its
    /// position on `home`; the result is its position on `screen`.
    static func frame(of icon: NSRect, from home: NSRect, to screen: NSRect,
                      menuBarHeight: CGFloat) -> NSRect {
        let height = max(icon.height, menuBarHeight)
        return NSRect(x: screen.maxX - (home.maxX - icon.minX), y: screen.maxY - height,
                      width: icon.width, height: height)
    }

    /// Whether `pointer` is over the icon on any display that shows its menu bar.
    static func contains(_ pointer: NSPoint, iconWindow: NSWindow) -> Bool {
        let icon = iconWindow.frame
        let screens = NSScreen.screens
        let center = NSPoint(x: icon.midX, y: icon.midY)
        guard let home = screens.first(where: { NSMouseInRect(center, $0.frame, false) }),
              let screen = screens.first(where: { NSMouseInRect(pointer, $0.frame, false) })
        else { return false }
        let target = frame(of: icon, from: home.frame, to: screen.frame,
                           menuBarHeight: screen.frame.maxY - screen.visibleFrame.maxY)
        // Listing the windows is the slow part, so only do it for a likely hit.
        guard NSMouseInRect(pointer, target, false), isMenuBarVisible(on: screen) else { return false }
        // An icon that doesn't fit in a crowded menu bar still has a position, but
        // isn't visible. A full-screen app on `home` hides the icon only there.
        return iconWindow.occlusionState.contains(.visible) || !isMenuBarVisible(on: home)
    }

    /// A display with a full-screen app has no menu bar in the window list.
    private static func isMenuBarVisible(on screen: NSScreen) -> Bool {
        let top = CGPoint(x: screen.cgFrame.midX, y: screen.cgFrame.minY + 1)
        let menuBarLayer = Int(CGWindowLevelForKey(.mainMenuWindow))
        return WindowSnapshot().windows.contains {
            $0.layer == menuBarLayer && $0.bounds.contains(top)
        }
    }
}
