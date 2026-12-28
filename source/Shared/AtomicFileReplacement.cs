using System;
using System.IO;
using System.Threading;

namespace RaidRescue
{
    internal static class AtomicFileReplacement
    {
        // Windows can briefly deny replacement while a freshly copied file
        // is open without delete sharing. Never delete the destination first.
        internal static void ReplaceExisting(string temporary, string path,
            Action<string> validate = null)
        {
            FileInfo before = new FileInfo(path);
            FileInfo after = new FileInfo(temporary);
            long beforeSize = before.Length, afterSize = after.Length;
            DateTime beforeTime = before.LastWriteTimeUtc, afterTime = after.LastWriteTimeUtc;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Replace(temporary, path, null, true);
                    return;
                }
                catch (IOException error)
                {
                    int code = error.HResult & 0xffff;
                    // Sharing or lock violation, or unable to remove replaced file.
                    if (attempt >= 5 || (code != 32 && code != 33 && code != 1175))
                        throw;
                    Thread.Sleep(20 << attempt);
                    if (validate != null)
                    {
                        validate(temporary);
                        validate(path);
                    }
                    if (!Unchanged(before, beforeSize, beforeTime) ||
                        !Unchanged(after, afterSize, afterTime))
                        throw;
                }
            }
        }

        private static bool Unchanged(FileInfo file, long size, DateTime written)
        {
            file.Refresh();
            return file.Exists && (file.Attributes & FileAttributes.ReparsePoint) == 0 &&
                file.Length == size && file.LastWriteTimeUtc == written;
        }
    }
}
