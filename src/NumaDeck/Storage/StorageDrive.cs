using System;
using System.Collections.Generic;
using System.IO;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A drive, or a folder the user chose, that can be scanned.
    /// </summary>
    internal class StorageDrive
    {
        public string Path, Label = "";
        public long Total, Free;

        public long Used => Total - Free;
        public double UsedPercent => Total > 0 ? Used * 100.0 / Total : 0;

        /// <summary>"C:" for a drive; the whole path for a folder.</summary>
        public string Name => Path.TrimEnd('\\');

        public static List<StorageDrive> FindAll()
            => FindAll(type => type != DriveType.CDRom && type != DriveType.Unknown && type != DriveType.NoRootDirectory);

        private static List<StorageDrive> FindAll(Predicate<DriveType> accepts)
        {
            var drives = new List<StorageDrive>();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!accepts(d.DriveType) || !d.IsReady)
                        continue;
                    drives.Add(new StorageDrive
                    {
                        Path = d.RootDirectory.FullName,
                        Label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? KindOf(d.DriveType) : d.VolumeLabel,
                        Total = d.TotalSize,
                        Free = d.TotalFreeSpace
                    });
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Unplugged while being read, or locked by BitLocker.
                    Suppressed.Note(e);
                }
            }

            return drives;
        }

        /// <summary>Without network drives, which may take long to answer.</summary>
        public static List<StorageDrive> FindLocal() => FindAll(type => type == DriveType.Fixed || type == DriveType.Removable);

        private static string KindOf(DriveType type)
            => type == DriveType.Removable ? T("Removable") : type == DriveType.Network ? T("Network drive") : T("Local disk");
    }
}
