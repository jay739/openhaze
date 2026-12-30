import AppKit

var failures = 0
func check(_ name: String, _ actual: Set<CGDirectDisplayID>, _ expected: Set<CGDirectDisplayID>) {
    if actual == expected { print("PASS: \(name)") }
    else { failures += 1; print("FAIL: \(name): expected \(expected.sorted()), got \(actual.sorted())") }
}
let left = CGRect(x: 0, y: 0, width: 1440, height: 900)
let right = CGRect(x: 1440, y: 0, width: 1440, height: 900)
func window(_ id: CGWindowID = 42, pid: pid_t = 123, layer: Int = 0,
            bounds: CGRect = left) -> WindowInfo {
    WindowInfo(id: id, pid: pid, layer: layer, bounds: bounds, alpha: 1)
}
func detect(_ windows: [WindowInfo], fullscreen: Bool,
            focused: CGWindowID? = 42, pid: pid_t? = 123,
            screens: [CGDirectDisplayID: CGRect] = [1: left],
            excluding: Set<CGWindowID> = []) -> Set<CGDirectDisplayID> {
    FullscreenDetection.screenIDs(windows: windows, frontPID: pid,
        focusedWindowID: focused, focusedWindowIsFullscreen: fullscreen,
        screens: screens, excluding: excluding)
}
check("native fullscreen at layer 0", detect([window()], fullscreen: true), [1])
check("ordinary maximized window stays dimmable", detect([window()], fullscreen: false), [])
check("ordinary floating window stays dimmable", detect([window(bounds: CGRect(x:100,y:100,width:900,height:600))], fullscreen: false), [])
check("fullscreen only suspends its own display", detect([window(bounds:right)], fullscreen:true, screens:[1:left,2:right]), [2])
check("window-list fallback preserves nonzero-layer fullscreen", detect([window(layer:3)], fullscreen:false), [1])
check("overlay cannot count as fullscreen", detect([window(layer:3)], fullscreen:false, excluding:[42]), [])
check("background app cannot count as fullscreen", detect([window(pid:456,layer:3)], fullscreen:false), [])
check("no front app", detect([window()], fullscreen:true, pid:nil), [])
check("fullscreen without a CG window during transition", detect([], fullscreen:true, focused:nil), [1])
check("missing CG window does not guess across displays", detect([], fullscreen:true, focused:nil, screens:[1:left,2:right]), [])
check("fullscreen can use a visible front-app window without its AX ID", detect([window(bounds:right)], fullscreen:true, focused:nil, screens:[1:left,2:right]), [2])
check("exit fullscreen resumes ordinary dimming", detect([window()], fullscreen:false), [])
let app = NSApplication.shared
let overlay = OverlayWindow(screenFrame: left)
if overlay.collectionBehavior.contains(.fullScreenAuxiliary) {
    failures += 1; print("FAIL: overlay must not join native fullscreen as an auxiliary window")
} else { print("PASS: overlay does not join native fullscreen as an auxiliary window") }
overlay.orderOut(nil)

