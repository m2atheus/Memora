using System;
using System.IO;
using System.Security;

namespace Memora.Core
{
    /// <summary>
    /// File writing shared by the save (<see cref="SaveManager"/>) and the records (<see cref="RankingService"/>):
    /// the content goes to a new temporary file first (flushed to disk), which then replaces the real file, so a
    /// failed or interrupted write never truncates what was there. Pure System.IO, no Unity dependency.
    /// </summary>
    public static class SafeFile
    {
        /// <summary>A temporary file next to <paramref name="path"/>, unique for this write.</summary>
        public static string TemporaryPathFor(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        /// <summary>Writes <paramref name="bytes"/> to a file that must not exist yet, and flushes it to the disk.</summary>
        public static void WriteNew(string path, byte[] bytes)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        /// <summary>
        /// Puts <paramref name="temporaryPath"/> in place of the existing <paramref name="target"/>. File.Replace is
        /// atomic where the platform offers it; a runtime that does not support it (NotSupportedException, e.g. some
        /// mobile class libraries) gets a copy over the target instead, so saving keeps working there.
        /// </summary>
        public static void Replace(string temporaryPath, string target)
        {
            try { File.Replace(temporaryPath, target, null); }
            catch (NotSupportedException) { File.Copy(temporaryPath, target, true); }
        }

        /// <summary>Deletes a leftover temporary file; a failure leaves it behind and is otherwise harmless.</summary>
        public static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception exception) when (IsFileError(exception)) { /* The real file is intact either way. */ }
        }

        /// <summary>Errors of the file system (missing permission, full disk, unsupported operation...).</summary>
        public static bool IsFileError(Exception exception) => exception is IOException
            || exception is UnauthorizedAccessException || exception is SecurityException
            || exception is NotSupportedException;
    }
}
