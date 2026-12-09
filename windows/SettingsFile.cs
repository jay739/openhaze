// Saves the settings file without ever leaving a half-written one behind. The
// new contents go to a temporary file next to it, are flushed to disk, and only
// then take its place, so a save that fails partway, for example because
// OpenHaze is ended in the middle of it, leaves the old file as it was.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenHaze
{
    internal static class SettingsFile
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existingFileName, string newFileName, int flags);
        private const int MOVEFILE_REPLACE_EXISTING = 0x1;
        private const int MOVEFILE_WRITE_THROUGH = 0x8;

        // Writes lines to path the way File.WriteAllLines does (UTF-8 without a
        // byte order mark, a line break after each line), but through
        // path + ".tmp". Throws IOException or UnauthorizedAccessException when
        // the save fails, and in that case path is left untouched.
        public static void Write(string path, IEnumerable<string> lines)
        {
            string temp = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true))
                    {
                        foreach (string line in lines) writer.WriteLine(line);
                    }
                    stream.Flush(true);
                }
                if (!MoveFileEx(temp, path, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new IOException(new Win32Exception(error).Message, error);
                }
            }
            catch
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                throw;
            }
        }
    }
}
