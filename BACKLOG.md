# Backlog

Work on OpenHaze that is understood well enough to start without digging back through old PRs. Items are ordered by how much it hurts to leave them undone, not by effort. Finished items are removed once the release that carries them ships. GitHub Issues are for anything that needs discussion with users; this file is the working queue.

## B-17: Match the Mac permission steps to macOS 27.3

- **Status:** open
- **Size:** S
- **Touches:** `macos/Sources/OpenHaze/OnboardingWindow.swift` (the "Accessibility access" text and the "Grant Accessibility Access" button), `macos/Sources/OpenHaze/StatusItemController.swift` (the "Set Up Accessibility Access…" item and the tooltip), `macos/README.md` (First run, Using it, Uninstall)
- **Why:** macOS 27.3 keeps the Accessibility list for assistive tools such as screen readers, and other apps are allowed under Privacy & Security > System & App Protection Override (https://support.apple.com/en-us/149699). OpenHaze still tells people to look for Accessibility, so on 27.3 its steps lead to a list they can't find. Developers also report that the system prompt no longer appears there (https://developer.apple.com/forums/thread/860570). Not tested yet: whether allowing OpenHaze under the new page makes `AXIsProcessTrusted()` true. Risk: Apple warns that the full override lets an app read all your data and see every keystroke, so the text must not push people into it, and OpenHaze works without it. Fix this before the MacPip launch on 2027-01-19.
- **Done when:** a hands-on test on macOS 27.3 shows which choice gives OpenHaze the access it uses, and the welcome window, the menu item, the tooltip and the README name the right page on 27.3 and on older versions.

## B-1: Prove the Windows upgrade over a running copy

- **Status:** open
- **Size:** S
- **Touches:** `windows/installer.iss` (`CloseApplications`, the `[Code]` `CurPageChanged` hook), `windows/OpenHaze.cs` (`HotkeyWindow.WndProc`)
- **Why:** 0.3.0's fix was verified by asking Restart Manager to close the app directly, and the installer script only compiles in CI. Nobody has clicked through a real upgrade yet. If the `[Code]` hook misfires, "Do not close the applications" comes back and an upgrade over a running copy fails with "DeleteFile failed; code 5", as it did in 0.2.2.
- **Done when:** installing over a running 0.2.x closes it without an error, and installing over a running 0.3.0 lists "OpenHaze", offers only "Automatically close", closes it cleanly and relaunches it from the last page.

## B-2: Finish the hands-on checks from PR #4

- **Status:** open
- **Size:** S
- **Touches:** `windows/OpenHaze.cs` (the secure-desktop branch using `Native.IsSecureDesktopActive`, `IsFullscreenOnMonitor`), `windows/installer.iss`
- **Why:** the UAC and fullscreen fixes shipped in 0.2.0 without a test on a real desktop, and the installer's Start Menu and uninstall entries were never checked. A regression in either is invisible in CI.
- **Done when:** a UAC prompt full-dims every monitor, a fullscreen game dims the other monitors, and the Start Menu shortcut, the Installed apps entry and uninstalling all work.

## B-3: See the update notices on screen

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Sources/OpenHaze/StatusItemController.swift` (`checkForUpdates`, `offerUpdate`), `windows/OpenHaze.cs` (`TrayContext.CheckForUpdates`, `OnUpdateCheckFinished`)
- **Why:** the Windows update path was proven on a real install when an installed 0.6.0-test build offered 0.6.0 from the tray, downloaded and checked it, installed it and started again on the new version. Still not looked at: the macOS "Update available" item and alert, and what "Check for updates" says on a build that is already current.
- **Done when:** a Mac build stamped older than the latest release (`CFBundleShortVersionString` 0.2.9 in `macos/Support/Info.plist`) shows "Update available" in the menu and one alert that leads to the release page, and "Check for updates" on a current build says it is up to date on both platforms.

## B-4: Move off hdiutil before macOS drops it

- **Status:** open
- **Size:** M
- **Touches:** `macos/package-dmg.sh` (the `dmgbuild` call and the `hdiutil attach` in the signature check), the pinned `dmgbuild==1.6.7`
- **Why:** macOS 27 warns that `hdiutil create`, `attach`, `convert` and `imageinfo` are deprecated in favour of `diskutil image`. If a later macOS or runner image removes them, release packaging breaks on the tag push. Risk: changing the tool changes how the image is written, so a careless switch can quietly lose the Finder layout or the signature check.
- **Done when:** packaging runs without hdiutil (or dmgbuild gains a `diskutil image` backend and the pin is bumped), and the window layout and `codesign --verify --deep --strict` still pass.

## B-10: Install updates from inside the Mac app

- **Status:** open
- **Size:** L
- **Touches:** `macos/Sources/OpenHaze/UpdateChecker.swift`, `macos/Sources/OpenHaze/StatusItemController.swift` (`offerUpdate`, `openUpdatePage`), `macos/Sources/OpenHaze/PreferencesWindow.swift` (the "never downloads or installs" note), `macos/README.md`
- **Why:** from 0.6.0 the Windows app updates itself, while the Mac app still sends people to the release page to download and drag in a new disk image. Risk: the app is ad-hoc signed, and a rebuilt copy loses its Accessibility grant (see `macos/README.md`), so an update that installs itself without saying so would leave OpenHaze running without that access.
- **Done when:** the Mac app downloads the new disk image only after a yes, runs it only if its size and SHA-256 match the release, replaces itself and starts again, and tells the user how to grant Accessibility again if the update lost it.

## B-16: Stop reopening the Mac welcome window after Continue Without It

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Sources/OpenHaze/AppDelegate.swift` (`applicationDidFinishLaunching`, which opens the welcome window whenever `AXIsProcessTrusted()` is false), `Settings.accessibilityDeclined` (added by B-15)
- **Why:** the welcome window opens at every launch while Accessibility access is missing, including for someone who already chose **Continue Without It**, and with Start at login that is every login. Since B-15 that choice is saved, so the app can respect it.
- **Done when:** after **Continue Without It**, the next launch doesn't open the welcome window, while a first launch and a launch after access was lost still do.

## B-6: Clear the Swift compiler warnings in the settings window

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Sources/OpenHaze/PreferencesWindow.swift` (the `Timer.publish(...).autoconnect()` property in `GeneralTab`, the `[weak copiedBox]` capture in `CodeRow`)
- **Why:** Swift 6.4 warns about both. Under a stricter language mode they can become errors and stop the build.
- **Done when:** `./build.sh` on the newest Xcode prints no warnings.

## B-14: Make the intensity link mean the same on both platforms

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Sources/OpenHaze/AppDelegate.swift` (`handle(_:)`, which reads `value` as `v > 1 ? v / 100 : v`), `macos/README.md`
- **Why:** on Windows `openhaze://intensity?value=1` sets 1% and `value=0.6` is refused, while on the Mac `value=1` sets 100% and `value=0.6` sets 60%, so a link written for one platform does something else on the other. Risk: changing the Mac breaks existing Mac links that use fractions, so documenting the difference may be better than changing it.
- **Done when:** the Mac reads `value` as a whole percentage from 0 to 100 like Windows, with the change in the CHANGELOG, or the Mac README says that it also accepts fractions and how it reads them.

## B-18: Keep the red dot icon readable on every menu bar

- **Status:** open
- **Size:** S
- **Touches:** `macos/Sources/OpenHaze/MenuBarIcon.swift` (`image(enabled:needsUser:appearance:)`), `macos/Sources/OpenHaze/StatusItemController.swift` (`updateIcon`)
- **Why:** while the dot is showing, the icon is one image drawn for a single light or dark look. With two displays, one with a light menu bar and one with a dark one, both get the same image, so the windows in the icon can blend into one of the bars. The dot itself is still drawn. Risk: a fix that sets a new image for each menu bar could bring back the redraw loop fixed in 0.8.1.
- **Done when:** with a light wallpaper on one display and a dark one on the other, the icon and its dot are easy to see on both, and the app stays idle.

## B-7: Clean the remaining em dashes

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Support/makeicon.swift` (2), `macos/Sources/OpenHaze/HazeEngine.swift` (2), `macos/build.sh` (1)
- **Why:** the house style has no em dashes. Each file is cleaned in the same change the next time it is edited for another reason, so this item shrinks on its own.
- **Done when:** `git grep -P '\x{2014}'` finds nothing.
