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
        {
            var drives = new List<StorageDrive>();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType == DriveType.CDRom || d.DriveType == DriveType.Unknown || d.DriveType == DriveType.NoRootDirectory
                        || !d.IsReady)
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

        private static string KindOf(DriveType type)
            => type == DriveType.Removable ? T("Removable") : type == DriveType.Network ? T("Network drive") : T("Local disk");
    }
}
