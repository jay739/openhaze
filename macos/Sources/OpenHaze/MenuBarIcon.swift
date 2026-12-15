import AppKit

/// The menu bar icon: two overlapping windows, with a red-orange dot in the
/// top-right corner while OpenHaze needs the user to do something.
enum MenuBarIcon {
    /// Without the dot this is a template image, which the menu bar colours
    /// itself. A template image has no colours of its own, so with the dot the
    /// windows are drawn in the label colour of `appearance` instead. Ask for a
    /// new image when the menu bar's appearance changes.
    static func image(enabled: Bool, needsUser: Bool, appearance: NSAppearance) -> NSImage? {
        let name = enabled ? "rectangle.inset.filled.on.rectangle" : "rectangle.on.rectangle"
        guard let symbol = NSImage(systemSymbolName: name, accessibilityDescription: "OpenHaze") else { return nil }
        guard needsUser else {
            symbol.isTemplate = true
            return symbol
        }

        // Leave room above and to the right, so the dot sits on the corner.
        let margin: CGFloat = 2
        let size = NSSize(width: symbol.size.width + margin, height: symbol.size.height + margin)
        let image = NSImage(size: size, flipped: false) { bounds in
            appearance.performAsCurrentDrawingAppearance {
                let windows = NSRect(origin: .zero, size: symbol.size)
                symbol.draw(in: windows)
                // Off looks dimmer. sourceIn replaces the symbol's own black, where
                // sourceAtop would leave it showing through a see-through colour.
                NSColor.labelColor.withAlphaComponent(enabled ? 1 : 0.45).setFill()
                windows.fill(using: .sourceIn)

                let dot = NSRect(x: bounds.maxX - 7, y: bounds.maxY - 7, width: 7, height: 7)
                let context = NSGraphicsContext.current
                context?.compositingOperation = .clear
                NSBezierPath(ovalIn: dot.insetBy(dx: -1.5, dy: -1.5)).fill()
                context?.compositingOperation = .sourceOver
                NSColor(srgbRed: 1, green: 0.33, blue: 0.21, alpha: 1).setFill()
                NSBezierPath(ovalIn: dot).fill()
            }
            return true
        }
        image.accessibilityDescription = "OpenHaze, needs attention"
        return image
    }
}
