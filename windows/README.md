# OpenHaze for Windows

Dims background windows so the one you're working in stands out. It's the
Windows sibling of the Mac OpenHaze, and both are free, open-source alternatives
to [HazeOver](https://hazeover.com). Designed with **dual-monitor setups** in
mind.

Single C# / WinForms app, about 3,000 lines, **zero dependencies**: it compiles
with the `csc.exe` that ships inside every Windows 10/11 install.

## Install

Download `OpenHaze-<version>-Setup.exe` from the
[latest release](https://github.com/jay739/openhaze/releases/latest) and run
it. It's a real installer (Start Menu shortcut, optional desktop shortcut,
optional "start with Windows", proper entry in Add/Remove Programs) that
installs per-user, so it never asks for admin rights.

If SmartScreen complains, that's because the binary is unsigned, not
malicious: choose "More info", then "Run anyway".

## Build it yourself

1. Get the source: clone the repository, or use **Code → Download ZIP** on
   GitHub and unzip it.
2. Open the `windows` folder and double-click **`build.bat`**. It compiles
   `OpenHaze.exe` in a second or two and offers to launch it.
3. That's it: no permission prompts, no SDK. Look for the amber-window icon in
   the tray (you may need to drag it out of the tray overflow).

This produces a portable `OpenHaze.exe` you can run from anywhere; it's the
same zero-dependency path CI uses to build the release installer.

## Using it

| Action                          | Result                                       |
| ------------------------------- | -------------------------------------------- |
| Click / right-click tray icon   | Menu with intensity slider, toggle, Settings |
| **Double-click** tray icon      | Toggle dimming on/off                        |
| **Scroll wheel over** tray icon | Adjust intensity (5% per notch)              |
| **Ctrl+Alt+H**                  | Toggle dimming (rebindable)                  |
| **Hold Right Ctrl** on its own  | Reveal all windows until you let go          |
| Click the desktop               | Haze fades out (configurable)                |

If Windows 11 keeps the icon in the hidden icons popup, you can also scroll over
the **^** arrow that opens it. To keep the icon on the taskbar instead, turn on
OpenHaze under **Settings → Personalization → Taskbar → Other system tray icons**.

## The two-monitor modes (Settings → Monitors)

- **Independent focus:** each monitor keeps its own top window bright.
  Good when you actively work on both screens.
- **One focused monitor:** the monitor with the active window behaves
  normally; the other monitor is dimmed _entirely_. This is the one to try
  first if you lose track of where your focus is: the lit monitor is always
  the one you're on.

A fullscreen window (a game, a video, anything covering its whole monitor,
taskbar included) dims the other monitors entirely regardless of which mode
is selected, the same as **One focused monitor** would.

Everything else is in Settings: intensity, fade duration, haze color and their
dark-mode versions, active-window vs whole-app highlighting, desktop behavior,
hold-to-reveal, hotkeys, start-with-Windows, the daily update check, and the
window theme.

## Hold to reveal

Hold **Right Ctrl** on its own and the haze fades out of the way, so you can
glance at the windows behind; let go and it comes back. It's the Windows
version of holding Fn on the Mac, since Windows never sees the Fn key.

Right Ctrl only counts when it's held by itself for about a quarter of a
second. A quick tap, a shortcut like Ctrl+C, or a Ctrl+click never reveals
anything, and pressing another key while revealed brings the haze straight
back. It's on by default; turn it off under **Settings → Focus**.

## Light and dark mode

A dark desktop already looks dimmer, so the haze that suits a light theme is
usually too strong on a dark one. Under **Settings → Dimming**, tick **Use a
different haze intensity and color when Windows is in dark mode**, then set the
**Intensity** and **Haze color** indented under it. OpenHaze switches between
the two sets as soon as Windows does. While the dark-mode values are in effect,
the tray slider, the intensity hotkeys and the scroll wheel adjust those.

OpenHaze follows Windows' **app mode** (Settings → Personalization → Colors →
Choose your mode). If that's set to **Custom**, it's the "default app mode"
that counts, not the "default Windows mode".

