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

## B-12: Save the Windows settings file safely

- **Status:** open
- **Size:** XS
- **Touches:** `windows/OpenHaze.cs` (`HazeSettings.Save`, which calls `File.WriteAllLines(PathFor(), lines)` on every change, and `HazeSettings.Load`)
- **Why:** `Save` rewrites `%APPDATA%\OpenHaze\settings.txt` in place, so a crash or power cut during a save can leave it empty or cut short, and `Load` then quietly falls back to the defaults for everything it can't read. A save happens on every change, including each hotkey press, scroll notch and, since B-11, each script command or link.
- **Done when:** `Save` writes the new contents to a temporary file in the same folder and then swaps it in for `settings.txt` (`File.Replace`, or `File.Move` when there is no file yet), a test shows that a save that fails partway leaves the previous file intact, and a temporary file left behind by a crash doesn't stop the next start.

## B-11: Control OpenHaze from scripts on Windows

- **Status:** done, waiting for the next release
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

## B-13: Keep an open Settings window up to date on Windows

- **Status:** open
- **Size:** S
- **Touches:** `windows/SettingsForm.cs` (`OnSettingsChanged`, which returns unless the theme changed; `enabledBox` and the intensity rows made by `AddIntensityRow`, which read the settings once when the window opens)
- **Why:** a hotkey, the tray menu, the scroll wheel, a script or a link can change the haze while Settings is open, and the window keeps showing the old on or off state and intensity until it is reopened. Nothing is lost, because each control writes only its own value when it is moved, but the window can say the haze is on when it is off. Risk: setting a control from code fires its change handler, which saves and notifies again, so a careless refresh can loop or write back a rounded intensity.
- **Done when:** with Settings open, changing the haze from a hotkey, the tray menu or `OpenHaze.exe off` updates the checkbox and sliders straight away, without saving again or changing the stored value.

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
