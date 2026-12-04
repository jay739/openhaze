// Asks GitHub for the newest OpenHaze release, and can download that release's
// Windows installer, which the tray does only when the user asks. It fetches
// nothing from outside this repository's releases, and keeps the installer only
// if its size and SHA-256 match what the release published.
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace OpenHaze
{
    internal sealed class ReleaseInfo
    {
        public readonly string Tag;            // e.g. "v0.3.0"
        public readonly string PageUrl;        // the release page on GitHub

        // The Windows installer and the release's checksum list. All null (and
        // the size 0) when the release doesn't offer them in a form OpenHaze will
        // download; see UpdateChecker.ParseRelease.
        public readonly string InstallerName;  // e.g. "OpenHaze-0.3.0-Setup.exe"
        public readonly string InstallerUrl;
        public readonly long InstallerSize;
        public readonly string ChecksumsUrl;

        public ReleaseInfo(string tag, string pageUrl, string installerName, string installerUrl,
                           long installerSize, string checksumsUrl)
        {
            Tag = tag;
            PageUrl = pageUrl;
            InstallerName = installerName;
            InstallerUrl = installerUrl;
            InstallerSize = installerSize;
            ChecksumsUrl = checksumsUrl;
        }

        // Whether OpenHaze can download and check this release's installer
        // itself. When it can't, the tray offers the release page instead.
        public bool CanInstall
        {
            get { return InstallerUrl != null && ChecksumsUrl != null; }
        }
    }

    // The ways an update check can fail. The base constructor is internal, so
    // these three are the whole set. Each message says what went wrong and what
    // to do about it.
    internal abstract class UpdateCheckException : Exception
    {
        internal UpdateCheckException(string message, Exception inner) : base(message, inner) { }

        protected static string Fallback()
        {
            return "or look for new versions at " + UpdateChecker.ReleasesPage;
        }
    }

    internal sealed class UpdateServerUnreachableException : UpdateCheckException
    {
        public UpdateServerUnreachableException(Exception inner)
            : base("OpenHaze couldn't reach GitHub to check for updates. Check your internet " +
                   "connection and try again, " + Fallback() + ".", inner) { }
    }

    internal sealed class UpdateServerErrorException : UpdateCheckException
    {
        public readonly int StatusCode;

        public UpdateServerErrorException(int statusCode, Exception inner)
            : base(MessageFor(statusCode), inner)
        {
            StatusCode = statusCode;
        }

        private static string MessageFor(int statusCode)
        {
            if (statusCode == 403 || statusCode == 429)
                return string.Format("GitHub is limiting update checks from your network right now " +
                                     "(HTTP {0}). Try again in an hour, {1}.", statusCode, Fallback());
            return string.Format("GitHub couldn't answer the update check (HTTP {0}). Try again later, {1}.",
                                 statusCode, Fallback());
        }
    }

    internal sealed class UpdateResponseUnreadableException : UpdateCheckException
    {
        public UpdateResponseUnreadableException(Exception inner)
            : base("GitHub's answer to the update check wasn't a release OpenHaze could read. " +
                   "Try again later, " + Fallback() + ".", inner) { }
    }

    // The ways downloading an update can fail. As with UpdateCheckException, the
    // base constructor is internal, so these four are the whole set. Each message
    // says what went wrong and what to do; the tray then offers the release page.
    internal abstract class UpdateDownloadException : Exception
    {
        internal UpdateDownloadException(string message, Exception inner) : base(message, inner) { }

        protected const string Fallback = "or download it from the release page";
    }

    internal sealed class UpdateDownloadFailedException : UpdateDownloadException
    {
        public readonly int StatusCode;   // 0 when GitHub could not be reached at all

        public UpdateDownloadFailedException(int statusCode, Exception inner)
            : base(MessageFor(statusCode), inner)
        {
            StatusCode = statusCode;
        }

        private static string MessageFor(int statusCode)
        {
            if (statusCode == 0)
                return "OpenHaze couldn't download the update from GitHub. Check your internet connection " +
                       "and try again, " + Fallback + ".";
            if (statusCode == 403 || statusCode == 429)
                return string.Format("GitHub is limiting downloads from your network right now (HTTP {0}). " +
                                     "Try again in an hour, {1}.", statusCode, Fallback);
            return string.Format("GitHub couldn't send the update (HTTP {0}). Try again later, {1}.",
                                 statusCode, Fallback);
        }
    }

    internal sealed class UpdateNotVerifiableException : UpdateDownloadException
    {
        public UpdateNotVerifiableException(string installerName)
            : base(string.Format("The release doesn't list a checksum for {0}, so OpenHaze can't check the " +
                                 "download and won't run it. Download it from the release page instead.",
                                 installerName), null) { }
    }

    internal sealed class UpdateDownloadCorruptException : UpdateDownloadException
    {
        public UpdateDownloadCorruptException()
            : base("The downloaded update didn't match the size and checksum published with the release, " +
                   "so OpenHaze deleted it instead of running it. Try again, " + Fallback + ".", null) { }
    }

    internal sealed class UpdateSaveFailedException : UpdateDownloadException
    {
        public UpdateSaveFailedException(string folder, Exception inner)
            : base(string.Format("OpenHaze couldn't save the update in {0}: {1} Make sure the disk has free " +
                                 "space and the folder can be written to, then try again, {2}.",
                                 folder, inner.Message.Trim(), Fallback), inner) { }
    }

    internal static class UpdateChecker
    {
        public const string ReleasesPage = "https://github.com/jay739/openhaze/releases";
        private const string LatestReleaseApi = "https://api.github.com/repos/jay739/openhaze/releases/latest";
        private const string DownloadBase = "https://github.com/jay739/openhaze/releases/download/";
        private const string ChecksumsName = "SHA256SUMS.txt";
        // Far above the real installer's 2 MB, but stops a bad reply filling the disk.
        private const long MaxInstallerBytes = 100L * 1024 * 1024;

        // Where downloaded installers go: a folder inside the user's own temp folder.
        public static readonly string DownloadFolder = Path.Combine(Path.GetTempPath(), "OpenHaze-update");

        [DataContract]
        private sealed class GitHubRelease
        {
            [DataMember(Name = "tag_name")] public string TagName { get; set; }
            [DataMember(Name = "html_url")] public string HtmlUrl { get; set; }
            [DataMember(Name = "assets")] public GitHubAsset[] Assets { get; set; }
        }

        [DataContract]
        private sealed class GitHubAsset
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "state")] public string State { get; set; }
            [DataMember(Name = "size")] public long Size { get; set; }
            [DataMember(Name = "browser_download_url")] public string DownloadUrl { get; set; }
        }

        private static HttpWebRequest NewRequest(string url, string currentVersion)
        {
            // The app runs on .NET Framework's older defaults; GitHub needs TLS 1.2.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "OpenHaze-Windows/" + currentVersion;   // GitHub rejects requests without one
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            return request;
        }

        // Blocks for up to 15 seconds, so call it off the UI thread.
        public static ReleaseInfo FetchLatest(string currentVersion)
        {
            HttpWebRequest request = NewRequest(LatestReleaseApi, currentVersion);
            request.Accept = "application/vnd.github+json";
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var body = response.GetResponseStream())
                    return ParseRelease(body);
            }
            catch (WebException e)
            {
                var http = e.Response as HttpWebResponse;
                if (http != null) throw new UpdateServerErrorException((int)http.StatusCode, e);
                throw new UpdateServerUnreachableException(e);
            }
            catch (IOException e)
            {
                throw new UpdateServerUnreachableException(e);
            }
        }

        public static ReleaseInfo ParseRelease(Stream json)
        {
            GitHubRelease release;
            try
            {
                release = (GitHubRelease)new DataContractJsonSerializer(typeof(GitHubRelease)).ReadObject(json);
            }
            catch (SerializationException e)
            {
                throw new UpdateResponseUnreadableException(e);
            }
            int[] numbers;
            string prerelease;
            if (release == null || !TryParse(release.TagName, out numbers, out prerelease))
                throw new UpdateResponseUnreadableException(null);

            // Only ever open a page in this repository, whatever the reply says.
            string page = release.HtmlUrl != null &&
                          release.HtmlUrl.StartsWith("https://github.com/jay739/openhaze/", StringComparison.Ordinal)
                ? release.HtmlUrl
                : ReleasesPage;

            // The installer is offered only when it and the checksum list are both
            // fully uploaded and linked exactly where this repository's release
            // files live. Anything else leaves CanInstall false.
            string tag = release.TagName;
            string installerName = "OpenHaze-" + (tag.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                ? tag.Substring(1) : tag) + "-Setup.exe";
            GitHubAsset installer = FindAsset(release.Assets, tag, installerName);
            GitHubAsset checksums = FindAsset(release.Assets, tag, ChecksumsName);
            if (!IsPlainName(tag) || installer == null || checksums == null ||
                installer.Size <= 0 || installer.Size > MaxInstallerBytes)
                return new ReleaseInfo(tag, page, null, null, 0, null);
            return new ReleaseInfo(tag, page, installerName, installer.DownloadUrl, installer.Size,
                                   checksums.DownloadUrl);
        }

        private static GitHubAsset FindAsset(GitHubAsset[] assets, string tag, string name)
        {
            if (assets == null) return null;
            string url = DownloadBase + tag + "/" + name;
            foreach (GitHubAsset asset in assets)
                if (asset != null && asset.Name == name && asset.State == "uploaded" &&
                    string.Equals(asset.DownloadUrl, url, StringComparison.Ordinal))
                    return asset;
            return null;
        }

        // Letters, digits, dots, hyphens and plus signs only, so a tag can never
        // add a folder to the download link or to the path the file is saved at.
        private static bool IsPlainName(string tag)
        {
            foreach (char c in tag)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                      c == '.' || c == '-' || c == '+'))
                    return false;
            return true;
        }

        // ---- downloading the installer ----

        // Downloads the release's installer into DownloadFolder and returns its
        // path. The file is kept only if it is the size GitHub reported and its
        // SHA-256 matches the one in the release's SHA256SUMS.txt; otherwise it is
        // deleted and an UpdateDownloadException says why. Installers left by
        // earlier updates are deleted once the new one is kept. progress gets 0 to
        // 100 on the downloading thread. Blocks until the download ends, so call it
        // off the UI thread.
        public static string DownloadInstaller(ReleaseInfo release, string currentVersion, Action<int> progress)
        {
            if (!release.CanInstall)
                throw new InvalidOperationException("This release has no installer OpenHaze can download.");
            string expected = FindChecksum(DownloadText(release.ChecksumsUrl, currentVersion),
                                           release.InstallerName);
            if (expected == null) throw new UpdateNotVerifiableException(release.InstallerName);

            OnDisk(DownloadFolder, delegate { Directory.CreateDirectory(DownloadFolder); });
            string path = Path.Combine(DownloadFolder, release.InstallerName);
            HttpWebRequest request = NewRequest(release.InstallerUrl, currentVersion);
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (Stream body = response.GetResponseStream())
                    SaveVerified(body, release.InstallerSize, expected, path, progress);
            }
            catch (WebException e) { throw DownloadFailed(e); }
            DeleteOtherInstallers(DownloadFolder, release.InstallerName);
            return path;
        }

        // Finds fileName's SHA-256 in a sha256sum listing: "<hash>  <name>" per
        // line, with "*" before the name in binary mode. Returns it in lower case,
        // or null when the file isn't listed or its hash is malformed.
        public static string FindChecksum(string listing, string fileName)
        {
            if (listing == null) return null;
            foreach (string raw in listing.Split('\n'))
            {
                string line = raw.Trim();
                int gap = line.IndexOfAny(new[] { ' ', '\t' });
                if (gap < 0) continue;
                string hash = line.Substring(0, gap);
                string name = line.Substring(gap).TrimStart(' ', '\t');
                if (name.StartsWith("*", StringComparison.Ordinal)) name = name.Substring(1);
                if (name == fileName && IsSha256Hex(hash)) return hash.ToLowerInvariant();
            }
            return null;
        }

        // Copies source to path and keeps the file only if it is exactly
        // expectedSize bytes with the expected SHA-256. On any failure nothing is
        // left behind, and an older file at path is replaced only on success.
        // Public so the tests can run it on a stream without the network.
        public static void SaveVerified(Stream source, long expectedSize, string expectedSha256,
                                        string path, Action<int> progress)
        {
            string folder = Path.GetDirectoryName(path);
            string partial = path + ".partial";
            bool kept = false;
            try
            {
                using (SHA256 sha = SHA256.Create())
                {
                    FileStream file = null;
                    OnDisk(folder, delegate
                    {
                        file = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None);
                    });
                    using (file)
                    {
                        var buffer = new byte[81920];
                        long total = 0;
                        int reported = -1;
                        int read;
                        while ((read = ReadChunk(source, buffer)) > 0)
                        {
                            total += read;
                            if (total > expectedSize) throw new UpdateDownloadCorruptException();
                            sha.TransformBlock(buffer, 0, read, null, 0);
                            OnDisk(folder, delegate { file.Write(buffer, 0, read); });
                            int percent = (int)(total * 100 / expectedSize);
                            if (progress != null && percent != reported)
                            {
                                reported = percent;
                                progress(percent);
                            }
                        }
                        OnDisk(folder, delegate { file.Flush(); });
                        sha.TransformFinalBlock(new byte[0], 0, 0);
                        if (total != expectedSize ||
                            !string.Equals(ToHex(sha.Hash), expectedSha256, StringComparison.OrdinalIgnoreCase))
                            throw new UpdateDownloadCorruptException();
                    }
                }
                OnDisk(folder, delegate
                {
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(partial, path);
                });
                kept = true;
            }
            finally
            {
                if (!kept) DeleteQuietly(partial);
            }
        }

        private static string DownloadText(string url, string currentVersion)
        {
            HttpWebRequest request = NewRequest(url, currentVersion);
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return reader.ReadToEnd();
            }
            catch (WebException e) { throw DownloadFailed(e); }
            catch (IOException e) { throw new UpdateDownloadFailedException(0, e); }
        }

        private static int ReadChunk(Stream source, byte[] buffer)
        {
            try { return source.Read(buffer, 0, buffer.Length); }
            catch (WebException e) { throw DownloadFailed(e); }
            catch (IOException e) { throw new UpdateDownloadFailedException(0, e); }
        }

        private static UpdateDownloadFailedException DownloadFailed(WebException e)
        {
            var http = e.Response as HttpWebResponse;
            return new UpdateDownloadFailedException(http != null ? (int)http.StatusCode : 0, e);
        }

        // Runs a file operation, reporting its failure as UpdateSaveFailedException.
        private static void OnDisk(string folder, Action action)
        {
            try { action(); }
            catch (IOException e) { throw new UpdateSaveFailedException(folder, e); }
            catch (UnauthorizedAccessException e) { throw new UpdateSaveFailedException(folder, e); }
        }

        // Deletes every OpenHaze installer in folder except keep, and any partial
        // download, so updates don't pile up. A file that can't be deleted, such as
        // one still running, is skipped: clearing up must never stop an update.
        // Public so the tests can run it on a folder of their own.
        public static void DeleteOtherInstallers(string folder, string keep)
        {
            string[] files;
            try { files = Directory.GetFiles(folder, "OpenHaze-*-Setup.exe*"); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string file in files)
                if (!string.Equals(Path.GetFileName(file), keep, StringComparison.OrdinalIgnoreCase))
                    DeleteQuietly(file);
        }

        private static void DeleteQuietly(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static bool IsSha256Hex(string s)
        {
            if (s.Length != 64) return false;
            foreach (char c in s)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                    return false;
            return true;
        }

        private static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        // True when candidate (a tag like "v0.3.1") is a later release than current.
        // Numbers compare numerically, a release beats its own prerelease, and
        // build metadata after "+" is ignored. Anything unreadable is never newer.
        public static bool IsNewer(string candidate, string current)
        {
            int[] a, b;
            string aPre, bPre;
            if (!TryParse(candidate, out a, out aPre) || !TryParse(current, out b, out bPre)) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return a[i] > b[i];
            if (aPre == null) return bPre != null;
            if (bPre == null) return false;
            return string.CompareOrdinal(aPre, bPre) > 0;
        }

        // Local builds are stamped 0.0.0-dev; they skip the automatic check.
        public static bool IsDevelopmentBuild(string version)
        {
            int[] numbers;
            string prerelease;
            return TryParse(version, out numbers, out prerelease) &&
                   numbers[0] == 0 && numbers[1] == 0 && numbers[2] == 0 && numbers[3] == 0;
        }

        private static bool TryParse(string version, out int[] numbers, out string prerelease)
        {
            numbers = new int[4];
            prerelease = null;
            if (string.IsNullOrEmpty(version)) return false;
            string v = version.Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v.Substring(1);
            int plus = v.IndexOf('+');
            if (plus >= 0) v = v.Substring(0, plus);
            int dash = v.IndexOf('-');
            if (dash >= 0)
            {
                prerelease = v.Substring(dash + 1);
                v = v.Substring(0, dash);
            }
            string[] parts = v.Split('.');
            if (parts.Length > 4) return false;
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                    return false;
            return true;
        }
    }
}
