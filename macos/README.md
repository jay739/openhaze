# OpenHaze

A native macOS menu-bar utility that dims background windows so the one you're
working in stands out. It's a free, open-source alternative to
[HazeOver](https://hazeover.com), written from scratch (if you love the idea,
support the original!).

Built with Swift + AppKit, no dependencies, about 2,100 lines.

## Features

| Feature | Status |
|---|---|
| Dim all background windows, front window stays bright | ✅ |
| Adjustable intensity, from soft shade to blackout (0–100%) | ✅ |
| Smooth GPU-accelerated crossfade on focus change, adjustable duration | ✅ |
| Highlight a single window **or** all windows of the front app | ✅ |
| Multi-display: independent focus per display, or dim other displays entirely | ✅ |
| Menu bar slider + **scroll over the icon** to adjust intensity | ✅ |
| ⌥-click or right-click the menu bar icon to toggle | ✅ |
| Global hotkeys: toggle (default ⌃⌥⌘H), increase/decrease intensity | ✅ |
| **Hold Fn** to temporarily reveal all windows (great while dragging) | ✅ |
| Desktop click reveals everything, or dims everything if you prefer | ✅ |
| Custom haze color | ✅ |
| Separate intensity & color for Light / Dark system appearance | ✅ |
| AppleScript: `tell application "OpenHaze" to set intensity to 60` | ✅ |
| URL scheme: `openhaze://toggle`, `openhaze://intensity?value=60` | ✅ |
| Start at login | ✅ |
| Works with Spaces & Mission Control | ✅ |
| Native fullscreen / Split View dimming | ❌ (haze pauses there) |
| Shortcuts-app native actions / Focus Filters | ❌ (use AppleScript/URL from Shortcuts instead) |

## Install

