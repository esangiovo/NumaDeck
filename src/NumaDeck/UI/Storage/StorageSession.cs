using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// What the tabs of the Storage page share: the scan on screen, the one in progress and the ones already made.
    /// Used only from the window's thread.
    /// </summary>
    internal class StorageSession
    {
        private readonly Dictionary<string, ScanResult> finished = new Dictionary<string, ScanResult>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource cancellation;

        /// <summary>Scan on screen; null before the first one.</summary>
        public ScanResult Current { get; private set; }

        /// <summary>Scan in progress; null if there is none.</summary>
        public DiskScanner Running { get; private set; }

        /// <summary>Drive or folder being read.</summary>
        public StorageDrive Target { get; private set; }

        /// <summary>Why the last scan did not finish; null if it did.</summary>
        public string Error { get; private set; }

        public bool IsScanning => Running != null;

        /// <summary>A scan started, finished, failed or was replaced on screen.</summary>
        public event Action Changed = delegate
        {
        };

        /// <summary>Short text for the status line.</summary>
        public event Action<string> Status = delegate
        {
        };

        public void Report(string text)
        {
            Status(text);
        }

        /// <summary>Scan of a drive already made in this session, or null.</summary>
        public ScanResult Find(string path)
        {
            ScanResult result;
            return finished.TryGetValue(path, out result) ? result : null;
        }

        /// <summary>Shows a drive already read; reads it if it was not.</summary>
        public async Task Open(StorageDrive drive)
        {
            var known = Find(drive.Path);
            if (known == null)
            {
                await Scan(drive);
                return;
            }

            if (IsScanning || known == Current)
                return;
            Error = null;
            Current = known;
            Changed();
        }

        /// <summary>Reads a drive or folder, even if it was read before.</summary>
        public async Task Scan(StorageDrive drive)
        {
            if (IsScanning)
                return;
            using (cancellation = new CancellationTokenSource())
            {
                Error = null;
                Target = drive;
                var scanner = Running = new DiskScanner(cancellation.Token);
                Changed();
                ScanResult result = null;
                try
                {
                    result = await Task.Run(() => scanner.Scan(drive.Path));
                }
                catch (Exception e) when (DiskScanner.IsCancellation(e))
                {
                    Error = T("Canceled");
                }

                Running = null;
                if (result != null)
                {
                    finished[drive.Path] = result;
                    Current = result;
                }
            }

            cancellation = null;
            Changed();
        }

        public void Cancel()
        {
            if (cancellation != null)
                cancellation.Cancel();
        }
    }
}
