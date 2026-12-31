using System;
using System.Collections.Generic;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Details of one disk, opened from the map like the ones of the other parts.
    internal partial class MainWindow
    {
        /// <summary>By number of the disk; null for the ones that do not say. Read when the panel opens.</summary>
        private readonly Dictionary<int, DiskHealth> diskHealth = new Dictionary<int, DiskHealth>();

        private void ShowDisk(DrawerView v, bool isNew)
        {
            int number;
            int.TryParse(v.Part.Substring(4), out number);
            var group = machine.Storage.Find(x => x.Disks.Exists(d => d.Number == number));
            if (group == null)
                return;
            var disk = group.Disks.Find(x => x.Number == number);
            var drives = driveSpace.FindAll(x => x.Key == number).ConvertAll(x => x.Value);
            v.Name = disk.Model;
            if (isNew)
            {
                var actions = new List<FlatButton>();
                if (drives.Count > 0)
                    actions.Add(new FlatButton(T("See what takes up space"), (s, e) => OpenStorage(drives[0].Path)));
                actions.Add(new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
                drawer.SetActions(actions.ToArray());
                ReadDiskHealth(disk);
            }

            drawer.SetHeader(disk.Model, disk.Kind + ", " + SizeFormat.Format(disk.Size), null);
            var o = new DetailsList();
            AddDiskActivity(o, number);
            AddDrives(o, drives);
            AddDiskHealth(o, number);
            AddDiskConnection(o, group);
            AddDiskUsers(o, number);
            drawerItems = o;
            drawer.SetItems(o, isNew);
        }

        private void OpenStorage(string drive)
        {
            GoToPage((int)Page.Storage);
            storagePage.SelectDrive(drive);
        }

        private void ReadDiskHealth(PhysicalDisk disk) => RunInBackground(() =>
        {
            var health = disk.ReadHealth();
            BeginInvoke((Action)(() =>
            {
                diskHealth[disk.Number] = health;
                if (CurrentView != null && CurrentView.Part == "disk" + disk.Number)
                    UpdateDrawer(false);
            }));
        });

        private void AddDiskActivity(DetailsList o, int number)
        {
            var now = hardware.Last;
            double bytes, busy, response;
            Temperature temperature;
            o.Heading(T("Now"));
            now.DiskBytesPerSecond.TryGetValue(number, out bytes);
            o.Pair(T("Reading and writing"), SizeFormat.Format((long)bytes) + "/s");
            var measurement = RecentDiskUse();
            if (now.DiskBusy.TryGetValue(number, out busy))
                o.Pair(T("Disk busy"), FormatPercent(busy) + (measurement != null && measurement.DiskResponseMs.TryGetValue(number, out response)
                    ? T(", answers in {0} ms", response.ToString("0.0")) : ""));
            now.DiskTemperatures.TryGetValue(number, out temperature);
            o.Pair(T("Temperature"), temperature == null ? null : temperature.Text,
                temperature != null && temperature.IsHigh ? Theme.Amber : Theme.Text);
        }

        private void AddDrives(DetailsList o, List<StorageDrive> drives)
        {
            if (drives.Count == 0)
                return;
            o.Heading(T("Space"));
            foreach (var drive in drives)
            {
                string path = drive.Path;
                double percent = drive.Total > 0 ? drive.Used * 100.0 / drive.Total : 0;
                o.Row((drive.Name + " " + drive.Label).Trim(), T("{0} free of {1}", SizeFormat.Format(drive.Free), SizeFormat.Format(drive.Total)),
                    SizeFormat.Percent(percent), Theme.DiskColor, percent, onClick: () => OpenStorage(path));
            }
        }

        private void AddDiskHealth(DetailsList o, int number)
        {
            const int LowLife = 10;
            DiskHealth health;
            if (!diskHealth.TryGetValue(number, out health) || health == null)
                return;
            o.Heading(T("Health"));
            o.Pair(T("Life left"), health.LifeLeft + "%", health.LifeLeft <= LowLife ? Theme.Amber : Theme.Text);
            o.Pair(T("Written since new"), SizeFormat.Format((long)health.Written));
            o.Pair(T("Read since new"), SizeFormat.Format((long)health.Read));
            o.Pair(T("Time turned on"), T("{0} hours", health.HoursOn.ToString("N0")));
            if (health.MediaErrors > 0)
                o.Pair(T("Errors in the data"), health.MediaErrors.ToString("N0"), Theme.Amber);
            if (health.HasWarning)
                o.Paragraph(T("The disk itself warns that something is wrong. Copy what matters to another one."), Theme.Amber);
        }

        private void AddDiskConnection(DetailsList o, StorageGroup group)
        {
            o.Heading(T("Connection"));
            o.Pair(T("Attached to"), group.IsChipset ? "Chipset" + (machine.Chipset == null ? "" : ", " + machine.Chipset)
                : engine.Cpu.SocketMasks.Count > 1 ? "CPU" + group.Cpu : T("Processor"));
            if (group.Controller != null)
                o.Pair(T("Controller"), group.Controller);
            if (group.Lanes <= 0)
                return;
            o.Pair("PCI Express", (group.Generation > 0 ? MachineInfo.FormatGeneration(group.Generation) + " " : "") + "x" + group.Lanes);
            if (group.Generation > 0)
                o.Pair(T("Maximum speed"), T("{0} GB/s", MachineInfo.Bandwidth(group.Lanes, group.Generation).ToString("0.0")));
        }

        private void AddDiskUsers(DetailsList o, int number)
        {
            const double LeastRate = 10 * 1024;
            const int MostUsers = 8;
            var measurement = RecentDiskUse();
            o.Heading(T("Who is using it"));
            var uses = measurement == null ? new List<DiskUse>()
                : measurement.Disks.FindAll(x => x.Disk == number && x.Total / measurement.Seconds >= LeastRate && FindProcess(x.Pid) != null);
            uses.Sort((a, b) => b.Total.CompareTo(a.Total));
            foreach (var use in uses.GetRange(0, Math.Min(MostUsers, uses.Count)))
            {
                var p = FindProcess(use.Pid);
                o.Row(p.Title ?? p.Name, T("Reading {0}/s and writing {1}/s", SizeFormat.Format((long)(use.Read / measurement.Seconds)),
                    SizeFormat.Format((long)(use.Written / measurement.Seconds))), SizeFormat.Format((long)(use.Total / measurement.Seconds)) + "/s",
                    Theme.DiskColor, icon: p.Path ?? "", onClick: () => ShowView(new DrawerView { Pid = p.Pid, Name = p.Name }, true));
            }

            if (uses.Count == 0)
                o.Paragraph(measurement == null ? T("Measuring who is here.") : T("Almost idle in the last measurement."));
        }
    }
}
