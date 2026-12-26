using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Storage page: drives on the left; folders, programs, largest files and cleanup on the right.
    /// </summary>
    internal class StoragePage : Panel
    {
        private const int DrivesWidth = 230;

        private readonly StorageSession session = new StorageSession();
        private readonly HibernationActions hibernation;
        private readonly StorageView[] views;
        private readonly List<FlatButton> tabs = new List<FlatButton>();
        private readonly UsageCards driveCards = new UsageCards(true);
        private readonly Panel drivePanel = new Panel { AutoScroll = true, BackColor = Theme.Background };
        private readonly Panel viewHost = new Panel { BackColor = Theme.Background };
        private readonly Label status = new Label
        {
            Font = Theme.SmallFont,
            ForeColor = Theme.Muted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };
        private readonly FlatButton analyze, analyzeAgain, chooseFolder;
        private List<StorageDrive> drives = new List<StorageDrive>();
        private int current;

        public StoragePage()
        {
            BackColor = Theme.Background;
            hibernation = new HibernationActions(session);
            hibernation.Changed += FindDrives;
            views = new StorageView[]
            {
                new FoldersView(session, hibernation),
                new ProgramsView(session),
                new LargestFilesView(session),
                new CleanupView(session, hibernation)
            };
            for (int i = 0; i < views.Length; i++)
            {
                int index = i;
                var tab = new FlatButton(views[i].Title, (s, e) => ShowView(index)) { IsTab = true };
                tabs.Add(tab);
                Controls.Add(tab);
                viewHost.Controls.Add(views[i]);
            }

            analyze = new FlatButton("", (s, e) => AnalyzeOrCancel()) { IsPrimary = true };
            analyzeAgain = new FlatButton(T("Read again"), (s, e) => Start(SelectedDrive, true));
            chooseFolder = new FlatButton(T("Choose a folder"), (s, e) => ChooseFolder());
            driveCards.SelectionChanged += UpdateButtons;
            driveCards.Activated += () => Start(SelectedDrive, false);
            drivePanel.Controls.Add(driveCards);
            Controls.AddRange(new Control[] { drivePanel, viewHost, status, analyze, analyzeAgain, chooseFolder });
            session.Status += text => status.Text = text;
            session.Changed += () =>
            {
                UpdateButtons();
                views[current].Open();
            };
            ShowView(0);
        }

        private StorageDrive SelectedDrive
            => driveCards.SelectedIndex >= 0 && driveCards.SelectedIndex < drives.Count ? drives[driveCards.SelectedIndex] : null;

        /// <summary>The page came to the front.</summary>
        public void Open()
        {
            FindDrives();
            views[current].Open();
        }

        /// <param name="path">Such as "C:\"; ignored if there is no such drive.</param>
        public void SelectDrive(string path)
        {
            int index = drives.FindIndex(x => x.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
                driveCards.SelectedIndex = index;
        }

        private void ShowView(int index)
        {
            current = index;
            for (int i = 0; i < views.Length; i++)
            {
                tabs[i].IsActive = i == index;
                tabs[i].Invalidate();
                views[i].Visible = i == index;
            }

            views[index].Open();
        }

        private void FindDrives()
        {
            string selected = SelectedDrive == null ? null : SelectedDrive.Path;
            drives = StorageDrive.FindAll();
            var disks = PhysicalDisk.FindAll();
            driveCards.SetCards(drives.ConvertAll(d => new UsageCard
            {
                Title = d.Name + "  " + d.Label,
                Value = d.UsedPercent.ToString("0") + "%",
                Percent = d.UsedPercent,
                Detail = T("{0} free of {1}", SizeFormat.Format(d.Free), SizeFormat.Format(d.Total)),
                Note = DescribeDisk(disks.Find(x => x.Number == PhysicalDisk.NumberOf(d.Path)))
            }));
            int index = drives.FindIndex(d => d.Path == selected);
            driveCards.SelectedIndex = index >= 0 ? index : FullestDrive();
            Arrange();
            UpdateButtons();
        }

        private static string DescribeDisk(PhysicalDisk disk)
            => disk == null ? "" : disk.Model + (disk.Kind == "" ? "" : ", " + disk.Kind);

        /// <summary>The fullest drive is usually where the problem is.</summary>
        private int FullestDrive()
        {
            int fullest = -1;
            for (int i = 0; i < drives.Count; i++)
            {
                if (fullest < 0 || drives[i].UsedPercent > drives[fullest].UsedPercent)
                    fullest = i;
            }

            return fullest;
        }

        private void UpdateButtons()
        {
            var drive = SelectedDrive;
            var known = drive == null ? null : session.Find(drive.Path);
            analyze.Text = session.IsScanning ? T("Cancel") : drive == null ? T("Analyze")
                : known == null ? T("Analyze {0}", drive.Name) : T("Show {0}", drive.Name);
            analyze.IsPrimary = !session.IsScanning;
            analyze.Enabled = drive != null || session.IsScanning;
            analyzeAgain.Visible = known != null && !session.IsScanning;
            chooseFolder.Enabled = !session.IsScanning;
            analyze.Invalidate();
        }

        private void AnalyzeOrCancel()
        {
            if (session.IsScanning)
                session.Cancel();
            else
                Start(SelectedDrive, false);
        }

        // async void: started by events.
        private async void Start(StorageDrive drive, bool again)
        {
            if (drive == null || session.IsScanning)
                return;
            if (current == Array.FindIndex(views, v => v is CleanupView) || current == Array.FindIndex(views, v => v is ProgramsView))
                ShowView(0);
            await (again ? session.Scan(drive) : session.Open(drive));
        }

        private void ChooseFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = T("Choose the folder to analyze"), ShowNewFolderButton = false })
            {
                if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
                    Start(new StorageDrive { Path = dialog.SelectedPath }, true);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Arrange();
        }

        private void Arrange()
        {
            if (status == null || tabs.Count == 0 || Width == 0)
                return;
            int width = Theme.Px(DrivesWidth), gap = Theme.Px(14), top = Theme.Px(48), buttonHeight = Theme.Px(34), step = Theme.Px(42);
            // From the bottom up; "Read again" is the last one because it is not always there.
            int y = Height - buttonHeight;
            foreach (var b in new[] { chooseFolder, analyze, analyzeAgain })
            {
                b.SetBounds(0, y, width, buttonHeight);
                y -= step;
            }

            drivePanel.SetBounds(0, Theme.Px(4), width, y);
            bool scrolls = driveCards.NeededHeight > drivePanel.Height;
            driveCards.SetBounds(0, 0, scrolls ? width - SystemInformation.VerticalScrollBarWidth : width, driveCards.NeededHeight);
            int x = width + gap;
            foreach (var tab in tabs)
            {
                tab.Location = new Point(x, Theme.Px(4));
                x += tab.Width + Theme.Px(4);
            }

            status.SetBounds(x + gap, Theme.Px(4), Math.Max(10, Width - x - gap), buttonHeight);
            viewHost.SetBounds(width + gap, top, Math.Max(10, Width - width - gap), Math.Max(10, Height - top));
        }
    }
}
