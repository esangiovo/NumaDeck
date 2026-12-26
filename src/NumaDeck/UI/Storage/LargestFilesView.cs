using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Largest files tab: the largest files of the drive on screen, by type.
    /// </summary>
    internal class LargestFilesView : StorageView
    {
        private const int MaxFiles = 200;

        private readonly ItemTable<FileEntry> table = new ItemTable<FileEntry> { Dock = DockStyle.Fill };
        private readonly MessageView message = new MessageView();
        private readonly DropDown category = new DropDown(Theme.Px(220)) { Margin = new Padding(0, Theme.Px(1), Theme.Px(12), 0) };
        private readonly Label summary;
        private ScanResult shown;
        private long largest = 1;

        public LargestFilesView(StorageSession session) : base(session)
        {
            table.AddColumn(T("File"), 280, x => x.Name);
            table.AddColumn(T("Size"), 110, x => SizeFormat.Format(x.Size), x => x.Size, x => (double)x.Size / largest, x => Theme.Text);
            table.AddColumn(T("Type"), 160, x => FileCategories.NameOf(FileCategories.Of(x)));
            table.AddColumn(T("Folder"), 400, x => x.Folder);
            table.SelectionChanged += Select;
            table.Activated += x => ShowInExplorer(x.FullPath);
            var toolbar = CreateToolbar();
            AddLabel(toolbar, T("Type"), 42);
            foreach (var c in FileCategories.Everything)
                category.Items.Add(FileCategories.NameOf(c));
            category.SelectedIndex = 0;
            category.SelectedIndexChanged += (s, e) => ShowList();
            toolbar.Controls.Add(category);
            summary = AddLabel(toolbar, "", 600);
            Controls.Add(table);
            Controls.Add(message);
            Controls.Add(CreateGap());
            Controls.Add(Details);
            Controls.Add(toolbar);
            Select(null);
        }

        public override string Title => T("Largest files");

        public override void Open()
        {
            bool hasScan = Session.Current != null;
            table.Visible = hasScan;
            message.Visible = !hasScan;
            message.SetMessage(T("No drive read yet"), T("Choose a drive on the left and click Analyze."));
            if (hasScan && shown != Session.Current)
                ShowList();
        }

        // async void: started by events. Goes through every folder of the scan, so it does not run on the window's thread.
        private async void ShowList()
        {
            var scan = shown = Session.Current;
            if (scan == null)
                return;
            int chosen = category.SelectedIndex;
            var files = await Task.Run(() => scan.LargestOf(FileCategories.Everything[chosen], MaxFiles));
            if (scan != shown || chosen != category.SelectedIndex)
                return;
            long total = 0;
            files.ForEach(f => total += f.Size);
            largest = files.Count > 0 ? Math.Max(1, files[0].Size) : 1;
            table.SetItems(files);
            Select(table.SelectedItem);
            summary.Text = files.Count == 0
                ? T("No file of this type in {0}", scan.Root.FullPath)
                : T("The {0} largest in {1}, {2} together", files.Count, scan.Root.FullPath, SizeFormat.Format(total));
        }

        private void Select(FileEntry file)
        {
            if (file == null)
            {
                Details.SetText(T("Choose a file"), T("Double click shows it in Explorer. NumaDeck deletes nothing."));
                Details.SetButtons();
                return;
            }

            var system = SystemFile.Describe(file.Name);
            Details.SetText(file.Name, system == null ? file.FullPath : system.Description);
            Details.SetButtons(OpenButton(file.FullPath), CopyButton(file.FullPath));
        }
    }
}
