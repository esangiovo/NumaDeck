using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Items of the details drawer, with one method for each kind of item.
    /// </summary>
    internal class DetailsList : List<DrawerItem>
    {
        /// <summary>The whole list as text, for the clipboard.</summary>
        public string ToText()
        {
            var text = new StringBuilder();
            foreach (var p in this)
            {
                if (p.Kind == BlockKind.Heading)
                    text.AppendLine().AppendLine(p.A + (p.B == null ? "" : " (" + p.B + ")"));
                else if (p.Kind == BlockKind.Pair)
                    text.AppendLine("  " + p.A + ": " + p.B);
                else if (p.Kind == BlockKind.Row)
                    text.AppendLine("  " + p.C + "  " + p.A + ", " + p.B);
                else if (p.Kind == BlockKind.Chips)
                    text.AppendLine("  " + p.A);
            }

            return text.ToString();
        }

        /// <summary>Section title, with an optional note on the right.</summary>
        public void Heading(string title, string note = null)
        {
            Add(new DrawerItem { Kind = BlockKind.Heading, A = title, B = note });
        }

        /// <summary>Name and value. Skipped when the value is unknown.</summary>
        public void Pair(string name, string value, Color? color = null)
        {
            if (!string.IsNullOrEmpty(value))
                Add(new DrawerItem { Kind = BlockKind.Pair, A = name, B = value, Color = color ?? Theme.Text });
        }

        /// <summary>Paragraph.</summary>
        public void Paragraph(string text, Color? color = null)
        {
            Add(new DrawerItem { Kind = BlockKind.Text, A = text, Color = color ?? Theme.Text });
        }

        /// <summary>Line with a title, a smaller text below, a value on the right and, if there is a percent, a bar.</summary>
        public void Row(string title, string subtitle, string value, Color? color = null, double percent = -1, string icon = null,
            Action onClick = null)
        {
            Add(new DrawerItem { Kind = BlockKind.Row, A = title, B = subtitle, C = value, Color = color ?? Theme.Text, Percent = percent,
                Icon = icon, OnClick = onClick });
        }

        /// <summary>Short names side by side, dimmed when absent. Only the present ones are copied as text.</summary>
        public void ChipsOf(List<CpuFeature> chips)
        {
            if (chips.Count > 0)
                Add(new DrawerItem { Kind = BlockKind.Chips, Chips = chips,
                    A = string.Join(", ", chips.FindAll(x => x.IsPresent).ConvertAll(x => x.Name)) });
        }

        /// <summary>One square for each value, brighter for larger ones.</summary>
        public void Grid(double[] values, double[] highlight)
        {
            Add(new DrawerItem { Kind = BlockKind.CoreGrid, Values = values, Highlight = highlight });
        }
    }
}
