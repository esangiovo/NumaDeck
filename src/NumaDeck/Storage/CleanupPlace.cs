using System;
using System.Threading;

namespace NumaDeck
{
    internal enum CleanupSafety
    {
        /// <summary>Windows or the program creates again whatever it needs.</summary>
        Safe,

        /// <summary>May hold files that belong to the user.</summary>
        Review,

        /// <summary>Has its own controls, such as hibernation.</summary>
        Adjust
    }

    /// <summary>
    /// A place where files pile up, with the way to measure it.
    /// </summary>
    internal class CleanupPlace
    {
        public string Title, Description;
        public CleanupSafety Safety;

        /// <summary>Folder or shell address that shows the files; null if there is none.</summary>
        public string OpenTarget;

        public Func<CancellationToken, FolderTotal> Measure;

        /// <summary>Null while it is being measured.</summary>
        public FolderTotal Total;

        public long Bytes => Total == null ? 0 : Total.Bytes;
    }
}
