using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NumaDeck
{
    /// <summary>
    /// Reads a whole drive or folder and works out the size of each folder. Reads only; never changes a file.
    /// </summary>
    internal class DiskScanner
    {
        /// <summary>Files of each folder kept by name.</summary>
        public const int FilesKeptPerFolder = 30;

        /// <summary>Files kept in the ranking of the whole drive.</summary>
        public const int FilesKeptPerDrive = 2000;

        /// <summary>Levels in which the subfolders are read at the same time.</summary>
        private const int ParallelLevels = 3;

        private readonly TopList<FileEntry> largest = new TopList<FileEntry>(FilesKeptPerDrive);
        private readonly CancellationToken cancel;
        private long files, bytes, folders, denied;
        private volatile string currentPath = "";

        public long FilesScanned => Interlocked.Read(ref files);
        public long BytesScanned => Interlocked.Read(ref bytes);
        public string CurrentPath => currentPath;

        public DiskScanner(CancellationToken cancellation)
        {
            cancel = cancellation;
        }

        /// <summary>Throws OperationCanceledException, perhaps inside an AggregateException, if it is canceled.</summary>
        public ScanResult Scan(string path)
        {
            var watch = Stopwatch.StartNew();
            var root = new DirectoryNode(path, path, null);
            Scan(root, 0);
            return new ScanResult
            {
                Root = root,
                LargestFiles = largest.ToSortedList(),
                When = DateTime.Now,
                Duration = watch.Elapsed,
                FolderCount = folders,
                DeniedFolders = denied
            };
        }

        private void Scan(DirectoryNode node, int level)
        {
            cancel.ThrowIfCancellationRequested();
            currentPath = node.FullPath;
            var kept = new List<FileEntry>();
            node.IsDenied = !FolderReader.Read(node.FullPath, file => AddFile(node, kept, file),
                folder => node.Children.Add(new DirectoryNode(Path.GetFileName(folder), folder, node)));
            KeepLargest(kept);
            node.LargestFiles = kept;
            Interlocked.Add(ref files, node.OwnFileCount);
            Interlocked.Add(ref bytes, node.OwnSize);
            Interlocked.Increment(ref folders);
            if (node.IsDenied)
                Interlocked.Increment(ref denied);
            if (level < ParallelLevels && node.Children.Count > 1)
                Parallel.ForEach(node.Children, new ParallelOptions { CancellationToken = cancel }, child => Scan(child, level + 1));
            else
                node.Children.ForEach(child => Scan(child, level + 1));
            AddUp(node);
        }

        private void AddFile(DirectoryNode node, List<FileEntry> kept, FileInfo file)
        {
            long size = file.Length;
            node.OwnSize += size;
            node.OwnFileCount++;
            var entry = new FileEntry
            {
                Name = file.Name,
                Folder = node.FullPath,
                Size = size,
                IsHidden = (file.Attributes & FileAttributes.Hidden) != 0,
                IsSystem = (file.Attributes & FileAttributes.System) != 0
            };
            kept.Add(entry);
            if (kept.Count >= FilesKeptPerFolder * 4)
                KeepLargest(kept);
            largest.Add(size, entry);
        }

        private static void KeepLargest(List<FileEntry> kept)
        {
            kept.Sort((a, b) => b.Size.CompareTo(a.Size));
            if (kept.Count > FilesKeptPerFolder)
                kept.RemoveRange(FilesKeptPerFolder, kept.Count - FilesKeptPerFolder);
        }

        private static void AddUp(DirectoryNode node)
        {
            node.TotalSize = node.OwnSize;
            node.TotalFileCount = node.OwnFileCount;
            foreach (var child in node.Children)
            {
                node.TotalSize += child.TotalSize;
                node.TotalFileCount += child.TotalFileCount;
            }

            node.Children.Sort((a, b) => b.TotalSize.CompareTo(a.TotalSize));
        }

        /// <summary>True if the error only means that the user canceled.</summary>
        public static bool IsCancellation(Exception e)
        {
            var several = e as AggregateException;
            if (several == null)
                return e is OperationCanceledException;
            foreach (var inner in several.Flatten().InnerExceptions)
            {
                if (!(inner is OperationCanceledException))
                    return false;
            }

            return true;
        }
    }
}
