using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// A finished scan of a drive or folder.
    /// </summary>
    internal class ScanResult
    {
        public DirectoryNode Root;

        /// <summary>The largest files of the whole drive, largest first.</summary>
        public List<FileEntry> LargestFiles;

        public DateTime When;
        public TimeSpan Duration;
        public long FolderCount, DeniedFolders;

        /// <summary>
        /// The largest files of one type. The ranking of the drive may not have enough of them (music, for example), so the
        /// largest files of each folder are also considered.
        /// </summary>
        public List<FileEntry> LargestOf(FileCategory category, int maximum)
        {
            var top = new TopList<FileEntry>(maximum);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<FileEntry> offer = f =>
            {
                bool matches = category == FileCategory.All || FileCategories.Of(f) == category;
                if (matches && top.Accepts(f.Size) && seen.Add(f.FullPath))
                    top.Add(f.Size, f);
            };
            LargestFiles.ForEach(offer);
            var pending = new Stack<DirectoryNode>();
            pending.Push(Root);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                node.LargestFiles.ForEach(offer);
                node.Children.ForEach(pending.Push);
            }

            return top.ToSortedList();
        }
    }
}
