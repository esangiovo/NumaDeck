using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// A folder found by a scan, with the size of everything inside it.
    /// </summary>
    internal class DirectoryNode
    {
        public readonly string Name, FullPath;
        public readonly DirectoryNode Parent;

        /// <summary>Subfolders, largest first.</summary>
        public List<DirectoryNode> Children = new List<DirectoryNode>();

        /// <summary>The largest files directly in this folder, up to <see cref="DiskScanner.FilesKeptPerFolder"/>.</summary>
        public List<FileEntry> LargestFiles = new List<FileEntry>();

        /// <summary>Files directly in this folder, without subfolders.</summary>
        public long OwnSize;

        public int OwnFileCount;

        /// <summary>Files of this folder and of every subfolder.</summary>
        public long TotalSize, TotalFileCount;

        /// <summary>Windows denied access, so its size is left out.</summary>
        public bool IsDenied;

        public DirectoryNode(string name, string fullPath, DirectoryNode parent)
        {
            Name = name;
            FullPath = fullPath;
            Parent = parent;
        }

        /// <summary>Finds a folder at or below this one. Null if the scan did not see it.</summary>
        public DirectoryNode Find(string path)
        {
            var node = this;
            while (node != null)
            {
                if (string.Equals(node.FullPath.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return node;
                node = node.Children.Find(c => (path + "\\").StartsWith(c.FullPath.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            }

            return null;
        }
    }
}