The Settings window follows the same setting, title bar included. To keep it
light or dark whatever Windows does, pick **Light** or **Dark** next to
**Theme** under **Settings → System**; **Match Windows** goes back to
following Windows. Theme changes only how the Settings window looks: the
haze's dark-mode values always follow Windows. The tray menu stays light, and
so do the color picker and pop-up messages such as About, which are Windows'
own dialogs.

## Updates

Once a day OpenHaze asks GitHub whether a newer release is out. If one is, a
balloon says so once and the tray menu gets an **Update available** item.
**Check for updates…** in the tray menu checks right away, and the daily check
can be turned off under **Settings → System**.

While an update is waiting, the tray icon also carries a red dot and its
tooltip says an update is waiting in the menu, so a missed balloon still leaves
a sign. The dot stays until you update, even if you say no to installing for
now.

Choosing the update asks whether to install it. Say yes and OpenHaze downloads
the new installer, showing its progress in the tray menu, then closes, installs
it silently and starts again on the new version. Nothing is downloaded until
you say yes.

Before it runs the installer, OpenHaze checks that it is the file published
with that release in this repository (`OpenHaze-<version>-Setup.exe`, fully
uploaded, under `https://github.com/jay739/openhaze/releases/download/`) and
that its size and SHA-256 match the release's `SHA256SUMS.txt`. A download
that doesn't match is deleted, never run. If anything goes wrong, OpenHaze says
what happened and offers the release page instead.

A few things to know:

- Updating from inside the app starts with 0.6.0. Older versions open the
  release page, so install 0.6.0 from there once.
- A copy built with `build.bat` always gets the release page, because
  installing would add a second copy instead of updating it.
- The checksum comes from the same release as the installer, so it proves the
  download is complete and unchanged, not that the release itself is genuine.
  OpenHaze isn't code-signed, which is also why SmartScreen warns on first
  install.
- The last installer it downloaded stays in `%TEMP%\OpenHaze-update` until the
  next update replaces it or you uninstall OpenHaze. Delete the folder whenever
  you like.

## Scripts and links

`OpenHaze.exe` takes one command at a time and hands it to the copy in the
tray, which carries it out without opening a window. If OpenHaze isn't
running, the command starts it with the change already made.

| Command                     | What it does                                      |
| --------------------------- | ------------------------------------------------- |
| `OpenHaze.exe on`           | Turns the haze on                                 |
| `OpenHaze.exe off`          | Turns the haze off                                |
| `OpenHaze.exe toggle`       | Turns the haze off if it's on, and on if it's off |
| `OpenHaze.exe intensity 60` | Sets the intensity, a whole number from 0 to 100  |

The intensity is a percentage, so `intensity 1` means 1%. While the dark-mode
values are in effect it sets those, the same as the tray slider. Anything else,
such as `intensity 0.6` or two commands at once, is refused and changes
nothing.

The installer puts OpenHaze in `%LOCALAPPDATA%\Programs\OpenHaze`, which isn't
on the `PATH`, so scripts need the full path. A batch file waits for each
command and finds the result in `%errorlevel%`:

```bat
"%LOCALAPPDATA%\Programs\OpenHaze\OpenHaze.exe" off
if errorlevel 1 echo OpenHaze didn't turn off
```

| Exit code | Meaning                                                       |
| --------- | ------------------------------------------------------------- |
| 0         | Done                                                          |
| 1         | OpenHaze couldn't be started, or is running but didn't answer |
| 2         | The command wasn't understood, so nothing changed             |

When a command fails, OpenHaze writes the reason to the script's error output,
or to the console it was run from.

Typed at a prompt, a command returns before OpenHaze has finished, and the
exit code is lost. In a Command Prompt, use `start /wait "" "<path>" off`
followed by `echo %errorlevel%`. In Windows PowerShell, pipe the command to
`Out-Null`, which makes PowerShell wait and set `$LASTEXITCODE`:

