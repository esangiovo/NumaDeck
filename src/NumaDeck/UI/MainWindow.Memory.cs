using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Memory and Storage pages.
    internal partial class MainWindow
    {
        private readonly ProcessRam processRam = new ProcessRam();
        private readonly AppMemoryReader appMemory = new AppMemoryReader();
        private MemoryPage memoryPage;
        private StoragePage storagePage;
        private volatile bool isMemoryOpen;

        /// <summary>In bytes; replaced as a whole on each reading.</summary>
        private volatile Dictionary<uint, long> ramByProcess = new Dictionary<uint, long>();

        private void BuildMemoryPage(Panel t)
        {
            memoryPage = new MemoryPage { Dock = DockStyle.Fill };
            memoryPage.RefreshRequested += () => OnBackground(() =>
            {
            });
            memoryPage.DetailsRequested += ShowAppDetails;
            memoryPage.EndRequested += EndApp;
            t.Controls.Add(memoryPage);
        }

        private void BuildStoragePage(Panel t)
        {
            storagePage = new StoragePage { Dock = DockStyle.Fill };
            t.Controls.Add(storagePage);
        }

        /// <summary>Runs in the background, with each reading of the engine. The rest is only for the Memory page.</summary>
        private void ReadMemory(EngineSummary summary)
        {
            ramByProcess = processRam.Read();
            if (!isMemoryOpen)
                return;
            var apps = appMemory.Read(summary.Processes, ramByProcess, hardware.Last, memoryPage.IsGrouped);
            var ram = SystemMemory.Read();
            BeginInvoke((Action)(() => memoryPage.Show(apps, ram, hardware.Last, engine.Gpus)));
        }

        /// <summary>For the map. The space of a drive changes slowly, so it is not read on every cycle.</summary>
        private void ReadDriveSpace()
        {
            const int IntervalSeconds = 30;
            if ((DateTime.Now - driveSpaceReadAt).TotalSeconds < IntervalSeconds)
                return;
            driveSpaceReadAt = DateTime.Now;
            driveSpace = StorageDrive.FindLocal().ConvertAll(x => new KeyValuePair<int, StorageDrive>(PhysicalDisk.NumberOf(x.Path), x));
        }

        private void ShowAppDetails(AppMemory app)
        {
            GoToPage((int)Page.Processes);
            if (app.Pids.Count == 1)
                ShowView(new DrawerView { Pid = app.Pids[0], Name = app.ExeName }, true);
            else
                ShowView(new DrawerView { Name = app.ExeName }, true);
        }

        private void EndApp(AppMemory app)
        {
            bool isWindows = app.Path == null || Engine.IsInside(app.Path, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (MessageBox.Show(this,
                T("End {0} ({1} processes)?\n\nUnsaved work in it is lost.\n\nIt frees {2} of RAM and {3} of card memory.{4}", app.Name,
                    app.Pids.Count, SizeFormat.Format(app.Ram), SizeFormat.Format(app.Vram),
                    isWindows ? T("\n\nIt is part of Windows. The system may be unstable until you restart.") : ""),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            var errors = new List<string>();
            foreach (uint pid in app.Pids)
            {
                string error = EndProcess(pid, app.ExeName);
                if (error != null)
                    errors.Add(error);
            }

            engine.Log.Add(LogKind.General, T("You ended {0} ({1} processes)", app.Name, app.Pids.Count - errors.Count));
            if (errors.Count > 0)
                MessageBox.Show(this, T("Windows did not allow ending it: {0}", errors[0]), Text);
        }

        /// <summary>Returns null if it ended or was already closed.</summary>
        private static string EndProcess(uint pid, string exeName)
        {
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    // The number may already belong to another program.
                    if ((p.ProcessName + ".exe").Equals(exeName, StringComparison.OrdinalIgnoreCase))
                        p.Kill();
                    return null;
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                return null; // Closing one process often closes the others.
            }
            catch (Win32Exception e)
            {
                return e.Message;
            }
        }
    }
}