func expect(_ name: String, _ condition: Bool) {
    if condition { print("PASS: \(name)") }
    else { failures += 1; print("FAIL: \(name)") }
}
expect("overlay is not shared across all Spaces", !overlay.collectionBehavior.contains(.canJoinAllSpaces))
expect("overlay does not stay stationary over Space animations", !overlay.collectionBehavior.contains(.stationary))
expect("overlay can move to the active desktop after planning", overlay.collectionBehavior.contains(.moveToActiveSpace))
if let screen = NSScreen.screens.first {
    let state = ScreenState(screen: screen)
    let engine = HazeEngine(settings: Settings.shared)
    state.plan = .below(42)
    state.transitionGeneration = 3
    state.settledGeneration = 2
    state.overlayA.alphaValue = 0.65
    state.overlayB.alphaValue = 0.45
    state.overlayA.orderFrontRegardless()
    state.overlayB.orderFrontRegardless()
    expect("crossfade fixture starts with both windows visible",
           state.overlayA.isVisible && state.overlayB.isVisible)
    engine.apply(.fullscreen, to: state, snapshot: WindowSnapshot(), duration: 5)
    expect("fullscreen immediately clears both crossfade alpha values",
           state.overlayA.alphaValue == 0 && state.overlayB.alphaValue == 0)
    expect("fullscreen removes both overlay windows",
           !state.overlayA.isVisible && !state.overlayB.isVisible)
    expect("fullscreen invalidates pending crossfade generations",
           state.transitionGeneration > 3 && state.settledGeneration == state.transitionGeneration)
    expect("fullscreen uses its own immediate plan", state.plan == .fullscreen)
    let generation = state.transitionGeneration
    engine.apply(.fullscreen, to: state, snapshot: WindowSnapshot(), duration: 5)
    expect("repeated fullscreen refresh does not restart transitions",
           state.transitionGeneration == generation)
    state.overlayA.alphaValue = 0.65
    state.overlayB.alphaValue = 0.45
    state.suspendImmediately()
    expect("Space change immediately clears both overlays before focus refresh",
           state.plan == .hidden && state.overlayA.alphaValue == 0 && state.overlayB.alphaValue == 0)
    engine.apply(.fullDim, to: state, snapshot: WindowSnapshot(), duration: 2)
    engine.apply(.fullscreen, to: state, snapshot: WindowSnapshot(), duration: 2)
    RunLoop.main.run(until: Date().addingTimeInterval(0.1))
    expect("pending fade-in cannot reshow a fullscreen overlay",
           !state.overlayA.isVisible && !state.overlayB.isVisible)
    expect("pending fade-in cannot restore fullscreen haze opacity",
           state.overlayA.alphaValue == 0 && state.overlayB.alphaValue == 0)
    state.tearDown()
} else {
    failures += 1
    print("FAIL: overlay-transition checks require a logged-in macOS graphical session")
}

