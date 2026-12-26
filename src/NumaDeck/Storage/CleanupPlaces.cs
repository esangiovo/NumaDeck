using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// The places where files usually pile up. They are only measured and opened: NumaDeck deletes nothing.
    /// </summary>
    internal static class CleanupPlaces
    {
        private const int OldDownloadDays = 90;
        private static readonly Guid DownloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private static readonly string Shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO
        {
            public int Size;
            public long Bytes;
            public long Items;
        }

        [DllImport("shell32", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);

        [DllImport("shell32")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        public static List<CleanupPlace> FindAll()
        {
            var places = new List<CleanupPlace>();
            AddWindows(places);
            AddCaches(places);
            AddBrowsers(places);
            AddDownloads(places);
            places.Add(new CleanupPlace
            {
                Title = T("Hibernation file"),
                Description = SystemFile.Describe(SystemFile.HibernationFile).Description,
                Safety = CleanupSafety.Adjust,
                Measure = cancel =>
                {
                    long size = SystemFile.HibernationSize();
                    return new FolderTotal { Bytes = size, Files = size > 0 ? 1 : 0 };
                }
            });
            return places;
        }

        private static CleanupPlace Safe(string title, string description, params string[] folders) => new CleanupPlace
        {
            Title = title,
            Description = description,
            Safety = CleanupSafety.Safe,
            OpenTarget = folders[0],
            Measure = cancel => Sum(cancel, folders)
        };

        private static void AddWindows(List<CleanupPlace> places)
        {
            places.Add(new CleanupPlace
            {
                Title = T("Recycle Bin"),
                Description = T("Files you deleted that can still be recovered. Empty it in the Recycle Bin itself."),
                Safety = CleanupSafety.Review,
                OpenTarget = "shell:RecycleBinFolder",
                Measure = cancel => RecycleBin()
            });
            places.Add(Safe(T("Your temporary files"),
                T("Leftovers of installers and programs. Windows does not let you delete the ones in use."), Path.GetTempPath().TrimEnd('\\')));
            places.Add(Safe(T("Windows temporary files"), T("The system's Temp folder. Disk Cleanup clears it safely."),
                Path.Combine(Windows, "Temp")));
            places.Add(Safe(T("Windows Update downloads"),
                T("Updates already downloaded. Once installed they are no longer needed. Clear them with Disk Cleanup."),
                Path.Combine(Windows, @"SoftwareDistribution\Download")));
            places.Add(Safe(T("Delivery Optimization"),
                T("Cache Windows uses to share updates with other PCs. Disk Cleanup can clear it."),
                Path.Combine(Windows, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache")));
            places.Add(Safe(T("Windows error reports"), T("Records of programs that crashed. They are only used for diagnosis."),
                Path.Combine(Shared, @"Microsoft\Windows\WER"), Path.Combine(Local, @"Microsoft\Windows\WER")));
        }

        private static void AddCaches(List<CleanupPlace> places)
        {
            places.Add(Safe(T("Shader cache"),
                T("Created by games and by the graphics card (DirectX, AMD, NVIDIA). It is created again by itself; the first loading of each game takes longer."),
                Path.Combine(Local, "D3DSCache"), Path.Combine(Local, @"AMD\DxCache"), Path.Combine(Local, @"AMD\DxcCache"),
                Path.Combine(Local, @"AMD\VkCache"), Path.Combine(Local, @"NVIDIA\DXCache"), Path.Combine(Local, @"NVIDIA\GLCache"),
                Path.Combine(Local, @"NVIDIA Corporation\NV_Cache")));
            string explorer = Path.Combine(Local, @"Microsoft\Windows\Explorer");
            places.Add(new CleanupPlace
            {
                Title = T("Explorer thumbnails"),
                Description = T("Previews of pictures and videos. Explorer creates them again when needed."),
                Safety = CleanupSafety.Safe,
                OpenTarget = explorer,
                Measure = cancel => FolderReader.Measure(explorer,
                    f => f.Name.StartsWith("thumbcache_", StringComparison.OrdinalIgnoreCase)
                        || f.Name.StartsWith("iconcache_", StringComparison.OrdinalIgnoreCase),
                    cancel)
            });
        }

        private static void AddBrowsers(List<CleanupPlace> places)
        {
            AddBrowser(places, "Google Chrome", Path.Combine(Local, @"Google\Chrome\User Data"));
            AddBrowser(places, "Microsoft Edge", Path.Combine(Local, @"Microsoft\Edge\User Data"));
            AddBrowser(places, "Brave", Path.Combine(Local, @"BraveSoftware\Brave-Browser\User Data"));
            AddBrowser(places, "Vivaldi", Path.Combine(Local, @"Vivaldi\User Data"));
            AddBrowser(places, "Opera", Path.Combine(Roaming, @"Opera Software\Opera Stable"));
            AddBrowser(places, "Firefox", Path.Combine(Local, @"Mozilla\Firefox\Profiles"));
        }

        private static void AddBrowser(List<CleanupPlace> places, string name, string profiles)
        {
            if (!Directory.Exists(profiles))
                return;
            places.Add(new CleanupPlace
            {
                Title = T("{0} cache", name),
                Description = T("Pages and pictures stored by the browser. Clear it in {0} itself, choosing only cached files, to keep your logins.",
                    name),
                Safety = CleanupSafety.Safe,
                OpenTarget = profiles,
                Measure = cancel => Sum(cancel, BrowserCaches(profiles).ToArray())
            });
        }

        /// <summary>Each browser profile (Default, Profile 1...) has its own cache folders.</summary>
        internal static List<string> BrowserCaches(string profiles)
        {
            var folders = new List<string> { profiles };
            FolderReader.Read(profiles, file =>
            {
            }, folders.Add);
            var caches = new List<string>();
            foreach (var folder in folders)
            {
                foreach (var cache in new[] { "Cache", "Code Cache", "GPUCache", "Service Worker\\CacheStorage", "cache2" })
                    caches.Add(Path.Combine(folder, cache));
            }

            return caches;
        }

        private static void AddDownloads(List<CleanupPlace> places)
        {
            string downloads = DownloadsFolder();
            var limit = DateTime.Now.AddDays(-OldDownloadDays);
            places.Add(new CleanupPlace
            {
                Title = T("Downloads older than {0} days", OldDownloadDays),
                Description = T("Installers, compressed files and videos downloaded long ago. Check before deleting: they may be yours."),
                Safety = CleanupSafety.Review,
                OpenTarget = downloads,
                Measure = cancel => FolderReader.Measure(downloads, f => f.LastWriteTime < limit && f.LastAccessTime < limit, cancel)
            });
        }

        private static FolderTotal Sum(CancellationToken cancel, string[] folders)
        {
            var sum = new FolderTotal();
            foreach (var folder in folders)
            {
                var total = FolderReader.Measure(folder, null, cancel);
                sum.Bytes += total.Bytes;
                sum.Files += total.Files;
            }

            return sum;
        }

        private static FolderTotal RecycleBin()
        {
            var info = new SHQUERYRBINFO { Size = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
            return SHQueryRecycleBin(null, ref info) == 0 ? new FolderTotal { Bytes = info.Bytes, Files = info.Items } : new FolderTotal();
        }

        private static string DownloadsFolder()
        {
            IntPtr path;
            if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out path) != 0)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try
            {
                return Marshal.PtrToStringUni(path);
            }
            finally
            {
                Marshal.FreeCoTaskMem(path);
            }
        }
    }
}
