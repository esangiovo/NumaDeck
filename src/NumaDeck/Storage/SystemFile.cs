using System;
using System.IO;
using System.Runtime.InteropServices;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// What the hidden system files at the root of a drive are for.
    /// </summary>
    internal class SystemFile
    {
        public const string HibernationFile = "hiberfil.sys";

        [DllImport("kernel32")]
        private static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);

        public string Title, Description;
        public bool IsHibernation;

        /// <summary>Null for an ordinary file.</summary>
        public static SystemFile Describe(string fileName)
        {
            switch (fileName.ToLowerInvariant())
            {
                case HibernationFile:
                    ulong kilobytes;
                    string ram = GetPhysicallyInstalledSystemMemory(out kilobytes)
                        ? T("This PC has {0} of RAM, and Windows normally reserves about 40% of that here.",
                            SizeFormat.Format((long)kilobytes * 1024))
                        : T("Windows normally reserves about 40% of the RAM here.");
                    return new SystemFile
                    {
                        IsHibernation = true,
                        Title = T("Windows hibernation"),
                        Description = T("When the PC hibernates, Windows writes the RAM to this file to continue where it stopped. Fast Startup uses it too. {0} It cannot be deleted by hand: use the buttons.",
                            ram)
                    };
                case "pagefile.sys":
                    return new SystemFile
                    {
                        Title = T("Virtual memory (paging file)"),
                        Description = T("Extension of the RAM on the disk, used when the memory fills up. Do not delete it. Its size is set in Advanced system settings > Performance > Advanced > Virtual memory.")
                    };
                case "swapfile.sys":
                    return new SystemFile
                    {
                        Title = T("Memory of Microsoft Store apps"),
                        Description = T("Used by Windows to suspend Store apps. Usually small; there is nothing to do about it.")
                    };
                case "dumpstack.log":
                case "dumpstack.log.tmp":
                case "memory.dmp":
                    return new SystemFile
                    {
                        Title = T("Windows crash record"),
                        Description = T("Written when Windows crashes (blue screen). A large MEMORY.DMP can be removed with Disk Cleanup.")
                    };
                default:
                    return null;
            }
        }

        /// <summary>Current size of the hibernation file, or 0 if there is none.</summary>
        public static long HibernationSize()
        {
            long size = 0;
            // Listing the folder works even with the file in use, unlike opening it.
            FolderReader.Read(Path.GetPathRoot(Environment.SystemDirectory), file =>
            {
                if (file.Name.Equals(HibernationFile, StringComparison.OrdinalIgnoreCase))
                    size = file.Length;
            }, folder =>
            {
            });
            return size;
        }
    }
}
