using System.IO;

namespace NumaDeck
{
    /// <summary>
    /// A file seen by a scan. Only the largest ones are kept.
    /// </summary>
    internal class FileEntry
    {
        public string Name, Folder;
        public long Size;
        public bool IsHidden, IsSystem;

        public string FullPath => Path.Combine(Folder, Name);
    }
}
