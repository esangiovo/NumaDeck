using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Threading;

namespace NumaDeck
{
    /// <summary>
    /// Lists one folder. Folder shortcuts (junctions and symbolic links) and files that exist only in the cloud are skipped,
    /// so nothing is counted twice and nothing is downloaded.
    /// </summary>
    internal static class FolderReader
    {
        private const string LongPathPrefix = @"\\?\";
        private const int LongestCommonPath = 240;

        /// <summary>FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS: OneDrive files not downloaded to this PC.</summary>
        private const FileAttributes OnlyInCloud = (FileAttributes)0x400000 | FileAttributes.Offline;

        /// <summary>Returns false if Windows did not allow reading the whole folder.</summary>
        /// <param name="onFolder">Receives the full path of each subfolder.</param>
        public static bool Read(string path, Action<FileInfo> onFile, Action<string> onFolder)
        {
            try
            {
                foreach (var entry in new DirectoryInfo(Readable(path)).EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                        continue;
                    var file = entry as FileInfo;
                    if (file == null)
                        onFolder(Path.Combine(path, entry.Name));
                    else if ((entry.Attributes & OnlyInCloud) == 0)
                        onFile(file);
                }

                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SecurityException)
            {
                return false;
            }
        }

        /// <summary>Windows only opens paths over 260 characters with this prefix.</summary>
        private static string Readable(string path)
            => path.Length > LongestCommonPath && path.Length > 2 && path[1] == ':' ? LongPathPrefix + path : path;

        /// <summary>Adds up a folder and everything inside it.</summary>
        /// <param name="filter">If given, only files that pass it are counted.</param>
        public static FolderTotal Measure(string path, Func<FileInfo, bool> filter, CancellationToken cancel)
        {
            var total = new FolderTotal();
            if (!Directory.Exists(path))
                return total;
            var pending = new Stack<string>();
            pending.Push(path);
            while (pending.Count > 0)
            {
                cancel.ThrowIfCancellationRequested();
                Read(pending.Pop(), file =>
                {
                    if (filter != null && !filter(file))
                        return;
                    total.Bytes += file.Length;
                    total.Files++;
                }, pending.Push);
            }

            return total;
        }
    }
}
