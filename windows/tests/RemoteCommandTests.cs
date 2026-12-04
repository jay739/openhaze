// Checks which commands and openhaze:// links RemoteCommand accepts, and that it
// refuses everything else. Run with windows\test.bat; exits 1 if any check fails.
using System;
using System.Globalization;
using System.Threading;

namespace OpenHaze
{
    internal static class RemoteCommandTests
    {
        private static int failures;

        private static void Expect(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS: " : "FAIL: ") + name);
            if (!ok) failures++;
        }

        private static bool Reads(RemoteAction action, int percent, params string[] args)
        {
            try
            {
                RemoteCommand command = RemoteCommand.Parse(args);
                return command.Action == action && command.Percent == percent;
            }
            catch (RemoteCommandException) { return false; }
        }

        private static bool IsUnknown(params string[] args)
        {
            try { RemoteCommand.Parse(args); return false; }
            catch (UnknownRemoteCommandException) { return true; }
            catch (RemoteCommandException) { return false; }
        }

        private static bool IsBadIntensity(params string[] args)
        {
            try { RemoteCommand.Parse(args); return false; }
            catch (InvalidIntensityException) { return true; }
            catch (RemoteCommandException) { return false; }
        }

        private static string MessageFor(params string[] args)
        {
            try { RemoteCommand.Parse(args); return ""; }
            catch (RemoteCommandException e) { return e.Message; }
        }

        private static void WordChecks()
        {
            Expect("reads on, off and toggle",
                Reads(RemoteAction.On, 0, "on") && Reads(RemoteAction.Off, 0, "off") &&
                Reads(RemoteAction.Toggle, 0, "toggle"));
            Expect("reads an intensity", Reads(RemoteAction.SetIntensity, 60, "intensity", "60"));
            Expect("reads the lowest and highest intensity",
                Reads(RemoteAction.SetIntensity, 0, "intensity", "0") &&
                Reads(RemoteAction.SetIntensity, 100, "intensity", "100"));
            Expect("an intensity of 1 means 1 percent", Reads(RemoteAction.SetIntensity, 1, "intensity", "1"));
            Expect("capital letters don't matter",
                Reads(RemoteAction.On, 0, "ON") && Reads(RemoteAction.SetIntensity, 60, "Intensity", "60"));

            Expect("an unknown word is refused", IsUnknown("dim") && IsUnknown("") && IsUnknown("--on"));
            Expect("no command at all is refused", IsUnknown());
            Expect("two commands at once are refused",
                IsUnknown("on", "off") && IsUnknown("on", "intensity", "60") && IsUnknown("intensity", "60", "on"));
            Expect("a value on a command that takes none is refused", IsUnknown("on", "60") && IsUnknown("toggle", ""));

            Expect("an intensity without a value is refused", IsBadIntensity("intensity") && IsBadIntensity("intensity", ""));
            Expect("an intensity outside 0 to 100 is refused",
                IsBadIntensity("intensity", "101") && IsBadIntensity("intensity", "-1") &&
                IsBadIntensity("intensity", "99999999999"));
            Expect("an intensity that isn't a whole number is refused",
                IsBadIntensity("intensity", "0.6") && IsBadIntensity("intensity", "60%") &&
                IsBadIntensity("intensity", "+60") && IsBadIntensity("intensity", " 60") &&
                IsBadIntensity("intensity", "half") && IsBadIntensity("intensity", "०१"));
        }

        private static void LinkChecks()
        {
            Expect("reads the on, off and toggle links",
                Reads(RemoteAction.On, 0, "openhaze://on") && Reads(RemoteAction.Off, 0, "openhaze://off") &&
                Reads(RemoteAction.Toggle, 0, "openhaze://toggle"));
            Expect("reads the intensity link", Reads(RemoteAction.SetIntensity, 60, "openhaze://intensity?value=60"));
            Expect("reads a link with a slash after the command",
                Reads(RemoteAction.On, 0, "openhaze://on/") &&
                Reads(RemoteAction.SetIntensity, 60, "openhaze://intensity/?value=60"));
            Expect("capital letters in a link don't matter", Reads(RemoteAction.Off, 0, "OpenHaze://OFF"));

            Expect("a link to anything else is refused",
                IsUnknown("openhaze://") && IsUnknown("openhaze://quit") && IsUnknown("openhaze://on/off") &&
                IsUnknown("openhaze://on//") && IsUnknown("openhaze:on") && IsUnknown("https://on"));
            Expect("a link with an unexpected query is refused",
                IsUnknown("openhaze://on?value=60") && IsUnknown("openhaze://on?") &&
                IsUnknown("openhaze://intensity?level=60") && IsUnknown("openhaze://on#off"));
            Expect("an intensity link with a bad value is refused",
                IsBadIntensity("openhaze://intensity") && IsBadIntensity("openhaze://intensity?value=") &&
                IsBadIntensity("openhaze://intensity?value=101") &&
                IsBadIntensity("openhaze://intensity?value=60&value=70") &&
                IsBadIntensity("openhaze://intensity?value=%36%30"));
            // A quotation mark inside a link can split it into several arguments.
            Expect("a link followed by anything more is refused",
                IsUnknown("openhaze://on", "off") && IsUnknown("openhaze://intensity", "60") &&
                IsUnknown("openhaze://x", "on"));
        }

        private static int Main()
        {
            WordChecks();
            LinkChecks();

            Expect("a refusal names what was given and what to use instead",
                MessageFor("dim", "now").Contains("\"dim now\"") && MessageFor("dim").Contains("intensity 60") &&
                MessageFor("intensity", "150").Contains("\"150\"") &&
                MessageFor("intensity", "150").Contains("from 0 to 100"));

            // Turkish has its own pair of letters for I, which breaks comparisons
            // that follow the user's language.
            Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
            Expect("commands read the same under a Turkish Windows",
                Reads(RemoteAction.SetIntensity, 60, "INTENSITY", "60") &&
                Reads(RemoteAction.SetIntensity, 60, "OPENHAZE://INTENSITY?value=60"));

            Console.WriteLine(failures == 0 ? "All remote command checks passed." : failures + " check(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
