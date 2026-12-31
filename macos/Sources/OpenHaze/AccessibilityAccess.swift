import AppKit
import ApplicationServices

/// Whether OpenHaze may read the focused window of every app, and where people
/// allow that in System Settings.
enum AccessibilityAccess {
    /// From macOS 27.3 people can allow single apps, and `AXIsProcessTrusted()` is
    /// true as soon as one is allowed while every other app still refuses. OpenHaze
    /// follows whichever app is in front, so only access to all apps counts.
    static var isGranted: Bool {
        isGranted(trusted: AXIsProcessTrusted(), trustedForAllApps: trustedForAllApps())
    }

    /// `trustedForAllApps` is nil on versions that can't tell the two apart.
    static func isGranted(trusted: Bool, trustedForAllApps: Bool?) -> Bool {
        trusted && (trustedForAllApps ?? true)
    }

    /// Whether to put the dot on the menu bar icon. From macOS 27.3 the access also
    /// lets an app read all of the user's data, so ask only people who had given it.
    static func needsUser(granted: Bool, wasGranted: Bool, declined: Bool,
                          on version: OperatingSystemVersion) -> Bool {
        guard !granted, !declined else { return false }
        return wasGranted || (version.majorVersion, version.minorVersion) < (27, 3)
    }

    /// The page in System Settings > Privacy & Security where people allow it.
    static var settingsPageName: String {
        settingsPageName(on: ProcessInfo.processInfo.operatingSystemVersion)
    }

    static func settingsPageName(on version: OperatingSystemVersion) -> String {
        switch (version.majorVersion, version.minorVersion) {
        case (27, 0...2): return "Device Control and Data Access"
        case (27..., _): return "System & App Protection Override"
        default: return "Accessibility"
        }
    }

    /// Asks macOS about all apps, without prompting. Nil before macOS 27.3.
    private static func trustedForAllApps() -> Bool? {
        guard let targetOption, let allApplications else { return nil }
        return AXIsProcessTrustedWithOptions([targetOption: allApplications] as CFDictionary)
    }

    // Looked up at run time, so OpenHaze still builds with SDKs older than 27.3.
    private static let targetOption = systemString("kAXTrustedCheckOptionTargetBundleIdentifier")
    private static let allApplications = systemString("kAXTrustedCheckTargetAllApplications")

    private static func systemString(_ symbol: String) -> CFString? {
        let anyLoadedLibrary = UnsafeMutableRawPointer(bitPattern: -2) // RTLD_DEFAULT
        return dlsym(anyLoadedLibrary, symbol)?.load(as: Unmanaged<CFString>?.self)?.takeUnretainedValue()
    }
}
