// Reads a command given to OpenHaze.exe by a script, such as "intensity 60", or
// by an openhaze:// link, such as openhaze://intensity?value=60. A web page can
// offer a link too, so both forms can ask for the four actions below and nothing
// else, and anything that isn't exactly one of them is refused.
using System;
using System.Globalization;

namespace OpenHaze
{
    internal enum RemoteAction { On, Off, Toggle, SetIntensity }

    // The two ways a command can be refused. Each message says what was wrong
    // and what to use instead.
    internal abstract class RemoteCommandException : Exception
    {
        internal RemoteCommandException(string message) : base(message) { }
    }

    internal sealed class UnknownRemoteCommandException : RemoteCommandException
    {
        public UnknownRemoteCommandException(string given)
            : base(string.Format("OpenHaze doesn't know the command \"{0}\". Use one of: on, off, toggle, " +
                                 "or intensity with a whole number from 0 to 100, such as: intensity 60", given)) { }
    }

    internal sealed class InvalidIntensityException : RemoteCommandException
    {
        public InvalidIntensityException(string value)
            : base((string.IsNullOrEmpty(value)
                       ? "The intensity command needs a value."
                       : string.Format("OpenHaze can't set the intensity to \"{0}\".", value)) +
                   " Use a whole number from 0 to 100, such as: intensity 60") { }
    }

    internal sealed class RemoteCommand
    {
        private const string LinkStart = "openhaze://";
        private const string LinkValue = "value=";

        public readonly RemoteAction Action;
        public readonly int Percent;   // 0 to 100 for SetIntensity, otherwise 0

        private RemoteCommand(RemoteAction action, int percent)
        {
            Action = action;
            Percent = percent;
        }

        // Takes the arguments OpenHaze.exe was started with: the words of one
        // command, or one link. Throws a RemoteCommandException for anything else.
        public static RemoteCommand Parse(string[] args)
        {
            string given = string.Join(" ", args);
            string word;
            string value = null;
            if (args.Length == 1 && args[0].StartsWith(LinkStart, StringComparison.OrdinalIgnoreCase))
            {
                word = args[0].Substring(LinkStart.Length);
                int question = word.IndexOf('?');
                if (question >= 0)
                {
                    string query = word.Substring(question + 1);
                    if (!query.StartsWith(LinkValue, StringComparison.Ordinal))
                        throw new UnknownRemoteCommandException(given);
                    value = query.Substring(LinkValue.Length);
                    word = word.Substring(0, question);
                }
                // openhaze://on/ means the same as openhaze://on.
                if (word.EndsWith("/", StringComparison.Ordinal)) word = word.Substring(0, word.Length - 1);
            }
            else
            {
                if (args.Length < 1 || args.Length > 2) throw new UnknownRemoteCommandException(given);
                word = args[0];
                if (args.Length == 2) value = args[1];
            }

            if (Is(word, "intensity")) return new RemoteCommand(RemoteAction.SetIntensity, ParsePercent(value));
            if (value == null)
            {
                if (Is(word, "on")) return new RemoteCommand(RemoteAction.On, 0);
                if (Is(word, "off")) return new RemoteCommand(RemoteAction.Off, 0);
                if (Is(word, "toggle")) return new RemoteCommand(RemoteAction.Toggle, 0);
            }
            throw new UnknownRemoteCommandException(given);
        }

        private static bool Is(string word, string command)
        {
            return string.Equals(word, command, StringComparison.OrdinalIgnoreCase);
        }

        // Digits only, so "0.6" is refused instead of being read as under 1%.
        private static int ParsePercent(string value)
        {
            int percent;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out percent) || percent > 100)
                throw new InvalidIntensityException(value);
            return percent;
        }
    }
}
