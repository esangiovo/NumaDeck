using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Folders tab: map and list of what takes up space, one folder at a time.
    /// </summary>
    internal class FoldersView : StorageView
    {
        private const int MaxCrumbs = 6;

        private readonly HibernationActions hibernation;
        private readonly FlowLayoutPanel crumbs = CreateToolbar();
        private readonly Panel body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
        private readonly Panel gap = CreateGap();
        private readonly Treemap map = new Treemap();
        private readonly ItemTable<FolderItem> table = new ItemTable<FolderItem>();
        private readonly MessageView message = new MessageView();
        private readonly Timer progress = new Timer { Interval = 200 };
        private DirectoryNode folder;
        private ScanResult shown;

        public FoldersView(StorageSession session, HibernationActions hibernationActions) : base(session)
        {
            hibernation = hibernationActions;
            table.AddColumn(T("Name"), 230, x => x.Note == null ? x.Name : x.Name + "  (" + x.Note + ")", null, null,
                x => x.Node == null ? Theme.Muted : Theme.Text);
            table.AddColumn(T("Size"), 90, x => SizeFormat.Format(x.Size), x => x.Size, x => x.Percent / 100, x => Theme.Text);
            table.AddColumn(T("Share"), 70, x => SizeFormat.Percent(x.Percent), x => x.Size);
            table.AddColumn(T("Files"), 80, x => SizeFormat.Count(x.FileCount), x => x.FileCount);
            table.SelectionChanged += Select;
            table.Activated += OpenItem;
            table.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Back)
                    GoUp();
            };
            map.Selected += item =>
            {
                table.Select(item);
                Select(item);
            };
            map.Activated += OpenItem;
            body.Controls.Add(map);
            body.Controls.Add(table);
            body.Resize += (s, e) => ArrangeBody();
            Controls.Add(body);
            Controls.Add(message);
            Controls.Add(gap);
            Controls.Add(Details);
            Controls.Add(crumbs);
            progress.Tick += (s, e) => ShowProgress();
        }

        public override string Title => T("Folders");

        private void ArrangeBody()
        {
            int half = (body.Width - Px(10)) / 2;
            map.SetBounds(0, 0, half, body.Height);
            table.SetBounds(half + Px(10), 0, body.Width - half - Px(10), body.Height);
        }

        public override void Open()
        {
            progress.Enabled = Session.IsScanning;
            bool hasFolder = !Session.IsScanning && Session.Current != null;
            body.Visible = Details.Visible = crumbs.Visible = gap.Visible = hasFolder;
            message.Visible = !hasFolder;
            if (Session.IsScanning)
                ShowProgress();
            else if (!hasFolder)
                message.SetMessage(T("Where did the space go?"),
                    Session.Error ?? T("Choose a drive on the left and click Analyze. The larger blocks are what takes up the most space."));
            else if (shown != Session.Current)
                ShowScan();
        }

        /// <summary>After reading again, returns to the folder that was on screen.</summary>
        private void ShowScan()
        {
            shown = Session.Current;
            var same = folder == null ? null : shown.Root.Find(folder.FullPath);
            Show(same ?? shown.Root);
            Session.Report(T("{0} files in {1} folders, read at {2} in {3} s{4}", SizeFormat.Count(shown.Root.TotalFileCount),
                SizeFormat.Count(shown.FolderCount), shown.When.ToString("HH:mm"), shown.Duration.TotalSeconds.ToString("0.0"),
                shown.DeniedFolders > 0 ? T(", {0} without access", SizeFormat.Count(shown.DeniedFolders)) : ""));
        }

        private void ShowProgress()
        {
            var scanner = Session.Running;
            if (scanner == null)
                return;
            long used = Session.Target.Used;
            message.SetMessage(T("Reading {0}", Session.Target.Name),
                T("{0} in {1} files\n{2}", SizeFormat.Format(scanner.BytesScanned), SizeFormat.Count(scanner.FilesScanned),
                    scanner.CurrentPath),
                used > 0 ? Math.Min(99, scanner.BytesScanned * 100.0 / used) : -1);
        }

        private void Show(DirectoryNode node, DirectoryNode cameFrom = null)
        {
            folder = node;
            var items = FolderItem.ListOf(node);
            table.SetItems(items);
            map.SetItems(items);
            ShowCrumbs();
            var first = cameFrom == null ? null : items.Find(x => x.Node == cameFrom);
            first = first ?? (items.Count > 0 ? items[0] : null);
            table.Select(first);
            Select(first);
        }

        private void OpenItem(FolderItem item)
        {
            if (item.Node != null)
                Show(item.Node);
            else
                ShowInExplorer(item.Path);
        }

        private void GoUp()
        {
            if (folder != null && folder.Parent != null)
                Show(folder.Parent, folder);
        }

        /// <summary>Path of the folder, one button for each level. Long paths lose the middle levels.</summary>
        private void ShowCrumbs()
        {
            var path = new List<DirectoryNode>();
            for (var node = folder; node != null; node = node.Parent)
                path.Insert(0, node);
            if (path.Count > MaxCrumbs)
                path.RemoveRange(1, path.Count - MaxCrumbs);
            crumbs.SuspendLayout();
            while (crumbs.Controls.Count > 0)
                crumbs.Controls[0].Dispose();
            foreach (var node in path)
            {
                var target = node;
                AddButton(crumbs, node.Parent == null ? node.Name.TrimEnd('\\') : node.Name, () => Show(target)).IsTab = true;
            }

            ((FlatButton)crumbs.Controls[crumbs.Controls.Count - 1]).IsActive = true;
            crumbs.ResumeLayout();
        }

        private void Select(FolderItem item)
        {
            map.SelectedItem = item;
            if (item == null)
            {
                Details.SetText(folder.FullPath, T("This folder is empty."));
                Details.SetButtons();
                return;
            }

            Details.SetText(item.System == null ? item.Name : item.System.Title + " (" + item.Name + ")",
                item.System != null ? item.System.Description
                    : T("{0}, {1} of this folder, {2} files\n{3}", SizeFormat.Format(item.Size), SizeFormat.Percent(item.Percent),
                        SizeFormat.Count(item.FileCount), item.Path));
            var buttons = new List<FlatButton>();
            if (item.Node != null)
                buttons.Add(new FlatButton(T("Open folder here"), (s, e) => OpenItem(item)) { IsPrimary = true });
            if (item.System != null && item.System.IsHibernation)
                buttons.AddRange(hibernation.CreateButtons());
            buttons.Add(OpenButton(item.Path));
            buttons.Add(CopyButton(item.Path));
            Details.SetButtons(buttons.ToArray());
        }
    }
}
