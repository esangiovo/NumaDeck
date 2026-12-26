using System.Collections.Generic;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// One line of a folder: a subfolder, one of its largest files, or all of its other files together.
    /// </summary>
    internal class FolderItem
    {
        public string Name, Path, Note;
        public long Size, FileCount;

        /// <summary>Share of the folder, from 0 to 100.</summary>
        public double Percent;

        /// <summary>The subfolder; null for files.</summary>
        public DirectoryNode Node;

        /// <summary>What it is for, if it is a known system file.</summary>
        public SystemFile System;

        /// <summary>Position in the list, which decides the color of a folder.</summary>
        public int Index;

        /// <summary>Contents of a folder, largest first.</summary>
        public static List<FolderItem> ListOf(DirectoryNode folder)
        {
            var items = new List<FolderItem>();
            foreach (var child in folder.Children)
                items.Add(new FolderItem
                {
                    Name = child.Name,
                    Path = child.FullPath,
                    Size = child.TotalSize,
                    FileCount = child.TotalFileCount,
                    Node = child,
                    Note = child.IsDenied ? T("no access") : null
                });
            long otherSize = folder.OwnSize;
            int otherCount = folder.OwnFileCount;
            foreach (var file in folder.LargestFiles)
            {
                if (file.Size == 0)
                    continue;
                items.Add(FromFile(file));
                otherSize -= file.Size;
                otherCount--;
            }

            if (otherCount > 0 && otherSize > 0)
                items.Add(new FolderItem
                {
                    Name = T("Other {0} files of this folder", SizeFormat.Count(otherCount)),
                    Path = folder.FullPath,
                    Size = otherSize,
                    FileCount = otherCount
                });
            items.Sort((a, b) => b.Size.CompareTo(a.Size));
            for (int i = 0; i < items.Count; i++)
            {
                items[i].Index = i;
                items[i].Percent = folder.TotalSize > 0 ? items[i].Size * 100.0 / folder.TotalSize : 0;
            }

            return items;
        }

        private static FolderItem FromFile(FileEntry file)
        {
            var system = SystemFile.Describe(file.Name);
            return new FolderItem
            {
                Name = file.Name,
                Path = file.FullPath,
                Size = file.Size,
                FileCount = 1,
                System = system,
                Note = system != null ? system.Title : file.IsSystem ? T("hidden system file") : file.IsHidden ? T("hidden file") : null
            };
        }
    }
}
