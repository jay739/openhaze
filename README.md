# OpenHaze

<p align="center">
  <img src="windows/Support/AppIcon-512.png" alt="OpenHaze icon" width="128" />
</p>

Dim background windows. Focus on the one that matters.

<p align="center">
  <a href="https://macpip.com/apps/openhaze?ref=badge"><img src="https://macpip.com/badge/openhaze.svg" height="58" alt="Listed on MacPip"></a>
</p>

<p align="center">
  <img src="docs/demo.webp" alt="OpenHaze on Windows: the window in focus stays bright while the other window fades into a haze, then the tray menu adjusts the intensity" width="800" />
</p>

OpenHaze highlights your active window by fading everything behind it into an adjustable haze, from a soft shade to a total blackout. It is an open-source recreation of the excellent [HazeOver](https://hazeover.com) for macOS, plus a native Windows sibling that HazeOver never had.

Both implementations are small, dependency-free, and native:

|             | macOS                               | Windows                              |
| ----------- | ----------------------------------- | ------------------------------------ |
| Code        | Swift + AppKit, ~2,100 lines        | C# + WinForms, ~3,000 lines          |
| Builds with | plain Command Line Tools (`swiftc`) | the `csc.exe` bundled inside Windows |
| Get started | [`macos/`](macos/)                  | [`windows/`](windows/)               |

## Features

- Dim all background windows; the front window stays bright
- Adjustable intensity (0 to 100%) with smooth crossfade transitions
- Highlight a single window or all windows of the front app
- Multi-monitor modes: independent focus per display, or one lit display with the rest fully dimmed
- Menu bar / tray slider, and scroll over the icon to adjust intensity
- Global hotkeys (toggle, intensity up/down)
- Hold a key to reveal every window, and let go to bring the haze back: Fn on macOS, Right Ctrl held on its own on Windows
- Custom haze color, desktop-click reveal, launch at login
- Light and dark mode: an optional second intensity and haze color for when the system is in dark mode, since a dark desktop needs a lighter haze. The settings window follows the system theme, and on Windows it can also stay Light or Dark
- Update checks: once a day OpenHaze asks GitHub for the latest release. On Windows it can then download the new installer, check it against the checksums published with the release, and update itself once you say yes; on macOS it offers to open the download page. While an update is waiting, the tray or menu bar icon carries a red dot. The daily check can be turned off in Settings
- Scripting: AppleScript and `openhaze://` links on macOS; on Windows, commands such as `OpenHaze.exe off` from a script, and the same `openhaze://` links

## Roadmap

Planned and known work is tracked in [BACKLOG.md](BACKLOG.md), ordered by impact.

## Install

Grab a build from the [releases page](https://github.com/jay739/openhaze/releases), or build from source in seconds. The Mac app isn't notarized by Apple, so opening it the first time takes one extra step, described in [macos/README.md](macos/README.md#install).

```bash
# macOS
cd macos && ./build.sh --install --run

# Windows: double-click windows\build.bat, or from a terminal:
cd windows && build.bat
```

## Settings users can change

All settings live in the tray/menu-bar UI; nothing needs a config file edit.

| Setting                                                                                                                                          | Where it is stored                                                                 |
| ------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| Intensity and haze color (normal and dark mode), per-monitor mode, hold-to-reveal, hotkeys, launch at login, update checks, Windows window theme | macOS: standard `defaults` preferences. Windows: `%APPDATA%\OpenHaze\settings.txt` |

## How it works

The trick is the same on both platforms: full-screen, click-through overlay windows are inserted into the global z-order directly beneath the focused window (`NSWindow.order(.below, relativeTo:)` on macOS, `SetWindowPos(overlay, hWndInsertAfter: foreground, ...)` on Windows). Everything below the overlay is hazed; the focused window and everything above it stays bright. Two overlays per display crossfade for smooth transitions. Focus changes come from Accessibility events (macOS) or `SetWinEventHook` (Windows), with a cheap window-list poll as a fallback and drift corrector.

## Credit

Inspired by, and a tribute to, [HazeOver by Pointum](https://hazeover.com). This project is a free, open-source alternative that reimplements the concept from scratch and shares no code or assets with the original. If you like the idea, buy HazeOver.

**Contributors.** Thanks to the people whose code is part of OpenHaze:

- [@miaomiao-wzs](https://github.com/miaomiao-wzs): stopped the Mac app dimming native full-screen apps ([#6](https://github.com/jay739/openhaze/pull/6)).
- [@lufka](https://github.com/lufka): stopped the Mac menu bar icon redrawing in a loop ([#39](https://github.com/jay739/openhaze/pull/39)).

## Contributing and security

See [CONTRIBUTING.md](CONTRIBUTING.md). Report vulnerabilities privately per [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
