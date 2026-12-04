# Backlog

Work on OpenHaze that is understood well enough to start without digging back through old PRs. Items are ordered by how much it hurts to leave them undone, not by effort. Finished items are removed once the release that carries them ships. GitHub Issues are for anything that needs discussion with users; this file is the working queue.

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
- **Size:** S
- **Touches:** `windows/OpenHaze.cs` (`TrayContext.CheckForUpdates`, `OnUpdateCheckFinished`, `OfferUpdate`, `DownloadAndInstall`), `macos/Sources/OpenHaze/StatusItemController.swift` (`checkForUpdates`, `offerUpdate`)
- **Why:** the version comparison and parsing are covered by `windows/test.bat` and `macos/test.sh`, and both platforms were run against GitHub, but the menu item, the Windows balloon, the install prompt and the macOS alert have not been looked at.
- **Done when:** a build stamped older than the latest release (`OPENHAZE_VERSION=0.2.9` for `build.bat`, or `CFBundleShortVersionString` 0.2.9 in `macos/Support/Info.plist`) shows "Update available" in the menu and one notice that leads to the release page, "Check for updates" on a current build says it is up to date, and an installed Windows copy that is behind the latest release offers to install it, shows the download progress in the tray menu, and comes back on the new version.

## B-4: Move off hdiutil before macOS drops it

- **Status:** open
- **Size:** M
- **Touches:** `macos/package-dmg.sh` (the `dmgbuild` call and the `hdiutil attach` in the signature check), the pinned `dmgbuild==1.6.7`
- **Why:** macOS 27 warns that `hdiutil create`, `attach`, `convert` and `imageinfo` are deprecated in favour of `diskutil image`. If a later macOS or runner image removes them, release packaging breaks on the tag push. Risk: changing the tool changes how the image is written, so a careless switch can quietly lose the Finder layout or the signature check.
- **Done when:** packaging runs without hdiutil (or dmgbuild gains a `diskutil image` backend and the pin is bumped), and the window layout and `codesign --verify --deep --strict` still pass.

## B-11: Control OpenHaze from scripts on Windows

- **Status:** open
- **Size:** M
- **Touches:** `windows/OpenHaze.cs` (`Program.Main`, where a second copy only says "already running"; `HotkeyWindow.WndProc`; `TrayContext`), `windows/installer.iss` (`[Registry]`, for the link), `windows/README.md`, `README.md` (the "macOS extras" bullet). The Mac version to match is `handle(_:)` in `macos/Sources/OpenHaze/AppDelegate.swift`.
- **Why:** the Mac app can be driven by AppleScript and `openhaze://` links, while on Windows only the tray, the Settings window and the hotkeys can change anything, so a script or a scheduled task can't turn the haze off. It is the main gap between the two apps. Risk: once the link is registered, a web page can try to open one, so a link must never do more than the four commands below.
- **Done when:** `OpenHaze.exe` with an on, off, toggle or intensity command, and the links `openhaze://on`, `openhaze://off`, `openhaze://toggle` and `openhaze://intensity?value=60`, change the running copy without opening a window or adding a second tray icon; a command sent while OpenHaze is closed starts it first; an unknown command or a bad value changes nothing; and uninstalling removes the link.

## B-10: Install updates from inside the Mac app

- **Status:** open
- **Size:** L
- **Touches:** `macos/Sources/OpenHaze/UpdateChecker.swift`, `macos/Sources/OpenHaze/StatusItemController.swift` (`offerUpdate`, `openUpdatePage`), `macos/Sources/OpenHaze/PreferencesWindow.swift` (the "never downloads or installs" note), `macos/README.md`
- **Why:** from 0.6.0 the Windows app updates itself, while the Mac app still sends people to the release page to download and drag in a new disk image. Risk: the app is ad-hoc signed, and a rebuilt copy loses its Accessibility grant (see `macos/README.md`), so an update that installs itself without saying so would leave OpenHaze running without that access.
- **Done when:** the Mac app downloads the new disk image only after a yes, runs it only if its size and SHA-256 match the release, replaces itself and starts again, and tells the user how to grant Accessibility again if the update lost it.

## B-6: Clear the Swift compiler warnings in the settings window

- **Status:** open
- **Size:** XS
- **Touches:** `macos/Sources/OpenHaze/PreferencesWindow.swift` (the `Timer.publish(...).autoconnect()` property in `GeneralTab`, the `[weak copiedBox]` capture in `CodeRow`)
- **Why:** Swift 6.4 warns about both. Under a stricter language mode they can become errors and stop the build.
- **Done when:** `./build.sh` on the newest Xcode prints no warnings.

## B-9: Clear out downloaded Windows installers

- **Status:** done, waiting for the next release
- **Size:** XS
- **Touches:** `windows/UpdateChecker.cs` (`DownloadInstaller`, `DownloadFolder`), `windows/installer.iss` (a new `[UninstallDelete]` entry)
- **Why:** once in-app updates ship, each update leaves its verified `OpenHaze-x.y.z-Setup.exe` (about 2 MB) in `%TEMP%\OpenHaze-update`, and nothing removes it. Windows does not empty the temp folder on restart, and Storage Sense, when it is on, cleans it by default only when the disk runs low, so the installers pile up one per release and outlive an uninstall. Every update downloads afresh and never reuses an old file, so this is tidiness, not a fault.
- **Done when:** after a second in-app update the folder holds only that update's installer, and uninstalling OpenHaze removes the folder.

## B-7: Clean the remaining em dashes

- **Status:** open
- **Size:** XS
- **Touches:** `macos/README.md` (6), `macos/Support/makeicon.swift` (2), `macos/Sources/OpenHaze/OnboardingWindow.swift` (2), `macos/Sources/OpenHaze/HazeEngine.swift` (2), `macos/build.sh` (1)
- **Why:** the house style has no em dashes. Each file is cleaned in the same change the next time it is edited for another reason, so this item shrinks on its own.
- **Done when:** `git grep -P '\x{2014}'` finds nothing.