```powershell
& "$env:LOCALAPPDATA\Programs\OpenHaze\OpenHaze.exe" intensity 40 | Out-Null
$LASTEXITCODE
```

The installer also registers the `openhaze://` links the Mac app understands:
`openhaze://on`, `openhaze://off`, `openhaze://toggle` and
`openhaze://intensity?value=60`. Opening one, for example with
`start openhaze://off` in a Command Prompt or `Start-Process openhaze://off` in
PowerShell, does the same as the command, but gives no exit code or message
back. Any web page can offer such a link, so a link can do these four things
and nothing else. Unlike on the Mac, the value is always a percentage:
`value=1` means 1%, and `value=0.6` is refused.

A copy built with `build.bat` takes the commands, but only the installer
registers the links.

## How it works

Per monitor, two borderless, click-through, never-activated layered windows act
as the haze. `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` reports focus changes
instantly (no permissions needed on Windows), and the overlay is slotted into
the z-order **directly beneath the focused window** with
`SetWindowPos(overlay, hWndInsertAfter: foreground, …)`. Everything below the
overlay is hazed; the focused window, its dialogs, and the (topmost) taskbar
stay bright. A 200 ms poll corrects z-order drift, and the two overlays
crossfade on focus changes for a smooth HazeOver-style transition.

A UAC consent prompt (or the lock screen / Ctrl+Alt+Del screen) runs on a
separate, isolated "secure desktop" that OpenHaze can't draw on or even see
into. Rather than reading that as "nothing is focused" and doing nothing,
OpenHaze detects the switch (`OpenInputDesktop` failing is the standard tell)
and dims everything on the interactive desktop until control returns.

## Files

```
NativeMethods.cs    Win32 interop (z-order, WinEvent hook, hotkeys, mouse and keyboard hooks, dark title bar)
OpenHaze.cs         settings, engine (per-monitor planning, crossfade), tray UI, hotkeys, script commands
RemoteCommand.cs    reads commands from scripts and openhaze:// links
SettingsForm.cs     settings window, light and dark
UpdateChecker.cs    finds the newest release on GitHub, downloads and verifies its installer
app.manifest        Per-Monitor-V2 DPI awareness (mixed-DPI dual monitors)
build.bat           compiles with Windows' built-in csc.exe
test.bat            compiles and runs the tests in tests/ the same way
installer.iss       Inno Setup script; CI compiles this into the release Setup.exe
Support/AppIcon.ico app/installer icon (Support/makeicon.py regenerates it)
```

Settings are stored at `%APPDATA%\OpenHaze\settings.txt`.

## Known limitations

- Exclusive-fullscreen games bypass the desktop compositor, so the haze
  neither shows over them nor interferes with them on their own monitor
  (borderless-fullscreen works normally there too). Either kind of fullscreen
  still dims the _other_ monitors correctly, since that only needs the
  window's reported bounds, not compositing.
- Windows of elevated (admin) apps may resist z-order placement; if dimming
  misbehaves around an admin tool, run OpenHaze as administrator too. This is
  separate from the UAC consent prompt itself, which is handled (see above).
- While an elevated (admin) window has focus, Windows keeps key presses from
  OpenHaze, so holding Right Ctrl there doesn't reveal. If you let go of Right
  Ctrl over such a window during a reveal, the haze still comes back.
- The tray menu stays light when Windows is in dark mode; only the Settings
  window follows it (see [Light and dark mode](#light-and-dark-mode)).

## Uninstall

Installed via the Setup.exe: Settings → Apps → OpenHaze → Uninstall (it also
unregisters "start with Windows" and the `openhaze://` links, and removes
downloaded updates for you).

Built yourself via `build.bat`: Tray → Exit, delete the folder, and untick
"Start with Windows" first (or remove the `OpenHaze` value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`). Delete
`%APPDATA%\OpenHaze` if you want the settings gone too.
