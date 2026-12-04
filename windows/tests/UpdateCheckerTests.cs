// Checks UpdateChecker's version comparison, release parsing and download
// checks without the network. Run with windows\test.bat; exits 1 if any check
// fails.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace OpenHaze
{
    internal static class UpdateCheckerTests
    {
        private static int failures;

        private const string Base = "https://github.com/jay739/openhaze/releases/download/";
        private const string RealSetupHash = "01bb8654ebab6b579e930f60f0253888492877c80ac386f2e555cdda7e8ef9b3";
        // The v0.5.0 release's SHA256SUMS.txt, byte for byte.
        private const string RealChecksums =
            RealSetupHash + "  OpenHaze-0.5.0-Setup.exe\n" +
            "5198a176f6bbf7b3ccc2aacc13d3ac1fff8cabbc9abb64e54e7c9c45e61b238a  OpenHaze-0.5.0-macOS.dmg\n";

        private static void Expect(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS: " : "FAIL: ") + name);
            if (!ok) failures++;
        }

        private static Stream Json(string text)
        {
            return new MemoryStream(Encoding.UTF8.GetBytes(text));
        }

        private static bool IsUnreadable(string json)
        {
            try { UpdateChecker.ParseRelease(Json(json)); return false; }
            catch (UpdateResponseUnreadableException) { return true; }
        }

        private static string Asset(string name, string url, long size, string state)
        {
            return "{\"name\":\"" + name + "\",\"state\":\"" + state + "\",\"size\":" + size +
                   ",\"browser_download_url\":\"" + url + "\"}";
        }

        private static ReleaseInfo ReleaseWith(string tag, params string[] assets)
        {
            return UpdateChecker.ParseRelease(Json(
                "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://github.com/jay739/openhaze/releases/tag/" +
                tag + "\",\"draft\":false,\"assets\":[" + string.Join(",", assets) + "]}"));
        }

        private static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        // Runs SaveVerified on data and reports whether it refused the download
        // as corrupt and left no file (finished or partial) behind.
        private static bool RefusedAndCleanedUp(byte[] data, long size, string sha256, string path)
        {
            bool refused = false;
            try { UpdateChecker.SaveVerified(new MemoryStream(data), size, sha256, path, null); }
            catch (UpdateDownloadCorruptException) { refused = true; }
            return refused && !File.Exists(path) && !File.Exists(path + ".partial");
        }

        private static void DownloadChecks()
        {
            string setup = Asset("OpenHaze-0.5.0-Setup.exe", Base + "v0.5.0/OpenHaze-0.5.0-Setup.exe", 2122543,
                                 "uploaded");
            string dmg = Asset("OpenHaze-0.5.0-macOS.dmg", Base + "v0.5.0/OpenHaze-0.5.0-macOS.dmg", 1689344,
                               "uploaded");
            string sums = Asset("SHA256SUMS.txt", Base + "v0.5.0/SHA256SUMS.txt", 182, "uploaded");

            var full = ReleaseWith("v0.5.0", dmg, setup, sums);
            Expect("finds the installer and checksum list in a release",
                full.CanInstall && full.InstallerName == "OpenHaze-0.5.0-Setup.exe" &&
                full.InstallerUrl == Base + "v0.5.0/OpenHaze-0.5.0-Setup.exe" && full.InstallerSize == 2122543 &&
                full.ChecksumsUrl == Base + "v0.5.0/SHA256SUMS.txt");
            Expect("a release without a checksum list is not installed from the app",
                !ReleaseWith("v0.5.0", setup).CanInstall);
            Expect("a release without an installer is not installed from the app",
                !ReleaseWith("v0.5.0", dmg, sums).CanInstall);
            Expect("an installer for another version is not used",
                !ReleaseWith("v0.5.0", Asset("OpenHaze-0.4.0-Setup.exe", Base + "v0.5.0/OpenHaze-0.4.0-Setup.exe",
                                             2122543, "uploaded"), sums).CanInstall);
            Expect("an installer linked outside this repository is not used",
                !ReleaseWith("v0.5.0", Asset("OpenHaze-0.5.0-Setup.exe", "https://example.com/OpenHaze-0.5.0-Setup.exe",
                                             2122543, "uploaded"), sums).CanInstall);
            Expect("a checksum list linked outside this repository is not used",
                !ReleaseWith("v0.5.0", setup, Asset("SHA256SUMS.txt", "https://example.com/SHA256SUMS.txt", 182,
                                                    "uploaded")).CanInstall);
            Expect("an installer still being uploaded is not used",
                !ReleaseWith("v0.5.0", Asset("OpenHaze-0.5.0-Setup.exe", Base + "v0.5.0/OpenHaze-0.5.0-Setup.exe",
                                             2122543, "starter"), sums).CanInstall);
            Expect("an empty or oversized installer is not used",
                !ReleaseWith("v0.5.0", Asset("OpenHaze-0.5.0-Setup.exe", Base + "v0.5.0/OpenHaze-0.5.0-Setup.exe",
                                             0, "uploaded"), sums).CanInstall &&
                !ReleaseWith("v0.5.0", Asset("OpenHaze-0.5.0-Setup.exe", Base + "v0.5.0/OpenHaze-0.5.0-Setup.exe",
                                             200L * 1024 * 1024, "uploaded"), sums).CanInstall);
            Expect("a tag that could add a folder to the path is not used",
                !ReleaseWith("v0.5.0-a/b",
                    Asset("OpenHaze-0.5.0-a/b-Setup.exe", Base + "v0.5.0-a/b/OpenHaze-0.5.0-a/b-Setup.exe", 100,
                          "uploaded"),
                    Asset("SHA256SUMS.txt", Base + "v0.5.0-a/b/SHA256SUMS.txt", 182, "uploaded")).CanInstall);
            var noAssets = ReleaseWith("v0.5.0");
            Expect("a release that can't be installed from the app still reports its version",
                !noAssets.CanInstall && noAssets.Tag == "v0.5.0" && noAssets.InstallerName == null);

            Expect("finds the installer's checksum in a real SHA256SUMS.txt",
                UpdateChecker.FindChecksum(RealChecksums, "OpenHaze-0.5.0-Setup.exe") == RealSetupHash);
            Expect("reads Windows line endings, binary-mode names and upper-case hashes",
                UpdateChecker.FindChecksum("x  y\r\n" + RealSetupHash.ToUpperInvariant() + " *OpenHaze-0.5.0-Setup.exe\r\n",
                                           "OpenHaze-0.5.0-Setup.exe") == RealSetupHash);
            Expect("a file that isn't listed has no checksum",
                UpdateChecker.FindChecksum(RealChecksums, "OpenHaze-0.6.0-Setup.exe") == null);
            Expect("a name that only ends with the file's name doesn't count",
                UpdateChecker.FindChecksum(RealSetupHash + "  XOpenHaze-0.5.0-Setup.exe\n",
                                           "OpenHaze-0.5.0-Setup.exe") == null);
            Expect("a malformed checksum is ignored",
                UpdateChecker.FindChecksum("01bb8654  OpenHaze-0.5.0-Setup.exe\n", "OpenHaze-0.5.0-Setup.exe") == null);

            byte[] data = Encoding.ASCII.GetBytes("stand-in for an installer");
            string good = Sha256Hex(data);
            string dir = Path.Combine(Path.GetTempPath(), "OpenHaze-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "kept.exe");
                int last = -1;
                UpdateChecker.SaveVerified(new MemoryStream(data), data.Length, good, path, p => last = p);
                Expect("a download that matches its size and checksum is kept",
                    File.Exists(path) && File.ReadAllText(path) == "stand-in for an installer" &&
                    !File.Exists(path + ".partial") && last == 100);
                Expect("a download with the wrong checksum is deleted",
                    RefusedAndCleanedUp(data, data.Length, new string('0', 64), Path.Combine(dir, "bad-hash.exe")));
                Expect("a download longer than GitHub reported is deleted",
                    RefusedAndCleanedUp(data, data.Length - 1, good, Path.Combine(dir, "too-long.exe")));
                Expect("a download shorter than GitHub reported is deleted",
                    RefusedAndCleanedUp(data, data.Length + 1, good, Path.Combine(dir, "too-short.exe")));

                string older = Path.Combine(dir, "older.exe");
                File.WriteAllText(older, "an earlier download");
                bool refused = false;
                try { UpdateChecker.SaveVerified(new MemoryStream(data), data.Length, new string('0', 64), older, null); }
                catch (UpdateDownloadCorruptException) { refused = true; }
                Expect("a failed download leaves an earlier one alone",
                    refused && File.ReadAllText(older) == "an earlier download" && !File.Exists(older + ".partial"));
                UpdateChecker.SaveVerified(new MemoryStream(data), data.Length, good, older, null);
                Expect("a verified download replaces an earlier one",
                    File.ReadAllText(older) == "stand-in for an installer");

                string updates = Path.Combine(dir, "updates");
                Directory.CreateDirectory(updates);
                foreach (string name in new[] { "OpenHaze-0.6.0-Setup.exe", "OpenHaze-0.7.0-Setup.exe.partial",
                                                "OpenHaze-0.8.0-Setup.exe", "notes.txt" })
                    File.WriteAllText(Path.Combine(updates, name), name);
                string inUse = Path.Combine(updates, "OpenHaze-0.5.0-Setup.exe");
                using (new FileStream(inUse, FileMode.Create, FileAccess.Write, FileShare.None))
                    UpdateChecker.DeleteOtherInstallers(updates, "OpenHaze-0.8.0-Setup.exe");
                Expect("older installers and partial downloads are deleted",
                    !File.Exists(Path.Combine(updates, "OpenHaze-0.6.0-Setup.exe")) &&
                    !File.Exists(Path.Combine(updates, "OpenHaze-0.7.0-Setup.exe.partial")));
                Expect("the new installer and other files are kept",
                    File.Exists(Path.Combine(updates, "OpenHaze-0.8.0-Setup.exe")) &&
                    File.Exists(Path.Combine(updates, "notes.txt")));
                Expect("an installer in use is skipped without an error", File.Exists(inUse));
                UpdateChecker.DeleteOtherInstallers(updates, "OpenHaze-0.8.0-Setup.exe");
                Expect("an installer that was in use is deleted the next time", !File.Exists(inUse));
                UpdateChecker.DeleteOtherInstallers(Path.Combine(dir, "missing"), "OpenHaze-0.8.0-Setup.exe");
                Expect("a missing folder is not an error", true);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static int Main()
        {
            Expect("a newer patch is an update", UpdateChecker.IsNewer("v0.3.1", "0.3.0"));
            Expect("the same version is not an update", !UpdateChecker.IsNewer("v0.3.0", "0.3.0"));
            Expect("an older release is not an update", !UpdateChecker.IsNewer("v0.2.2", "0.3.0"));
            Expect("numbers compare numerically, not as text", UpdateChecker.IsNewer("v0.10.0", "0.9.0"));
            Expect("a release beats its own prerelease", UpdateChecker.IsNewer("v1.0.0", "1.0.0-rc.1"));
            Expect("a prerelease is older than its release", !UpdateChecker.IsNewer("v1.0.0-rc.1", "1.0.0"));
            Expect("build metadata is ignored", !UpdateChecker.IsNewer("v1.0.0+build.5", "1.0.0"));
            Expect("an unreadable tag is never an update", !UpdateChecker.IsNewer("latest", "0.3.0"));
            Expect("a development build is recognised", UpdateChecker.IsDevelopmentBuild("0.0.0-dev"));
            Expect("a release build is not a development build", !UpdateChecker.IsDevelopmentBuild("0.3.0"));

            var release = UpdateChecker.ParseRelease(Json(
                "{\"tag_name\":\"v0.3.0\",\"html_url\":\"https://github.com/jay739/openhaze/releases/tag/v0.3.0\"," +
                "\"draft\":false,\"assets\":[{\"name\":\"OpenHaze-0.3.0-Setup.exe\"}]}"));
            Expect("reads the tag and page from GitHub's reply",
                release.Tag == "v0.3.0" && release.PageUrl == "https://github.com/jay739/openhaze/releases/tag/v0.3.0");
            Expect("a page outside this repository falls back to the releases page",
                UpdateChecker.ParseRelease(Json("{\"tag_name\":\"v0.3.0\",\"html_url\":\"https://example.com/x\"}"))
                    .PageUrl == UpdateChecker.ReleasesPage);
            Expect("malformed JSON is reported as unreadable", IsUnreadable("{\"tag_name\":"));
            Expect("a reply without a tag is reported as unreadable", IsUnreadable("{\"message\":\"Not Found\"}"));
            Expect("a tag that is not a version is reported as unreadable", IsUnreadable("{\"tag_name\":\"nightly\"}"));

            DownloadChecks();

            Console.WriteLine(failures == 0 ? "All update checker checks passed." : failures + " check(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
