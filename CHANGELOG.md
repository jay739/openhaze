# Changelog

All notable changes to **OpenHaze** are documented here. This project adheres to [Semantic Versioning](https://semver.org/), and every version has a [GitHub release](https://github.com/jay739/openhaze/releases) with downloads for macOS and Windows. From 0.3.0 on, each release also carries `SHA256SUMS.txt`.

## [0.8.2] - 2026-12-28

Scrolling over the Mac menu bar icon now works on macOS 27.3.

- **Scroll over the Mac menu bar icon to change the haze.** On macOS 27.3 scrolling over the icon did nothing. It now changes the intensity, and OpenHaze needs no extra permission for it. With more than one display, it works on each display's menu bar. Thanks to @slrgt for asking for this (#40).
- **The Windows app is unchanged.** Its README now explains that while the tray icon is hidden, you can also scroll over the **^** arrow.

## [0.8.1] - 2026-12-28

Fixes a bug in 0.8.0 that kept a Mac's processor busy the whole time OpenHaze was running.

- **The Mac menu bar icon no longer redraws in a loop.** In 0.8.0 the icon could redraw itself thousands of times a second, even with no red dot showing, and use most of a CPU core. It now redraws only when something about it changes. If you run 0.8.0 on a Mac, please update. Thanks to @lufka for finding this and contributing the fix (#39).
- **An open Settings window stays up to date on Windows.** Turning the haze on or off, or changing its intensity, from the tray, a hotkey, the scroll wheel, a script or a link now shows in the Settings window straight away. Before, the window kept the values it had when it was opened, so it could say the haze was on when it was off.

## [0.8.0] - 2026-12-17

The tray and menu bar icon now show when OpenHaze needs you, instead of relying on a notice that is easy to miss.

- **A red dot on the icon while an update is waiting.** A new release used to be announced with a single balloon on Windows or alert on the Mac, plus an item in the menu, so a missed notice left no sign anywhere. Now the tray or menu bar icon carries a red dot, and its tooltip says an update is waiting in the menu, until you've updated. On Windows, saying no to installing for now keeps the dot.
- **On the Mac, the dot also shows while Accessibility access needs setting up.** Without that access the app runs on a slower fallback and can't reveal with Fn. The dot and a new **Set Up Accessibility Access…** menu item stay until you grant access or choose **Continue Without It** in the welcome window, and come back if access you had is lost later.

## [0.7.1] - 2026-12-10

A save that is cut short can no longer wipe your settings on Windows.

- **Settings are saved safely on Windows.** OpenHaze used to rewrite `%APPDATA%\OpenHaze\settings.txt` in place on every change, so if it was ended at the wrong moment the file could be left empty or cut short, and the next start fell back to the defaults. It now writes the new settings to a temporary file, flushes it to disk and only then puts it in place, so a save that is interrupted leaves the previous settings as they were.
- **Opening the Mac app the first time is explained.** The Mac app isn't notarized by Apple, so macOS blocks it the first time it is opened. The Mac README now has an Install section with Apple's steps for opening it anyway, and the website has a Download button.
- The Mac app itself is unchanged.

## [0.7.0] - 2026-12-07

Scripts and links can now control OpenHaze on Windows, as they already could on the Mac.

- **Control OpenHaze from scripts on Windows.** `OpenHaze.exe on`, `off`, `toggle` or `intensity 60` changes the copy in the tray without opening a window. If OpenHaze isn't running, the command starts it with the change already made. A batch file waits for each command and gets an exit code: 0 when it was done, 1 when OpenHaze couldn't be started or didn't answer, and 2 when the command wasn't understood. The Windows README shows how to get the exit code at a Command Prompt or in PowerShell.
- **`openhaze://` links on Windows.** The installer registers `openhaze://on`, `openhaze://off`, `openhaze://toggle` and `openhaze://intensity?value=60`, the links the Mac app understands, and uninstalling removes them. A link can do those four things and nothing else. On Windows the value is always a whole percentage, so `value=1` means 1% and `value=0.6` is refused.
- **Old update downloads are cleared away on Windows.** Once a new installer has been downloaded and checked, OpenHaze deletes the ones earlier updates left in `%TEMP%\OpenHaze-update`, and uninstalling removes that folder. The version doing the download is the one that clears up, so this starts with the first update after 0.7.0.
- The Mac app is unchanged.

## [0.6.0] - 2026-12-02

OpenHaze for Windows can now update itself from the tray, instead of sending you to the release page.

- **Install updates from the tray on Windows.** When a newer release is out, the balloon, the "Update available" item and "Check for updates" all ask whether to install it. Say yes and OpenHaze downloads the installer with its progress in the tray menu, closes, updates and starts again on the new version. Nothing is downloaded until you say yes.
- **Every download is checked before it runs.** OpenHaze takes only the installer published with that release in this repository, and runs it only if its size and SHA-256 match what the release lists. A file that doesn't match is deleted. If anything goes wrong, OpenHaze says what happened and offers the release page instead.
- **Install 0.6.0 from the release page once.** Updating from inside the app starts with this version, so 0.5.0 and older still open the release page. A copy built with `build.bat` always does, because installing would add a second copy instead of updating it.
- The Mac app is unchanged: it still tells you about a new release and opens the release page.

## [0.5.0] - 2026-11-28

OpenHaze for Windows can now reveal every window while you hold a key, as the Mac app does with Fn.

- **Hold Right Ctrl to reveal on Windows.** Hold Right Ctrl on its own and the haze fades out of the way, so you can see the windows behind; let go and it comes back. A quick tap, a shortcut such as Ctrl+C, or a Ctrl+click never reveals anything, and pressing another key during a reveal brings the haze straight back. It is on by default and can be turned off under Settings → Focus. While an admin window has focus, Windows keeps the key from OpenHaze, so the reveal does not work there.
- Two hints in the Windows Settings window that were cut off at the right edge, the shortcut hint and the two-monitor tip, now wrap and read in full.

## [0.4.0] - 2026-11-20

OpenHaze for Windows now follows light and dark mode, as the Mac app does.

- **A separate haze for dark mode on Windows.** In Settings, "Use a different haze intensity and color when Windows is in dark mode" turns on a second intensity and color, which take over as soon as Windows switches to dark mode. While they are in effect, the tray slider, the hotkeys and the scroll wheel adjust them.
- **The Windows Settings window turns dark with Windows**, title bar included, and switches while it is open. A new Theme choice under System (Match Windows, Light, Dark) can keep it light or dark either way. It changes only the window, never the haze.
- The Dimming settings are easier to read: the dark-mode rows sit indented under their switch, and the sliders no longer overlap the row below, which used to take some of that row's clicks.
- The Windows README leads with the installer and describes light and dark mode.

## [0.3.0] - 2026-11-09

OpenHaze now tells you when a new version is out, and upgrading on Windows no longer stops on a running copy.

- **Update notices on both platforms.** Once a day the app asks GitHub for the latest release. A newer one appears at the top of the menu bar or tray menu and is announced once, with a balloon on Windows and an alert on macOS, and either one opens the release page. Nothing is downloaded or installed automatically. "Check for updates" in the menu checks right away, and the daily check can be turned off in Settings.
- **The Windows installer closes a running OpenHaze by itself.** Setup used to list it as a blank entry, fail to close it, and then stop with "DeleteFile failed; code 5". OpenHaze now has a proper name in Windows, exits cleanly when an installer or a logoff asks it to, and Setup ends it as a last resort. The "Do not close the applications" option is gone, because it could only end in that error.
- **The macOS app passes strict signature checks again.** 0.2.2 hid the `.app` extension in the disk image, which stores Finder data on the app that `codesign --verify --strict` rejects. The extension is visible again, and packaging now runs the strict check itself.
- Releases now include `SHA256SUMS.txt` for checking the downloads.

## [0.2.2] - 2026-10-22

- The macOS disk image opens to a drag-to-install window drawn in the app's own colors.
- The Windows About box shows the real version instead of "1.0".

## [0.2.1] - 2026-10-19

- macOS apps in native fullscreen (the green button) are no longer dimmed. Thanks to @miaomiao-wzs for reporting this (#5) and contributing the fix (#6).

## [0.2.0] - 2026-09-19

- Windows: a UAC prompt or the lock screen now dims everything instead of nothing, and a fullscreen app dims the other monitors.
- Windows: a real installer with a Start Menu shortcut, an optional startup entry and an uninstaller replaces the renamed raw exe.
- A proper app icon for the exe, the installer, the landing page and the social preview.

## [0.1.0] - 2026-07-06

- First public release: window dimming for macOS and Windows.
