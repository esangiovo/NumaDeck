using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Table of objects: each column says how to write, sort and color an item. Click a header to sort.
    /// </summary>
    internal class ItemTable<T> : DarkTable where T : class
    {
        /// <summary>
        /// How one column shows an item.
        /// </summary>
        public class Column
        {
            public Func<T, string> Text;

            /// <summary>Value used to sort; the text if null.</summary>
            public Func<T, IComparable> Key;

            /// <summary>Share from 0 to 1, drawn as a bar behind the text.</summary>
            public Func<T, double> Bar;

            public Func<T, Color> Color;
        }

        private readonly List<Column> columns = new List<Column>();
        private List<T> items = new List<T>();
        private bool isUpdating;

        public event Action<T> SelectionChanged = delegate
        {
        };
        public event Action<T> Activated = delegate
        {
        };

        /// <summary>Tells whether an item of a new list is the same as before, to keep it selected.</summary>
        public Func<T, T, bool> IsSame = ReferenceEquals;

        public T SelectedItem
        {
            get
            {
                return SelectedIndices.Count == 0 || SelectedIndices[0] >= items.Count ? null : items[SelectedIndices[0]];
            }
        }

        public List<T> Rows => items;

        public ItemTable()
        {
            RetrieveVirtualItem += (s, e) => e.Item = CreateRow(e.ItemIndex);
            SelectedIndexChanged += (s, e) =>
            {
                if (!isUpdating)
                    SelectionChanged(SelectedItem);
            };
            DoubleClick += (s, e) => Activate();
            ColumnClick += (s, e) => SortBy(e.Column);
        }

        public void AddColumn(string title, int width, Func<T, string> text, Func<T, IComparable> key = null, Func<T, double> bar = null,
            Func<T, Color> color = null)
        {
            columns.Add(new Column { Text = text, Key = key, Bar = bar, Color = color });
            Columns.Add(title, Theme.Px(width));
        }

        public void Activate()
        {
            if (SelectedItem != null)
                Activated(SelectedItem);
        }

        /// <summary>Numbers start from the largest; texts, from A.</summary>
        public void SortBy(int column)
        {
            IsDescending = SortColumn == column ? !IsDescending : columns[column].Key != null;
            SortColumn = column;
            SetItems(items);
            Invalidate(true);
        }

        public void SetItems(List<T> list)
        {
            var selected = SelectedItem;
            items = new List<T>(list);
            if (SortColumn >= 0)
                Sort(items, columns[SortColumn], IsDescending);
            isUpdating = true;
            VirtualListSize = items.Count;
            int index = selected == null ? -1 : items.FindIndex(x => IsSame(x, selected));
            SelectedIndices.Clear();
            if (index >= 0)
                SelectedIndices.Add(index);
            isUpdating = false;
            Invalidate();
            StretchColumn();
            if (selected != null)
                SelectionChanged(SelectedItem);
        }

        /// <summary>Equal items keep their order.</summary>
        private static void Sort(List<T> list, Column column, bool isDescending)
        {
            var order = new Dictionary<T, int>();
            for (int i = 0; i < list.Count; i++)
                order[list[i]] = i;
            list.Sort((a, b) =>
            {
                int c = column.Key != null
                    ? Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b))
                    : string.Compare(column.Text(a), column.Text(b), StringComparison.CurrentCultureIgnoreCase);
                return c == 0 ? order[a].CompareTo(order[b]) : isDescending ? -c : c;
            });
        }

        public void Select(T item)
        {
            int index = items.IndexOf(item);
            isUpdating = true;
            SelectedIndices.Clear();
            isUpdating = false;
            if (index < 0)
                return;
            SelectedIndices.Add(index);
            EnsureVisible(index);
        }

        private ListViewItem CreateRow(int index)
        {
            var cells = new string[columns.Count];
            if (index >= items.Count)
                return new ListViewItem(cells);
            for (int i = 0; i < cells.Length; i++)
                cells[i] = columns[i].Text(items[index]) ?? "";
            var row = new ListViewItem(cells) { UseItemStyleForSubItems = false };
            for (int i = 0; i < cells.Length; i++)
                row.SubItems[i].ForeColor = columns[i].Color != null ? columns[i].Color(items[index]) : i == 0 ? Theme.Text : Theme.Muted;
            return row;
        }

        protected override void DrawBehindText(DrawListViewSubItemEventArgs e)
        {
            var bar = columns[e.ColumnIndex].Bar;
            if (bar == null || e.ItemIndex >= items.Count)
                return;
            double share = Math.Max(0, Math.Min(1, bar(items[e.ItemIndex])));
            var area = new Rectangle(e.Bounds.X + Theme.Px(2), e.Bounds.Y + Theme.Px(3), e.Bounds.Width - Theme.Px(6),
                e.Bounds.Height - Theme.Px(6));
            area.Width = (int)(area.Width * share);
            Theme.FillRounded(e.Graphics, area, Theme.Px(3), Theme.Bar);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
                Activate();
            base.OnKeyDown(e);
        }
    }
}
