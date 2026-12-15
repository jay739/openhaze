// OpenHaze for Windows: dims background windows so the active one stands out.
// Personal-use recreation of HazeOver (hazeover.com). C# 5 / .NET Framework 4.8 /
// WinForms: builds with the csc.exe bundled in every Windows 10/11 install.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using FormsTimer = System.Windows.Forms.Timer;

// Windows shows the title as the file description, which Task Manager and the
// installer's "applications using files" list use as the app's name. build.bat
// generates the version attributes.
[assembly: AssemblyTitle("OpenHaze")]
[assembly: AssemblyProduct("OpenHaze")]
[assembly: AssemblyCompany("Jayakrishna Konda")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Jayakrishna Konda")]

namespace OpenHaze
{
    internal static class Program
    {
        // Exit codes for the script that gave a command.
        private const int Done = 0;
        private const int NotReached = 1;
        private const int NotUnderstood = 2;

        // Put before a command by SendCommand when it starts OpenHaze to carry it out.
        private const string StartSwitch = "/start";
        private const int StartLimitMs = 10 * 1000;

        [STAThread]
        private static int Main(string[] args)
        {
            RemoteCommand command = null;
            if (args.Length > 0)
            {
                bool start = args[0] == StartSwitch;
                try { command = RemoteCommand.Parse(start ? args.Skip(1).ToArray() : args); }
                catch (RemoteCommandException e) { return Fail(NotUnderstood, e.Message); }
                if (!start) return SendCommand(command, args);
            }

            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                bool createdNew;
                using (var mutex = new Mutex(true, "OpenHaze.SingleInstance", out createdNew))
                {
                    if (createdNew)
                    {
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        Application.Run(new TrayContext(command));
                        return Done;
                    }
                }
                if (command == null)
                {
                    MessageBox.Show("OpenHaze is already running (check the tray).",
                        "OpenHaze", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return Done;
                }
                // Another copy is running after all. It may still be starting, with
                // no window to send to yet, or closing, so keep trying both.
                IntPtr window = HotkeyWindow.Find();
                if (window != IntPtr.Zero) return HotkeyWindow.Send(window, command) ? Done : NotReached;
                if (waited.ElapsedMilliseconds > StartLimitMs) return NotReached;
                Thread.Sleep(50);
            }
        }

        // Has the running copy carry out a command, or starts one that does. This
        // process never becomes the tray app itself: a batch file waits for the
        // programs it runs, so it would hang until OpenHaze was closed.
        private static int SendCommand(RemoteCommand command, string[] args)
        {
            IntPtr window = HotkeyWindow.Find();
            if (window != IntPtr.Zero)
                return HotkeyWindow.Send(window, command) ? Done : FailNotReached();

            // Started through the shell so that it doesn't inherit the script's
            // output, which would keep a script that reads it waiting as well.
            var info = new ProcessStartInfo(Application.ExecutablePath,
                                            StartSwitch + " " + string.Join(" ", args));
            info.UseShellExecute = true;
            info.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
            try
            {
                using (Process copy = Process.Start(info))
                {
                    // Wait until the command has been carried out, so that the next
                    // one in a script is applied after it.
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!copy.WaitForExit(50))
                    {
                        uint owner;
                        window = HotkeyWindow.Find();
                        if (window != IntPtr.Zero && Native.GetWindowThreadProcessId(window, out owner) != 0 &&
                            owner == copy.Id)
                            return Done;
                        if (waited.ElapsedMilliseconds > 2 * StartLimitMs) return FailNotReached();
                    }
                    return copy.ExitCode == Done ? Done : FailNotReached();
                }
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                return Fail(NotReached, "OpenHaze isn't running and Windows couldn't start it: " + e.Message);
            }
        }

        private static int FailNotReached()
        {
            return Fail(NotReached, "OpenHaze is running but didn't answer. Choose Exit in its tray menu, " +
                                    "start it again and repeat the command.");
        }

        // A windowed program starts without a console, so the message goes to the
        // script's error output if that is redirected, and otherwise to the console
        // the command was run from. From a link there is neither, and it is lost.
        private static int Fail(int code, string message)
        {
            if (Native.GetStdHandle(Native.STD_ERROR_HANDLE) == IntPtr.Zero)
                Native.AttachConsole(Native.ATTACH_PARENT_PROCESS);
            Console.Error.WriteLine(message);
            return code;
        }
    }

    // ------------------------------------------------------------------ Settings

    internal class HazeSettings
    {
        public bool Enabled;
        public double Intensity;        // 0..1
        public int FadeMs;              // 0 = instant
        public Color HazeColor;
        // Dark-mode counterparts of Intensity and HazeColor, for when SeparateAppearance
        // is on (like the macOS Light/Dark settings).
        public bool SeparateAppearance;
        public double IntensityDark;    // 0..1
        public Color HazeColorDark;
        public int HighlightMode;       // 0 = active window, 1 = all windows of active app
        public int MonitorMode;         // 0 = independent per monitor, 1 = focus one monitor
        public int DesktopMode;         // 0 = reveal when desktop focused, 1 = dim everything
        public uint ToggleMods; public uint ToggleVk;
        public uint IncMods; public uint IncVk;
        public uint DecMods; public uint DecVk;
        public bool CheckForUpdates;    // ask GitHub once a day whether a newer release exists
        public string UpdateNotifiedTag; // newest release the user was already told about
        public int ThemeMode;           // OpenHaze's own windows: 0 = match Windows, 1 = light, 2 = dark
        public bool HoldToReveal;       // holding Right Ctrl on its own fades the haze out (like Fn on the Mac)

        public event Action Changed;
        public void NotifyChanged() { Save(); var h = Changed; if (h != null) h(); }

        public HazeSettings()
        {
            Enabled = true;
            Intensity = 0.35;
            FadeMs = 300;
            HazeColor = Color.Black;
            SeparateAppearance = false;
            IntensityDark = 0.45;
            HazeColorDark = Color.Black;
            HighlightMode = 0;
            MonitorMode = 0;
            DesktopMode = 0;
            ToggleMods = Native.MOD_CONTROL | Native.MOD_ALT; ToggleVk = (uint)Keys.H;
            IncMods = 0; IncVk = 0;
            DecMods = 0; DecVk = 0;
            CheckForUpdates = true;
            UpdateNotifiedTag = "";
            ThemeMode = 0;
            HoldToReveal = true;
        }

        private static string PathFor()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenHaze");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.txt");
        }

        public static HazeSettings Load()
        {
            var s = new HazeSettings();
            try
            {
                if (File.Exists(PathFor()))
                {
                    foreach (var line in File.ReadAllLines(PathFor()))
                    {
                        int eq = line.IndexOf('=');
                        if (eq < 1) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        switch (k)
                        {
                            case "Enabled": s.Enabled = v == "1"; break;
                            case "Intensity": s.Intensity = Clamp01(ParseD(v, 0.35)); break;
                            case "FadeMs": s.FadeMs = Math.Max(0, Math.Min(2000, ParseI(v, 300))); break;
                            case "HazeColor": s.HazeColor = ParseColor(v); break;
                            case "SeparateAppearance": s.SeparateAppearance = v == "1"; break;
                            case "IntensityDark": s.IntensityDark = Clamp01(ParseD(v, 0.45)); break;
                            case "HazeColorDark": s.HazeColorDark = ParseColor(v); break;
                            case "HighlightMode": s.HighlightMode = ParseI(v, 0); break;
                            case "MonitorMode": s.MonitorMode = ParseI(v, 0); break;
                            case "DesktopMode": s.DesktopMode = ParseI(v, 0); break;
                            case "ToggleMods": s.ToggleMods = (uint)ParseI(v, 0); break;
                            case "ToggleVk": s.ToggleVk = (uint)ParseI(v, 0); break;
                            case "IncMods": s.IncMods = (uint)ParseI(v, 0); break;
                            case "IncVk": s.IncVk = (uint)ParseI(v, 0); break;
                            case "DecMods": s.DecMods = (uint)ParseI(v, 0); break;
                            case "DecVk": s.DecVk = (uint)ParseI(v, 0); break;
                            case "CheckForUpdates": s.CheckForUpdates = v == "1"; break;
                            case "UpdateNotifiedTag": s.UpdateNotifiedTag = v; break;
                            case "HoldToReveal": s.HoldToReveal = v == "1"; break;
                            case "ThemeMode": s.ThemeMode = Math.Max(0, Math.Min(2, ParseI(v, 0))); break;
                        }
                    }
                }
            }
            catch { }
            return s;
        }

        // Through SettingsFile, so a save that fails partway, for example because
        // OpenHaze is ended during it, leaves the previous settings in place.
        public void Save()
        {
            try
            {
                var lines = new[]
                {
                    "Enabled=" + (Enabled ? "1" : "0"),
                    "Intensity=" + Intensity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "FadeMs=" + FadeMs,
                    "HazeColor=" + HazeColor.R + "," + HazeColor.G + "," + HazeColor.B,
                    "SeparateAppearance=" + (SeparateAppearance ? "1" : "0"),
                    "IntensityDark=" + IntensityDark.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "HazeColorDark=" + HazeColorDark.R + "," + HazeColorDark.G + "," + HazeColorDark.B,
                    "HighlightMode=" + HighlightMode,
                    "MonitorMode=" + MonitorMode,
                    "DesktopMode=" + DesktopMode,
                    "ToggleMods=" + ToggleMods, "ToggleVk=" + ToggleVk,
                    "IncMods=" + IncMods, "IncVk=" + IncVk,
                    "DecMods=" + DecMods, "DecVk=" + DecVk,
                    "CheckForUpdates=" + (CheckForUpdates ? "1" : "0"),
                    "UpdateNotifiedTag=" + UpdateNotifiedTag,
                    "ThemeMode=" + ThemeMode,
                    "HoldToReveal=" + (HoldToReveal ? "1" : "0"),
                };
                SettingsFile.Write(PathFor(), lines);
            }
            catch { }
        }

        // Runtime only, never saved: whether Windows is in dark mode right now.
        public bool DarkModeActive;

        // The intensity and color in effect right now: the dark-mode ones while
        // Windows is in dark mode and SeparateAppearance is on.
        public bool UsingDarkValues { get { return SeparateAppearance && DarkModeActive; } }
        public double CurrentIntensity { get { return UsingDarkValues ? IntensityDark : Intensity; } }
        public Color CurrentColor { get { return UsingDarkValues ? HazeColorDark : HazeColor; } }

        // Whether OpenHaze's own windows are drawn dark: the Theme choice, or
        // Windows' mode while that is "match Windows". It never affects the haze,
        // whose dark-mode values follow Windows (a dark desktop needs a lighter haze).
        public bool UseDarkTheme { get { return ThemeMode == 0 ? DarkModeActive : ThemeMode == 2; } }

        // Adjusts the intensity in effect right now, so the tray slider, hotkeys and
        // scroll wheel change the dark-mode value while that is the one being used.
        public void SetIntensity(double v)
        {
            if (UsingDarkValues) IntensityDark = Clamp01(v);
            else Intensity = Clamp01(v);
            NotifyChanged();
        }

        // Carries out a command from a script or a link.
        public void Apply(RemoteAction action, int percent)
        {
            if (action == RemoteAction.SetIntensity)
            {
                SetIntensity(percent / 100.0);
                return;
            }
            if (action == RemoteAction.On) Enabled = true;
            else if (action == RemoteAction.Off) Enabled = false;
            else if (action == RemoteAction.Toggle) Enabled = !Enabled;
            NotifyChanged();
        }

        public void SetDarkModeActive(bool dark)
        {
            if (dark == DarkModeActive) return;
            DarkModeActive = dark;
            var h = Changed;
            if (h != null) h();   // redraw with the other values; nothing to save
        }

        // Windows' "default app mode" (Settings > Personalization > Colors). The
        // value is missing on Windows versions without dark mode, which counts as light.
        public static bool IsWindowsInDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
        private static double ParseD(string v, double d)
        {
            double r;
            return double.TryParse(v, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out r) ? r : d;
        }
        private static int ParseI(string v, int d) { int r; return int.TryParse(v, out r) ? r : d; }
        private static Color ParseColor(string v)
        {
            var p = v.Split(',');
            if (p.Length == 3)
            {
                int r, g, b;
                if (int.TryParse(p[0], out r) && int.TryParse(p[1], out g) && int.TryParse(p[2], out b))
                    return Color.FromArgb(r & 255, g & 255, b & 255);
            }
            return Color.Black;
        }
    }

    // ------------------------------------------------------------------ Overlay

    internal class OverlayForm : Form
    {
        public double TargetOpacity;
        public bool HideWhenFadedOut;
        public bool Placed;   // currently participating in the z-order

        public OverlayForm(Rectangle bounds, Color color)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            BackColor = color;
            Opacity = 0;
            TargetOpacity = 0;
            Text = "OpenHaze overlay";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT |
                              Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void PlaceBelow(IntPtr anchor)
        {
            Native.SetWindowPos(Handle, anchor, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            Placed = true;
        }

        public void PlaceTopOfNormalBand()
        {
            Native.SetWindowPos(Handle, Native.HWND_TOP, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            Placed = true;
        }

        public void Unplace()
        {
            Native.ShowWindow(Handle, Native.SW_HIDE);
            Placed = false;
        }
    }

    // ------------------------------------------------------------------ Engine

    internal enum PlanKind { Hidden, FullDim, Below }

    internal struct Plan
    {
        public PlanKind Kind;
        public IntPtr Anchor;
        public static Plan Hidden() { return new Plan { Kind = PlanKind.Hidden }; }
        public static Plan FullDim() { return new Plan { Kind = PlanKind.FullDim }; }
        public static Plan Below(IntPtr a) { return new Plan { Kind = PlanKind.Below, Anchor = a }; }
        public bool SameAs(Plan other) { return Kind == other.Kind && Anchor == other.Anchor; }
    }

    internal class MonitorState
    {
        public Screen Screen;
        public OverlayForm A;
        public OverlayForm B;
        public bool ActiveIsA = true;
        public Plan Current = Plan.Hidden();
        public OverlayForm Active { get { return ActiveIsA ? A : B; } }
        public OverlayForm Spare { get { return ActiveIsA ? B : A; } }
        public void Swap() { ActiveIsA = !ActiveIsA; }
    }

    internal class WinInfo
    {
        public IntPtr Hwnd;
        public uint Pid;
        public string Device;   // Screen.DeviceName the window's center falls on
        public int ZIndex;
    }

    // Decides when holding Right Ctrl reveals all windows: only once it has been
    // held on its own for HoldMs. Any other key or a mouse button during the hold
    // cancels the reveal until Right Ctrl is released, so shortcuts like Ctrl+C
    // or Ctrl+click never flash the haze. Only the rules live here; TrayContext
    // feeds it from its keyboard and mouse hooks and owns the timer.
    internal class RevealKeyTracker
    {
        public const int HoldMs = 250;
        private readonly Action<bool> setRevealed;
        private bool down, spoiled, revealed;

        public RevealKeyTracker(Action<bool> setRevealed) { this.setRevealed = setRevealed; }

        public bool Down { get { return down; } }
        public bool Revealed { get { return revealed; } }

        // True when a new hold starts, so the caller can start timing it.
        public bool KeyDown(uint vk)
        {
            if (vk != (uint)Native.VK_RCONTROL) { OtherInput(); return false; }
            if (down) return false;   // auto-repeat while held
            down = true;
            spoiled = false;
            return true;
        }

        public void KeyUp(uint vk)
        {
            if (vk == (uint)Native.VK_RCONTROL) Release();
        }

        // Another key or a mouse button while Right Ctrl is held.
        public void OtherInput()
        {
            if (!down) return;
            spoiled = true;
            Set(false);
        }

        // Right Ctrl has now been held for HoldMs.
        public void HoldElapsed()
        {
            if (down && !spoiled) Set(true);
        }

        // Right Ctrl is up, whether a key-up arrived or the key was found up.
        public void Release()
        {
            down = false;
            spoiled = false;
            Set(false);
        }

        private void Set(bool on)
        {
            if (on == revealed) return;
            revealed = on;
            setRevealed(on);
        }
    }

    internal class HazeEngine : IDisposable
    {
        private readonly HazeSettings settings;
        private readonly List<MonitorState> monitors = new List<MonitorState>();
        private readonly HashSet<IntPtr> overlayHandles = new HashSet<IntPtr>();
        private readonly FormsTimer pollTimer = new FormsTimer();
        private readonly FormsTimer fadeTimer = new FormsTimer();
        private Native.WinEventDelegate winEventProc;  // kept referenced so GC can't collect it
        private readonly List<IntPtr> eventHooks = new List<IntPtr>();
        private uint ownPid;

        // While revealed (the reveal key is held) every monitor shows no haze.
        // A change of reveal state fades quickly whatever the Fade setting says,
        // so the haze gets out of the way at once and comes back promptly.
        private bool revealed;
        private bool quickFade;
        private const int QuickFadeMs = 90;

        public HazeEngine(HazeSettings settings)
        {
            this.settings = settings;
            ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

            RebuildMonitors();

            winEventProc = OnWinEvent;
            eventHooks.Add(Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, winEventProc, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS));
            eventHooks.Add(Native.SetWinEventHook(Native.EVENT_SYSTEM_MINIMIZESTART, Native.EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero, winEventProc, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS));

            pollTimer.Interval = 200;   // safety net: z-order drift, missed events
            pollTimer.Tick += delegate { Recompute(); };
            pollTimer.Start();

            fadeTimer.Interval = 15;    // ~66 fps opacity animation
            fadeTimer.Tick += delegate { StepFades(); };
            fadeTimer.Start();

            settings.Changed += Recompute;
            SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
            Recompute();
        }

        private void OnDisplaysChanged(object sender, EventArgs e)
        {
            RebuildMonitors();
            Recompute();
        }

        private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject,
            int idChild, uint thread, uint time)
        {
            if (idObject != 0) return;   // OBJID_WINDOW only
            Recompute();
        }

        public void SetRevealed(bool on)
        {
            if (on == revealed) return;
            revealed = on;
            quickFade = true;
            Recompute();
        }

        public void RebuildMonitors()
        {
            foreach (var m in monitors)
            {
                m.A.Close(); m.A.Dispose();
                m.B.Close(); m.B.Dispose();
            }
            monitors.Clear();
            overlayHandles.Clear();

            foreach (var screen in Screen.AllScreens)
            {
                var state = new MonitorState { Screen = screen };
                state.A = new OverlayForm(screen.Bounds, settings.CurrentColor);
                state.B = new OverlayForm(screen.Bounds, settings.CurrentColor);
                // Create handles up front (never activated, initially hidden)
                state.A.Show(); state.A.Unplace();
                state.B.Show(); state.B.Unplace();
                overlayHandles.Add(state.A.Handle);
                overlayHandles.Add(state.B.Handle);
                monitors.Add(state);
            }
        }

        // ---- planning ----

        public void Recompute()
        {
            List<WinInfo> candidates;
            Dictionary<IntPtr, int> zIndex;
            Snapshot(out candidates, out zIndex);

            // A UAC consent prompt (or the lock screen / Ctrl+Alt+Del screen) has
            // switched to the secure desktop. We can't draw on it, so the closest
            // equivalent to "only that prompt stays lit" is to full-dim everything
            // on ours, regardless of DesktopMode. Previously this read as "desktop
            // focused" and suppressed dimming entirely instead.
            if (settings.Enabled && Native.IsSecureDesktopActive())
            {
                foreach (var state in monitors) Apply(Plan.FullDim(), state, zIndex);
                return;
            }

            IntPtr fg = Native.GetForegroundWindow();
            bool desktopFocused = false;

            if (fg == IntPtr.Zero || !Native.IsWindow(fg) || !Native.IsWindowVisible(fg) || Native.IsCloaked(fg))
            {
                desktopFocused = true;
            }
            else
            {
                string cls = Native.ClassNameOf(fg);
                if (cls == "Progman" || cls == "WorkerW") desktopFocused = true;
            }

            // If our own tray menu/popup is foreground (not a real window like the
            // settings form), keep highlighting the top real window instead.
            if (!desktopFocused && fg != IntPtr.Zero)
            {
                uint fgPid; Native.GetWindowThreadProcessId(fg, out fgPid);
                if (fgPid == ownPid)
                {
                    IntPtr fgCopy = fg;
                    bool isRealWindow = candidates.Any(delegate(WinInfo w) { return w.Hwnd == fgCopy; });
                    if (!isRealWindow)
                    {
                        if (candidates.Count > 0) fg = candidates[0].Hwnd;
                        else desktopFocused = true;
                    }
                }
            }

            foreach (var state in monitors)
            {
                Plan plan = ComputePlan(state, fg, desktopFocused, candidates);
                Apply(plan, state, zIndex);
            }
        }

        private Plan ComputePlan(MonitorState state, IntPtr fg, bool desktopFocused, List<WinInfo> candidates)
        {
            if (!settings.Enabled || (revealed && settings.HoldToReveal)) return Plan.Hidden();

            if (desktopFocused)
                return settings.DesktopMode == 1 ? Plan.FullDim() : Plan.Hidden();

            string device = state.Screen.DeviceName;
            Screen fgScreen = Screen.FromHandle(fg);
            string fgDevice = fgScreen.DeviceName;
            bool isFgMonitor = fgDevice == device;
            var onThis = candidates.Where(delegate(WinInfo w) { return w.Device == device; }).ToList();

            // A fullscreen window (covering its whole monitor, taskbar included,
            // not just maximized, which stops at the work area) is treated like
            // "focus one monitor" regardless of MonitorMode: a movie or game on
            // one screen should dim the others even in independent-focus mode.
            bool fgIsFullscreen = IsFullscreenOnMonitor(fg, fgScreen);

            if (settings.MonitorMode == 1 || fgIsFullscreen)   // focus one monitor, dim the rest
            {
                if (!isFgMonitor) return Plan.FullDim();
                return AnchorPlan(fg, onThis);
            }

            // independent focus per monitor
            if (isFgMonitor) return AnchorPlan(fg, onThis);
            if (onThis.Count > 0) return AnchorPlan(onThis[0].Hwnd, onThis);
            return Plan.Hidden();   // empty monitor: nothing to dim
        }

        /// True if hwnd's window rect covers screen's full bounds (taskbar
        /// included). A plain maximized window stops at the work area, which
        /// excludes the taskbar, so this only matches genuine fullscreen content
        /// (borderless or exclusive), the case the "Known limitations" section
        /// of the README used to say never dimmed other monitors at all.
        private static bool IsFullscreenOnMonitor(IntPtr hwnd, Screen screen)
        {
            Native.RECT r;
            if (!Native.GetWindowRect(hwnd, out r)) return false;
            Rectangle b = screen.Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        private Plan AnchorPlan(IntPtr highlight, List<WinInfo> onThisMonitor)
        {
            if (settings.HighlightMode == 1)   // all windows of the app
            {
                uint pid; Native.GetWindowThreadProcessId(highlight, out pid);
                var same = onThisMonitor.Where(delegate(WinInfo w) { return w.Pid == pid; }).ToList();
                if (same.Count > 0) return Plan.Below(same[same.Count - 1].Hwnd);  // bottom-most
            }
            return Plan.Below(highlight);
        }

        /// Snapshot the top-level z-order (top to bottom), filtered to windows a
        /// user would consider "real", roughly the same set Alt-Tab shows.
        private void Snapshot(out List<WinInfo> candidates, out Dictionary<IntPtr, int> zIndex)
        {
            candidates = new List<WinInfo>();
            zIndex = new Dictionary<IntPtr, int>();
            int index = 0;

            for (IntPtr h = Native.GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = Native.GetWindow(h, Native.GW_HWNDNEXT))
            {
                index++;
                zIndex[h] = index;

                if (overlayHandles.Contains(h)) continue;
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsCloaked(h)) continue;

                int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0) continue;
                if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) continue;

                Native.RECT r;
                if (!Native.GetWindowRect(h, out r)) continue;
                if (r.Right - r.Left < 40 || r.Bottom - r.Top < 40) continue;

                string cls = Native.ClassNameOf(h);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" ||
                    cls == "Shell_SecondaryTrayWnd" || cls == "NotifyIconOverflowWindow") continue;

                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                candidates.Add(new WinInfo
                {
                    Hwnd = h,
                    Pid = pid,
                    Device = Screen.FromHandle(h).DeviceName,
                    ZIndex = index,
                });
            }
        }

        // ---- applying ----

        private void Apply(Plan plan, MonitorState state, Dictionary<IntPtr, int> zIndex)
        {
            if (state.A.BackColor != settings.CurrentColor)
            {
                state.A.BackColor = settings.CurrentColor;
                state.B.BackColor = settings.CurrentColor;
            }

            double intensity = settings.CurrentIntensity;

            if (plan.SameAs(state.Current))
            {
                // Drift: if the overlay ended up above its anchor, tuck it back under.
                if (plan.Kind == PlanKind.Below)
                {
                    int anchorZ, overlayZ;
                    if (zIndex.TryGetValue(plan.Anchor, out anchorZ) &&
                        zIndex.TryGetValue(state.Active.Handle, out overlayZ) &&
                        overlayZ < anchorZ)
                    {
                        state.Active.PlaceBelow(plan.Anchor);
                    }
                }
                // Track live intensity scrubbing.
                if (plan.Kind != PlanKind.Hidden)
                    state.Active.TargetOpacity = intensity;
                return;
            }

            state.Current = plan;

            switch (plan.Kind)
            {
                case PlanKind.Hidden:
                    state.Active.TargetOpacity = 0;
                    state.Active.HideWhenFadedOut = true;
                    break;

                case PlanKind.FullDim:
                case PlanKind.Below:
                    var incoming = state.Spare;
                    var outgoing = state.Active;
                    incoming.Opacity = 0;
                    incoming.HideWhenFadedOut = false;
                    if (plan.Kind == PlanKind.Below) incoming.PlaceBelow(plan.Anchor);
                    else incoming.PlaceTopOfNormalBand();
                    state.Swap();
                    incoming.TargetOpacity = intensity;
                    outgoing.TargetOpacity = 0;
                    outgoing.HideWhenFadedOut = true;
                    break;
            }

            if (settings.FadeMs == 0) StepFades();   // apply instantly
        }

        private void StepFades()
        {
            int fadeMs = quickFade ? Math.Min(settings.FadeMs, QuickFadeMs) : settings.FadeMs;
            double step = fadeMs <= 0 ? 1.0 : (double)fadeTimer.Interval / fadeMs;
            bool settled = true;
            foreach (var state in monitors)
            {
                settled &= StepForm(state.A, step);
                settled &= StepForm(state.B, step);
            }
            if (settled) quickFade = false;   // back to the normal Fade speed
        }

        // Moves one overlay a step toward its target opacity; true once it is there.
        private static bool StepForm(OverlayForm f, double step)
        {
            double current = f.Opacity;
            double target = f.TargetOpacity;
            if (Math.Abs(current - target) < 0.004)
            {
                if (current != target) f.Opacity = target;
                if (target == 0 && f.HideWhenFadedOut && f.Placed) f.Unplace();
                return true;
            }
            double next = current < target ? Math.Min(target, current + step) : Math.Max(target, current - step);
            f.Opacity = next;
            if (next == 0 && f.HideWhenFadedOut && f.Placed) f.Unplace();
            return false;
        }

        public void Dispose()
        {
            foreach (var h in eventHooks) Native.UnhookWinEvent(h);
            pollTimer.Stop(); fadeTimer.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
            foreach (var m in monitors) { m.A.Close(); m.B.Close(); }
        }
    }

    // ------------------------------------------------------------------ Tray

    internal class TrayContext : ApplicationContext
    {
        private readonly HazeSettings settings;
        private readonly HazeEngine engine;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private ToolStripMenuItem toggleItem;
        private TrackBar slider;
        private ToolStripLabel percentLabel;
        private SettingsForm settingsForm;
        private readonly HotkeyWindow hotkeys;
        private IntPtr mouseHook = IntPtr.Zero;
        private Native.LowLevelMouseProc mouseProc;   // kept referenced for GC
        private IntPtr keyHook = IntPtr.Zero;
        private Native.LowLevelMouseProc keyProc;     // kept referenced for GC
        private RevealKeyTracker reveal;
        private readonly FormsTimer revealTimer = new FormsTimer();
        private int holdStarted;                      // Environment.TickCount when Right Ctrl went down
        private readonly SynchronizationContext ui;
        private ToolStripMenuItem updateItem;
        private ToolStripSeparator updateSeparator;
        private readonly FormsTimer updateTimer;
        private ReleaseInfo availableRelease;         // the newer release a check found, or null
        private bool updateCheckRunning;
        private bool updateDownloading;

        private const int FirstUpdateCheckMs = 10 * 1000;
        private const int UpdateCheckIntervalMs = 24 * 60 * 60 * 1000;

        // command is what a script or a link started OpenHaze for, or null. It is
        // applied before anything is drawn, so "off" never shows the haze first.
        public TrayContext(RemoteCommand command)
        {
            settings = HazeSettings.Load();
            settings.DarkModeActive = HazeSettings.IsWindowsInDarkMode();
            if (command != null) settings.Apply(command.Action, command.Percent);
            engine = new HazeEngine(settings);
            // Overlay Forms exist by now, so WinForms has installed its context.
            ui = SynchronizationContext.Current ?? new SynchronizationContext();

            menu = BuildMenu();
            tray = new NotifyIcon();
            RefreshTrayIcon();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseUp += OnTrayMouseUp;
            tray.DoubleClick += delegate { ToggleEnabled(); };
            tray.BalloonTipClicked += delegate { OfferUpdate(); };

            // Ask GitHub for a newer release shortly after startup, then daily.
            updateTimer = new FormsTimer();
            updateTimer.Interval = FirstUpdateCheckMs;
            updateTimer.Tick += delegate
            {
                updateTimer.Interval = UpdateCheckIntervalMs;
                if (settings.CheckForUpdates && !UpdateChecker.IsDevelopmentBuild(Application.ProductVersion))
                    CheckForUpdates(false);
            };
            updateTimer.Start();

            hotkeys = new HotkeyWindow(OnHotkey, OnCommand, ExitThread);
            ReRegisterHotkeys();

            settings.Changed += OnSettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            mouseProc = MouseHookProc;
            mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc,
                Native.GetModuleHandle(null), 0);

            reveal = new RevealKeyTracker(delegate(bool on) { engine.SetRevealed(on); });
            revealTimer.Interval = 50;
            revealTimer.Tick += OnRevealTimer;
            keyProc = KeyboardHookProc;
            UpdateKeyHook();

            Application.ApplicationExit += delegate { Cleanup(); };
        }

        private ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();

            // Hidden until a check finds a newer release.
            updateItem = new ToolStripMenuItem();
            updateItem.Font = new Font(updateItem.Font, FontStyle.Bold);
            updateItem.Visible = false;
            updateItem.Click += delegate { OfferUpdate(); };
            m.Items.Add(updateItem);
            updateSeparator = new ToolStripSeparator();
            updateSeparator.Visible = false;
            m.Items.Add(updateSeparator);

            toggleItem = new ToolStripMenuItem("Dim background windows");
            toggleItem.Checked = settings.Enabled;
            toggleItem.Click += delegate { ToggleEnabled(); };
            m.Items.Add(toggleItem);
            m.Items.Add(new ToolStripSeparator());

            var header = new ToolStripLabel("Intensity");
            header.ForeColor = SystemColors.GrayText;
            m.Items.Add(header);

            slider = new TrackBar();
            slider.Minimum = 0; slider.Maximum = 100;
            slider.TickStyle = TickStyle.None;
            slider.Width = 180;
            slider.Value = (int)Math.Round(settings.CurrentIntensity * 100);
            slider.ValueChanged += delegate
            {
                settings.SetIntensity(slider.Value / 100.0);
            };
            var host = new ToolStripControlHost(slider);
            host.AutoSize = false;
            host.Width = 190;
            m.Items.Add(host);

            percentLabel = new ToolStripLabel(PercentText());
            percentLabel.ForeColor = SystemColors.GrayText;
            m.Items.Add(percentLabel);

            m.Items.Add(new ToolStripSeparator());

            var settingsItem = new ToolStripMenuItem("Settings…");
            settingsItem.Click += delegate { ShowSettings(); };
            m.Items.Add(settingsItem);

            var checkItem = new ToolStripMenuItem("Check for updates…");
            checkItem.Click += delegate { CheckForUpdates(true); };
            m.Items.Add(checkItem);

            var about = new ToolStripMenuItem("About OpenHaze");
            about.Click += delegate
            {
                MessageBox.Show(
                    "OpenHaze for Windows " + Application.ProductVersion + "\n\n" +
                    "Dims background windows so you can focus on the one that matters.\n\n" +
                    "A personal, open-source recreation of HazeOver (hazeover.com).\n" +
                    "If you love the idea, support the original on the Mac.\n\n" +
                    "Tray: double-click toggles, scroll wheel adjusts intensity.",
                    "About OpenHaze", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            m.Items.Add(about);

            m.Items.Add(new ToolStripSeparator());
            var exit = new ToolStripMenuItem("Exit");
            exit.Click += delegate { ExitThread(); };
            m.Items.Add(exit);

            m.Opening += delegate
            {
                toggleItem.Checked = settings.Enabled;
                int v = (int)Math.Round(settings.CurrentIntensity * 100);
                if (slider.Value != v) slider.Value = v;
                percentLabel.Text = PercentText();
            };
            return m;
        }

        private string PercentText()
        {
            return string.Format("{0}%", (int)Math.Round(settings.CurrentIntensity * 100));
        }

        private void OnTrayMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                // NotifyIcon only auto-shows the menu on right-click; mirror it for left.
                var mi = typeof(NotifyIcon).GetMethod("ShowContextMenu",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(tray, null);
                else menu.Show(Cursor.Position);
            }
        }

        private void ToggleEnabled()
        {
            settings.Enabled = !settings.Enabled;
            settings.NotifyChanged();
        }

        // Draws the icon for the haze being on or off, with a dot while an update
        // is waiting, so a missed notice still leaves a sign in the tray. Keep the
        // tooltip under 64 characters: NotifyIcon throws on anything longer.
        private void RefreshTrayIcon()
        {
            bool waiting = availableRelease != null;
            tray.Icon = TrayIconRenderer.Make(settings.Enabled, waiting);
            tray.Text = waiting ? "OpenHaze: an update is waiting in the menu"
                                : "OpenHaze: double-click to toggle, scroll to adjust";
        }

        private void OnSettingsChanged()
        {
            RefreshTrayIcon();
            if (percentLabel != null) percentLabel.Text = PercentText();
            UpdateKeyHook();
        }

        // Switching Windows between light and dark mode arrives as a preference
        // change. Re-reading the mode is cheap, and only a real flip redraws.
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            settings.SetDarkModeActive(HazeSettings.IsWindowsInDarkMode());
        }

        private void ShowSettings()
        {
            if (settingsForm == null || settingsForm.IsDisposed)
                settingsForm = new SettingsForm(settings, ReRegisterHotkeys);
            settingsForm.Show();
            settingsForm.Activate();
        }

        // ---- updates ----

        private void CheckForUpdates(bool userAsked)
        {
            if (updateDownloading)
            {
                if (userAsked)
                    MessageBox.Show("OpenHaze is already downloading an update. It will close and update " +
                        "itself when the download finishes.", "OpenHaze", MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                return;
            }
            if (updateCheckRunning) return;
            updateCheckRunning = true;
            string current = Application.ProductVersion;
            ThreadPool.QueueUserWorkItem(delegate
            {
                ReleaseInfo latest = null;
                UpdateCheckException failure = null;
                try { latest = UpdateChecker.FetchLatest(current); }
                catch (UpdateCheckException e) { failure = e; }
                ui.Post(delegate { OnUpdateCheckFinished(current, latest, failure, userAsked); }, null);
            });
        }

        private void OnUpdateCheckFinished(string current, ReleaseInfo latest, UpdateCheckException failure,
                                           bool userAsked)
        {
            updateCheckRunning = false;
            if (failure != null)
            {
                // Automatic checks fail quietly; the next one runs tomorrow.
                if (userAsked)
                    MessageBox.Show(failure.Message, "OpenHaze", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool newer = UpdateChecker.IsNewer(latest.Tag, current);
            availableRelease = newer ? latest : null;
            updateItem.Visible = newer;
            updateSeparator.Visible = newer;
            RefreshTrayIcon();
            if (!newer)
            {
                if (userAsked)
                    MessageBox.Show(string.Format("You're up to date. OpenHaze {0} is the newest version.", current),
                        "OpenHaze", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            updateItem.Text = string.Format("Update available: {0}…", latest.Tag);
            if (userAsked)
                OfferUpdate();
            else if (settings.UpdateNotifiedTag != latest.Tag)
            {
                // Announce each release once; the menu item stays until the user updates.
                settings.UpdateNotifiedTag = latest.Tag;
                settings.Save();
                tray.ShowBalloonTip(10000, string.Format("OpenHaze {0} is available", latest.Tag),
                    CanUpdateInPlace(latest)
                        ? "Click here, or use the tray menu, to install it."
                        : "Click here, or use the tray menu, to open the download page.",
                    ToolTipIcon.Info);
            }
        }

        // Asks whether to install the newer release now. A copy that can't update
        // itself (see CanUpdateInPlace) is offered the release page instead.
        private void OfferUpdate()
        {
            ReleaseInfo release = availableRelease;
            if (updateDownloading) return;
            if (release == null)
            {
                OpenUpdatePage();
                return;
            }
            string current = Application.ProductVersion;
            if (CanUpdateInPlace(release))
            {
                var answer = MessageBox.Show(string.Format(
                    "OpenHaze {0} is available. You have {1}.\n\n" +
                    "Install it now? OpenHaze will download it, close, update and start again.",
                    release.Tag, current), "OpenHaze", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes) DownloadAndInstall(release);
            }
            else
            {
                var answer = MessageBox.Show(string.Format(
                    "OpenHaze {0} is available. You have {1}.\n\nOpen the download page?",
                    release.Tag, current), "OpenHaze", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes) OpenUpdatePage();
            }
        }

        // An update can be installed from here only when the release has an
        // installer OpenHaze will download and this exe is the installed copy.
        private static bool CanUpdateInPlace(ReleaseInfo release)
        {
            return release.CanInstall && IsInstalledCopy(Application.ExecutablePath);
        }

        // Must match AppId in installer.iss; Inno Setup records a per-user
        // install under this key, including the folder it installed to.
        private const string UninstallKey =
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{CC44C3A5-153D-496D-AD3F-B81B247C68DD}_is1";

        // True when exePath is in the folder the installer put OpenHaze in, so the
        // next installer replaces it. A copy built with build.bat and run from
        // its own folder is not, and installing would only add a second copy.
        private static bool IsInstalledCopy(string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey))
                {
                    string location = key == null ? null : key.GetValue("InstallLocation") as string;
                    if (string.IsNullOrEmpty(location)) return false;
                    string installed = Path.GetFullPath(location).TrimEnd('\\');
                    string running = Path.GetDirectoryName(Path.GetFullPath(exePath));
                    return string.Equals(installed, running, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
            catch (ArgumentException) { return false; }      // a malformed path in the registry
            catch (NotSupportedException) { return false; }
        }

        // Downloads the installer off the UI thread, showing progress on the menu
        // item, then runs it. Any failure explains itself and offers the release page.
        private void DownloadAndInstall(ReleaseInfo release)
        {
            if (updateDownloading) return;
            updateDownloading = true;
            updateItem.Enabled = false;
            updateItem.Text = string.Format("Downloading {0}…", release.Tag);
            tray.ShowBalloonTip(5000, string.Format("Downloading OpenHaze {0}", release.Tag),
                "OpenHaze will close, update and start again when the download finishes.", ToolTipIcon.Info);
            string current = Application.ProductVersion;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string installer = null;
                UpdateDownloadException failure = null;
                try
                {
                    installer = UpdateChecker.DownloadInstaller(release, current, delegate(int percent)
                    {
                        ui.Post(delegate
                        {
                            if (updateDownloading)
                                updateItem.Text = string.Format("Downloading {0}… {1}%", release.Tag, percent);
                        }, null);
                    });
                }
                catch (UpdateDownloadException e) { failure = e; }
                ui.Post(delegate { OnDownloadFinished(release, installer, failure); }, null);
            });
        }

        private void OnDownloadFinished(ReleaseInfo release, string installer, UpdateDownloadException failure)
        {
            updateDownloading = false;
            updateItem.Enabled = true;
            updateItem.Text = string.Format("Update available: {0}…", release.Tag);
            if (failure != null)
            {
                OfferReleasePage(failure.Message);
                return;
            }
            RunInstaller(installer);
        }

        // Starts the downloaded installer and closes OpenHaze so Setup can replace
        // it. /SILENT shows only Setup's progress window; any error Setup hits
        // still appears, because message boxes are not suppressed. It goes
        // through the shell so Setup inherits none of OpenHaze's handles, which
        // could otherwise keep the single-instance mutex alive past this exit.
        private void RunInstaller(string installer)
        {
            try
            {
                var start = new System.Diagnostics.ProcessStartInfo(installer, "/SILENT /NORESTART");
                start.UseShellExecute = true;
                System.Diagnostics.Process.Start(start);
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                OfferReleasePage(string.Format("Windows couldn't start the downloaded installer ({0}). You can " +
                    "run it yourself from {1}, or download it again from the release page.", e.Message, installer));
                return;
            }
            ExitThread();
        }

        private void OfferReleasePage(string message)
        {
            var answer = MessageBox.Show(message + "\n\nOpen the download page?", "OpenHaze",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes) OpenUpdatePage();
        }

        private void OpenUpdatePage()
        {
            string url = availableRelease != null ? availableRelease.PageUrl : UpdateChecker.ReleasesPage;
            try { System.Diagnostics.Process.Start(url); }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show("Windows couldn't open your web browser. The download page is:\n\n" + url,
                    "OpenHaze", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ---- hotkeys ----

        private void ReRegisterHotkeys()
        {
            hotkeys.UnregisterAll();
            if (settings.ToggleVk != 0) hotkeys.Register(1, settings.ToggleMods, settings.ToggleVk);
            if (settings.IncVk != 0) hotkeys.Register(2, settings.IncMods, settings.IncVk);
            if (settings.DecVk != 0) hotkeys.Register(3, settings.DecMods, settings.DecVk);
        }

        private void OnHotkey(int id)
        {
            if (id == 1) ToggleEnabled();
            else if (id == 2) settings.SetIntensity(settings.CurrentIntensity + 0.10);
            else if (id == 3) settings.SetIntensity(settings.CurrentIntensity - 0.10);
        }

        // Posted, so that it runs on its own from the message loop and never in the
        // middle of something else, such as a redraw.
        private void OnCommand(RemoteAction action, int percent)
        {
            ui.Post(delegate { settings.Apply(action, percent); }, null);
        }

        // ---- scroll over the tray icon adjusts intensity ----

        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // A click or scroll while Right Ctrl is held is Ctrl+click or zoom, not a reveal.
            int msg = (int)wParam;
            if (nCode >= 0 && reveal != null && reveal.Down &&
                (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN || msg == Native.WM_MBUTTONDOWN ||
                 msg == Native.WM_XBUTTONDOWN || msg == Native.WM_MOUSEWHEEL))
            {
                ui.Post(delegate { reveal.OtherInput(); }, null);
            }
            if (nCode >= 0 && wParam == (IntPtr)Native.WM_MOUSEWHEEL)
            {
                var data = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                Native.RECT rect;
                if (TryGetTrayIconRect(out rect) &&
                    data.pt.X >= rect.Left && data.pt.X <= rect.Right &&
                    data.pt.Y >= rect.Top && data.pt.Y <= rect.Bottom)
                {
                    short delta = (short)((data.mouseData >> 16) & 0xFFFF);
                    double change = (delta / 120.0) * 0.05;   // 5% per notch
                    // Hop to the UI thread; the hook must return fast.
                    ui.Post(delegate { settings.SetIntensity(settings.CurrentIntensity + change); }, null);
                    return (IntPtr)1;   // swallow
                }
            }
            return Native.CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        // ---- hold Right Ctrl to reveal ----

        // The keyboard hook exists only while hold-to-reveal is on.
        private void UpdateKeyHook()
        {
            if (settings.HoldToReveal && keyHook == IntPtr.Zero)
            {
                keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, keyProc, Native.GetModuleHandle(null), 0);
            }
            else if (!settings.HoldToReveal && keyHook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(keyHook);
                keyHook = IntPtr.Zero;
                revealTimer.Stop();
                reveal.Release();
            }
        }

        // Never swallows a key: it only watches, and posts to the UI thread
        // because a low-level hook has to return quickly.
        private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = (int)wParam;
                var data = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                uint vk = data.vkCode;
                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                    ui.Post(delegate { if (reveal.KeyDown(vk)) StartHold(); }, null);
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                    ui.Post(delegate { reveal.KeyUp(vk); }, null);
            }
            return Native.CallNextHookEx(keyHook, nCode, wParam, lParam);
        }

        private void StartHold()
        {
            holdStarted = Environment.TickCount;
            revealTimer.Start();
        }

        // Runs every 50 ms while Right Ctrl is held: reveals once it has been held
        // for HoldMs, and ends the hold if the key turns out to be up. Windows hides
        // key presses over an admin window from this hook, so without that check a
        // missed key-up could leave everything revealed.
        private void OnRevealTimer(object sender, EventArgs e)
        {
            if (!reveal.Down) { revealTimer.Stop(); return; }
            if (!Native.IsKeyDown(Native.VK_RCONTROL)) { revealTimer.Stop(); reveal.Release(); return; }
            if (unchecked(Environment.TickCount - holdStarted) >= RevealKeyTracker.HoldMs) reveal.HoldElapsed();
        }

        private bool TryGetTrayIconRect(out Native.RECT rect)
        {
            rect = new Native.RECT();
            try
            {
                var windowField = typeof(NotifyIcon).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic);
                var idField = typeof(NotifyIcon).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic);
                if (windowField == null || idField == null) return false;
                var nativeWindow = (NativeWindow)windowField.GetValue(tray);
                uint id = Convert.ToUInt32(idField.GetValue(tray));
                var ident = new Native.NOTIFYICONIDENTIFIER
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(Native.NOTIFYICONIDENTIFIER)),
                    hWnd = nativeWindow.Handle,
                    uID = id,
                };
                return Native.Shell_NotifyIconGetRect(ref ident, out rect) == 0;
            }
            catch { return false; }
        }

        private void Cleanup()
        {
            if (mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
            if (keyHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(keyHook); keyHook = IntPtr.Zero; }
            revealTimer.Stop();
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            updateTimer.Stop();
            hotkeys.UnregisterAll();
            tray.Visible = false;
            tray.Dispose();
            engine.Dispose();
        }

        protected override void ExitThreadCore()
        {
            Cleanup();
            base.ExitThreadCore();
        }
    }

    // Hidden window that owns the RegisterHotKey registrations, takes commands
    // from other copies of OpenHaze.exe and answers Windows' request to close. It
    // must stay a top-level window (not message-only): logoff and Restart Manager,
    // which the installer uses to close a running OpenHaze, only ask top-level
    // windows.
    internal class HotkeyWindow : NativeWindow
    {
        // How another copy finds this window, and the message it sends: the action
        // in wParam and the percentage in lParam, answered with 1.
        private const string Title = "OpenHaze.Commands";
        private static readonly int CommandMessage = (int)Native.RegisterWindowMessage("OpenHaze.Command");

        private readonly Action<int> onHotkey;
        private readonly Action<RemoteAction, int> onCommand;
        private readonly Action onEndSession;
        private readonly List<int> registered = new List<int>();

        public HotkeyWindow(Action<int> onHotkey, Action<RemoteAction, int> onCommand, Action onEndSession)
        {
            this.onHotkey = onHotkey;
            this.onCommand = onCommand;
            this.onEndSession = onEndSession;
            CreateHandle(new CreateParams { Caption = Title });
            // Otherwise an OpenHaze running as administrator gets no commands from
            // scripts that aren't.
            Native.ChangeWindowMessageFilterEx(Handle, (uint)CommandMessage, Native.MSGFLT_ALLOW, IntPtr.Zero);
        }

        // The running copy's window, or zero when no copy is ready for commands.
        public static IntPtr Find()
        {
            return Native.FindWindow(null, Title);
        }

        // Returns whether the copy that owns window took the command.
        public static bool Send(IntPtr window, RemoteCommand command)
        {
            IntPtr answer;
            return Native.SendMessageTimeout(window, (uint)CommandMessage, (IntPtr)(int)command.Action,
                       (IntPtr)command.Percent, Native.SMTO_ABORTIFHUNG, 5000, out answer) != IntPtr.Zero &&
                   answer == (IntPtr)1;
        }

        public void Register(int id, uint mods, uint vk)
        {
            if (Native.RegisterHotKey(Handle, id, mods, vk)) registered.Add(id);
        }

        public void UnregisterAll()
        {
            foreach (int id in registered) Native.UnregisterHotKey(Handle, id);
            registered.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) onHotkey(m.WParam.ToInt32());
            else if (m.Msg == CommandMessage)
            {
                // Any program can send this, so the values may be anything.
                int action = (int)m.WParam.ToInt64();
                if (!Enum.IsDefined(typeof(RemoteAction), action)) return;
                onCommand((RemoteAction)action, (int)m.LParam.ToInt64());
                m.Result = (IntPtr)1;
                return;
            }
            else if (m.Msg == Native.WM_QUERYENDSESSION) { m.Result = (IntPtr)1; return; }
            else if (m.Msg == Native.WM_ENDSESSION)
            {
                // Exit through the normal cleanup before Windows ends the process.
                if (m.WParam != IntPtr.Zero) onEndSession();
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }
    }

    // Draws the tray icon at runtime: a dimmed back window + bright front window.
    internal static class TrayIconRenderer
    {
        // needsAttention adds a red-orange dot in the top-right corner, ringed in
        // dark so it stands out on light and dark taskbars alike.
        public static Icon Make(bool enabled, bool needsAttention)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var dim = new SolidBrush(Color.FromArgb(255, 96, 96, 104)))
                using (var bright = new SolidBrush(enabled
                    ? Color.FromArgb(255, 255, 196, 92)
                    : Color.FromArgb(255, 168, 168, 176)))
                using (var outline = new Pen(Color.FromArgb(90, 0, 0, 0), 1f))
                {
                    g.FillRectangle(dim, 4, 3, 20, 15);
                    g.DrawRectangle(outline, 4, 3, 20, 15);
                    g.FillRectangle(bright, 10, 12, 20, 16);
                    g.DrawRectangle(outline, 10, 12, 20, 16);
                }
                if (needsAttention)
                {
                    using (var ring = new SolidBrush(Color.FromArgb(220, 20, 20, 24)))
                    using (var dot = new SolidBrush(Color.FromArgb(255, 255, 84, 54)))
                    {
                        g.FillEllipse(ring, 18.5f, -0.5f, 14f, 14f);
                        g.FillEllipse(dot, 20.5f, 1.5f, 10f, 10f);
                    }
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();   // clone owns its own handle
                    }
                }
                finally
                {
                    Native.DestroyIcon(hIcon);
                }
            }
        }
    }
}
