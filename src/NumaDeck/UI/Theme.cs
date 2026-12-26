using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Colors, fonts and drawing helpers.
    /// </summary>
    internal static class Theme
    {
        // Colors of a motherboard: petrol solder mask, metal traces and contacts.
        public static readonly Color Background = Color.FromArgb(15, 25, 28), Panel = Color.FromArgb(23, 36, 41),
            Raised = Color.FromArgb(34, 52, 58), Hover = Color.FromArgb(46, 68, 76), Line = Color.FromArgb(44, 66, 73),
            Text = Color.FromArgb(234, 242, 242), Muted = Color.FromArgb(152, 176, 180), Metal = Color.FromArgb(150, 128, 78),
            GameColor = Color.FromArgb(105, 219, 142), AppColor = Color.FromArgb(104, 178, 255),
            VideoColor = Color.FromArgb(255, 138, 112), DiskColor = Color.FromArgb(188, 164, 240),
            Amber = Color.FromArgb(246, 200, 88), Red = Color.FromArgb(248, 112, 112),
            Bar = Color.FromArgb(38, 84, 98); // Behind the text of a table cell.
        public static float Scale = 1;

        public static int Px(int v) => (int)Math.Round(v * Scale);

        public static readonly Font NormalFont = new Font("Segoe UI", 9.5f), SmallFont = new Font("Segoe UI", 8.5f),
            StrongFont = new Font("Segoe UI Semibold", 9.5f), LargeFont = new Font("Segoe UI Semibold", 15f),
            MediumFont = new Font("Segoe UI Semibold", 11.5f), GpuFont = NumericFont(17f), NumberFont = NumericFont(19f),
            SmallNumberFont = NumericFont(11.5f);

        private static Font NumericFont(float t)
        {
            var f = new Font("Bahnschrift", t);
            return f.Name == "Bahnschrift" ? f : new Font("Segoe UI Semibold", t);
        }

        public const TextFormatFlags LeftAlign = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine,
            RightAlign = TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine,
            CenterAlign = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

        public static void DrawText(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags k)
        {
            TextRenderer.DrawText(g, t ?? "", f, r, c, k);
        }

        public static int MeasureWidth(string t, Font f)
            => TextRenderer.MeasureText(t, f, new Size(4000, 100), TextFormatFlags.NoPadding).Width;

        public static GraphicsPath RoundedPath(Rectangle r, int d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, Rectangle r, int radius, Color c)
        {
            if (r.Width < 2 || r.Height < 2)
                return;
            var m = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = RoundedPath(r, Math.Min(radius * 2, Math.Min(r.Width, r.Height) - 1)))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
            g.SmoothingMode = m;
        }

        public static Color ColorOf(string s)
        {
            if (s == T("Confirmed") || s == T("Compiling"))
                return GameColor;
            if (s == T("Misplaced") || s == T("Contested") || s == T("Blocked"))
                return Amber;
            return Muted;
        }

        public static void UseDarkFrame(Control c, string which)
        {
            try
            {
                NativeMethods.SetWindowTheme(c.Handle, which, null);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        public static void EnableDoubleBuffer(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(c, true, null);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        private static readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        private const int LargeIconSize = 128;

        public static Bitmap LoadIcon(string path)
        {
            if (path == null)
                return null;
            Bitmap b;
            if (icons.TryGetValue(path, out b))
                return b;
            try
            {
                using (var i = Icon.ExtractAssociatedIcon(path))
                    b = i == null ? null : i.ToBitmap();
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                b = null;
            }

            icons[path] = b;
            return b;
        }

        /// <summary>The icon of a program in a size good for enlarging; null if there is no program.</summary>
        public static Bitmap LoadLargeIcon(string path)
        {
            if (path == null)
                return null;
            string key = path + "|large";
            Bitmap picture;
            if (icons.TryGetValue(key, out picture))
                return picture;
            var handles = new IntPtr[1];
            var ids = new uint[1];
            if (NativeMethods.PrivateExtractIcons(path, 0, LargeIconSize, LargeIconSize, handles, ids, 1, 0) == 1 && handles[0] != IntPtr.Zero)
            {
                using (var icon = Icon.FromHandle(handles[0]))
                    picture = icon.ToBitmap();
                NativeMethods.DestroyIcon(handles[0]);
            }

            icons[key] = picture;
            return picture;
        }

        public static void DrawIcon(Graphics g, string path, string name, Rectangle r)
        {
            var b = LoadIcon(path);
            if (b != null)
            {
                var m = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(b, r);
                g.InterpolationMode = m;
                return;
            }

            FillRounded(g, r, Px(4), Raised);
            DrawText(g, name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?", SmallFont, r, Muted,
                CenterAlign | TextFormatFlags.NoPadding);
        }
    }
}
