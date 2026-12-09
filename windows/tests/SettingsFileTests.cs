// Checks that SettingsFile writes the settings file like File.WriteAllLines
// and never leaves a half-written one. Run with windows\test.bat; exits 1 if any
// check fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenHaze
{
    internal static class SettingsFileTests
    {
        private static int failures;

        private static void Expect(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS: " : "FAIL: ") + name);
            if (!ok) failures++;
        }

        // Yields some lines, then fails, like a save that breaks partway.
        private static IEnumerable<string> FailsAfter(int count)
        {
            for (int i = 0; i < count; i++) yield return "Line" + i + "=" + new string('x', 2000);
            throw new IOException("stand-in for a failure partway through a save");
        }

        private static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); return false; }
            catch (T) { return true; }
        }

        private static int Main()
        {
            string dir = Path.Combine(Path.GetTempPath(), "OpenHaze-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "settings.txt");
                string temp = path + ".tmp";
                string[] first = { "Enabled=1", "Intensity=0.35", "HazeColor=0,0,0" };
                string[] second = { "Enabled=0", "Intensity=0.6" };

                SettingsFile.Write(path, first);
                Expect("creates the file when there is none yet",
                    File.ReadAllLines(path).SequenceEqual(first) && !File.Exists(temp));

                string reference = Path.Combine(dir, "reference.txt");
                File.WriteAllLines(reference, first);
                Expect("writes the same bytes as File.WriteAllLines",
                    File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(reference)));

                SettingsFile.Write(path, second);
                Expect("a shorter save replaces the whole file, with nothing left over",
                    File.ReadAllLines(path).SequenceEqual(second) && !File.Exists(temp));

                Expect("a save that fails partway reports the failure",
                    Throws<IOException>(delegate { SettingsFile.Write(path, FailsAfter(50)); }));
                Expect("a save that fails partway leaves the old file as it was",
                    File.ReadAllLines(path).SequenceEqual(second));
                Expect("a save that fails partway leaves no temporary file", !File.Exists(temp));

                File.WriteAllText(temp, "Enabled=1\r\nIntensi");
                SettingsFile.Write(path, first);
                Expect("a temporary file left by a crash doesn't stop the next save",
                    File.ReadAllLines(path).SequenceEqual(first) && !File.Exists(temp));

                bool refused;
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    refused = Throws<IOException>(delegate { SettingsFile.Write(path, second); });
                Expect("a file another program has open is left as it was, and the failure is reported",
                    refused && File.ReadAllLines(path).SequenceEqual(first) && !File.Exists(temp));

                Expect("a folder that doesn't exist is reported, not created",
                    Throws<DirectoryNotFoundException>(delegate
                    {
                        SettingsFile.Write(Path.Combine(dir, "missing", "settings.txt"), first);
                    }) && !Directory.Exists(Path.Combine(dir, "missing")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }

            Console.WriteLine(failures == 0 ? "All settings file checks passed." : failures + " check(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