// Update checker: version comparison and release parsing, without the network.
expect("a newer patch is an update", UpdateChecker.isNewer("v0.3.1", than: "0.3.0"))
expect("the same version is not an update", !UpdateChecker.isNewer("v0.3.0", than: "0.3.0"))
expect("an older release is not an update", !UpdateChecker.isNewer("v0.2.2", than: "0.3.0"))
expect("numbers compare numerically, not as text", UpdateChecker.isNewer("v0.10.0", than: "0.9.0"))
expect("a release beats its own prerelease", UpdateChecker.isNewer("v1.0.0", than: "1.0.0-rc.1"))
expect("a prerelease is older than its release", !UpdateChecker.isNewer("v1.0.0-rc.1", than: "1.0.0"))
expect("build metadata is ignored", !UpdateChecker.isNewer("v1.0.0+build.5", than: "1.0.0"))
expect("an unreadable tag is never an update", !UpdateChecker.isNewer("latest", than: "0.3.0"))
expect("a development build is recognised", UpdateChecker.isDevelopmentBuild("0.0.0"))
expect("a release build is not a development build", !UpdateChecker.isDevelopmentBuild("0.3.0"))
func release(_ json: String) -> Result<ReleaseInfo, UpdateCheckError> {
    UpdateChecker.parseRelease(Data(json.utf8))
}
expect("reads the tag and page from GitHub's reply",
       release(#"{"tag_name":"v0.3.0","html_url":"https://github.com/jay739/openhaze/releases/tag/v0.3.0","assets":[]}"#)
           == .success(ReleaseInfo(tag: "v0.3.0", page: URL(string: "https://github.com/jay739/openhaze/releases/tag/v0.3.0")!)))
expect("a page outside this repository falls back to the releases page",
       release(#"{"tag_name":"v0.3.0","html_url":"https://example.com/x"}"#)
           == .success(ReleaseInfo(tag: "v0.3.0", page: UpdateChecker.releasesPage)))
expect("malformed JSON is reported as unreadable", release(#"{"tag_name":"#) == .failure(.unreadableResponse))
expect("a reply without a tag is reported as unreadable", release(#"{"message":"Not Found"}"#) == .failure(.unreadableResponse))
expect("a tag that is not a version is reported as unreadable", release(#"{"tag_name":"nightly"}"#) == .failure(.unreadableResponse))
// Accessibility access: only access to every app counts, and the page to allow it on.
expect("access to one app only is not access",
       !AccessibilityAccess.isGranted(trusted: true, trustedForAllApps: false))
expect("access to every app is access",
       AccessibilityAccess.isGranted(trusted: true, trustedForAllApps: true))
expect("no access is not access",
       !AccessibilityAccess.isGranted(trusted: false, trustedForAllApps: false))
expect("before macOS 27.3, being trusted is enough",
       AccessibilityAccess.isGranted(trusted: true, trustedForAllApps: nil))
expect("before macOS 27.3, not being trusted is not access",
       !AccessibilityAccess.isGranted(trusted: false, trustedForAllApps: nil))
func settingsPage(_ major: Int, _ minor: Int) -> String {
    AccessibilityAccess.settingsPageName(
        on: OperatingSystemVersion(majorVersion: major, minorVersion: minor, patchVersion: 0))
}
expect("macOS 26 and older name the page Accessibility",
       settingsPage(14, 0) == "Accessibility" && settingsPage(26, 4) == "Accessibility")
expect("macOS 27.0 to 27.2 name it Device Control and Data Access",
       settingsPage(27, 0) == "Device Control and Data Access"
           && settingsPage(27, 2) == "Device Control and Data Access")
expect("macOS 27.3 and newer name it System & App Protection Override",
       settingsPage(27, 3) == "System & App Protection Override"
           && settingsPage(28, 0) == "System & App Protection Override")
func needsUser(granted: Bool = false, wasGranted: Bool = false, declined: Bool = false,
               _ major: Int, _ minor: Int) -> Bool {
    AccessibilityAccess.needsUser(granted: granted, wasGranted: wasGranted, declined: declined,
        on: OperatingSystemVersion(majorVersion: major, minorVersion: minor, patchVersion: 0))
}
expect("new users on macOS 27.3 and newer get no dot", !needsUser(27, 3) && !needsUser(28, 0))
expect("new users before macOS 27.3 get the dot", needsUser(26, 4) && needsUser(27, 2))
expect("losing access brings the dot on every version",
       needsUser(wasGranted: true, 26, 4) && needsUser(wasGranted: true, 27, 3))
expect("no dot while access works", !needsUser(granted: true, wasGranted: true, 27, 3))
expect("choosing to go without access clears the dot",
       !needsUser(declined: true, 26, 4) && !needsUser(wasGranted: true, declined: true, 27, 3))

// Menu bar icon: its position on a display other than the one macOS reports.
let mainScreen = NSRect(x: 0, y: 0, width: 1920, height: 1080)
let icon = NSRect(x: 872, y: 1050, width: 38, height: 30)
func iconFrame(on screen: NSRect, menuBarHeight: CGFloat = 30) -> NSRect {
    IconLocation.frame(of: icon, from: mainScreen, to: screen, menuBarHeight: menuBarHeight)
}
expect("the icon stays where macOS reports it on its own display", iconFrame(on: mainScreen) == icon)
expect("the icon is at the same place on a display of the same size",
       iconFrame(on: NSRect(x: -1920, y: 0, width: 1920, height: 1080)) == NSRect(x: -1048, y: 1050, width: 38, height: 30))
expect("the icon keeps its distance from the right edge of a narrower display",
       iconFrame(on: NSRect(x: 1920, y: 360, width: 1280, height: 720)) == NSRect(x: 2152, y: 1050, width: 38, height: 30))
expect("the icon fills a taller menu bar",
       iconFrame(on: mainScreen, menuBarHeight: 38) == NSRect(x: 872, y: 1042, width: 38, height: 38))
exit(failures == 0 ? 0 : 1)