Download `OpenHaze-<version>-macOS.dmg` from the
[latest release](https://github.com/jay739/openhaze/releases/latest), open it,
and drag OpenHaze onto the Applications shortcut.

OpenHaze isn't notarized by Apple, so the first time you open it, macOS stops
it with a warning. To open it anyway, as Apple describes in
[Open a Mac app from an unknown developer](https://support.apple.com/guide/mac-help/open-a-mac-app-from-an-unknown-developer-mh40616/mac):

1. Open OpenHaze once, and click **Done** on the warning.
2. Choose Apple menu → **System Settings**, click **Privacy & Security**, and
   scroll down to **Security**.
3. Click **Open Anyway**. The button is there for about an hour after you
   tried to open the app.
4. Enter your login password, then click **Open** when the warning comes back.

## Build from source

```bash
cd macos
./build.sh --install --run
```

That compiles with `swiftc` (plain Command Line Tools are enough; SwiftPM and
Xcode aren't needed), assembles `build/OpenHaze.app`, ad-hoc signs it, copies
it to `~/Applications`, and launches it.

To package `build/OpenHaze.app` into the drag-to-install disk image, run
`./package-dmg.sh 0.2.1` after `./build.sh` (it needs Python 3.10 or newer for
dmgbuild). The version only names the file; releases stamp the app's own
version from the tag.

## First run

OpenHaze starts working immediately. It will offer to enable **Accessibility**
access (System Settings → Privacy & Security → Accessibility):

- **With it:** focus changes are detected instantly via Accessibility events,
  and the Fn-reveal gesture works.
- **Without it:** a lightweight window-list poll (~7×/sec, sub-millisecond) is
  used instead. Everything still works; reactions are just up to ~150 ms slower.

Until you grant access or choose **Continue Without It** in the welcome window,
the menu bar icon carries a red dot and the menu offers **Set Up Accessibility
Access…**. If access you had is lost later, for example after a rebuild, the
dot comes back.

> Because the app is ad-hoc signed, **rebuilding it invalidates the
> Accessibility grant**. After a rebuild, toggle OpenHaze off and on again in
> the Accessibility list (or remove and re-add it).

## Using it

- **Click** the menu bar icon → intensity slider, toggle, Settings.
- **Scroll** over the icon → adjust intensity live.
- **⌥-click / right-click** the icon → toggle dimming.
- **⌃⌥⌘H** → toggle dimming (rebindable in Settings → Shortcuts).
- **Hold Fn** → temporarily reveal all windows.
- **Click the wallpaper** → haze fades out (configurable).
- **A red dot on the icon** → OpenHaze needs you: an update is waiting (at the
  top of the menu), or Accessibility access needs setting up. It goes away once
  you've dealt with it.

Settings tabs: **General** (intensity, color, fade duration, per-appearance
settings, login item), **Focus** (single window vs. app windows, desktop
behavior, Fn reveal), **Displays** (independent vs. single-display focus),
**Shortcuts**, **Automation** (copy-paste examples), **About**.

## Automation

```bash
# AppleScript (first use asks for automation permission)
osascript -e 'tell application "OpenHaze" to set enabled to false'
osascript -e 'tell application "OpenHaze" to set intensity to 60'
osascript -e 'tell application "OpenHaze" to get intensity'

# URL scheme (Terminal, Raycast, Alfred, Shortcuts "Open URL")
open "openhaze://toggle"
open "openhaze://on"
open "openhaze://off"
open "openhaze://intensity?value=60"
```

## How it works

A borderless, click-through overlay window (two per display, for crossfading)
is inserted into the global window stack **directly beneath the focused
window** using `NSWindow.order(.below, relativeTo:)` with the target's window
number. Everything under the overlay is behind the haze; everything above it
(the focused window, its sheets and popovers, floating panels, the Dock and
menu bar) stays bright. Focus is tracked with Accessibility events
(`AXObserver`) plus workspace notifications, with a cheap
`CGWindowListCopyWindowInfo` poll as a permission-free fallback and drift
corrector.

## Project layout

```
Sources/OpenHaze/
  main.swift              app entry
  AppDelegate.swift       wiring, URL scheme, AppleScript bridge
  Settings.swift          UserDefaults-backed preferences model
  HazeEngine.swift        per-display planning + overlay orchestration
  FocusTracker.swift      AX observers, workspace events, Fn key
  WindowSnapshot.swift    CGWindowList helpers
  OverlayWindow.swift     the haze window
  StatusItemController.swift  menu bar UI
  MenuBarIcon.swift       menu bar icon, with a red dot when OpenHaze needs you
  UpdateChecker.swift     asks GitHub for the newest release
  PreferencesWindow.swift SwiftUI settings tabs
  ShortcutRecorder.swift  hotkey recorder control
  HotkeyManager.swift     Carbon global hotkeys
  OnboardingWindow.swift  first-run / permission flow
  StateBox.swift          @State replacement (CLT lacks SwiftUI macros)
Support/                  Info.plist, sdef, icon and dmg background generators
build.sh                  build + bundle + sign (+ --install --run)
package-dmg.sh            drag-to-install .dmg, laid out by dmg-settings.py
```

## Known limitations

- Native fullscreen and Split View spaces are left undimmed (the haze pauses).
- If two apps' windows interleave in "app windows" mode, windows sitting
  between the front app's windows stay bright.
- Rebuilding requires re-granting Accessibility (ad-hoc signature changes).

## Fullscreen regression checks

Run `bash macos/test.sh` to check fullscreen detection, display selection, and
that the overlay cannot join a native fullscreen Space as an auxiliary window.
Overlay lifecycle checks require a logged-in macOS graphical session.
These checks do not replace a real window-server test.

After building, check the following manually with Accessibility enabled:

1. A normal or maximized window stays bright and its background is dimmed.
2. Enter native fullscreen with the green button: the fullscreen window stays bright.
3. Exit fullscreen: background dimming resumes.
4. Switch repeatedly between a dimmed desktop and a fullscreen app. Fullscreen
   must appear bright immediately, without a dim-then-fade-out transition.

## Uninstall

Quit from the menu bar, delete OpenHaze from `/Applications` (or from
`~/Applications` if you built it yourself), and remove the entry from System
Settings → Accessibility. To remove its settings too, run
`defaults delete dev.openhaze.OpenHaze`.
