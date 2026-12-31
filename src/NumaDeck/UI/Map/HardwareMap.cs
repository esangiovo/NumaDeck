using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Live drawing of the PC: RAM, CPUs, graphics cards and programs, linked by ribbons.
    /// </summary>
    internal partial class HardwareMap : Control
    {
        [DllImport("user32")]
        private static extern bool SystemParametersInfo(int a, int b, ref int v, int f);

        /// <summary>
        /// Ribbon that links a CPU to a program or to a card on the map.
        /// </summary>
        private class Ribbon
        {
            public PointF A, BendX, B;
            public float StartThickness, EndThickness;
            public Color C;
            public ProgramCard Program;
            public double Load;
            public string Key;
        }

        /// <summary>
        /// Screen area of one physical core on the hardware map.
        /// </summary>
        private class CoreCell
        {
            public RectangleF Bounds;
            public int Cpu, Index;
        }

        /// <summary>
        /// One row of the program list on the hardware map.
        /// </summary>
        private class MapRow
        {
            public ProgramCard Program;
            public Rectangle Bounds;
            public string Text;
            public bool IsMoreRow, Header;
        }

        private Scene scene = new Scene();
        private DrawingSurface frame;
        private readonly List<Ribbon> ribbons = new List<Ribbon>();
        private readonly List<MapRow> rows = new List<MapRow>();
        private readonly List<KeyValuePair<Rectangle, string>> tipZones = new List<KeyValuePair<Rectangle, string>>();
        private readonly Timer runningTimer = new Timer { Interval = 100 };
        private int hover = -1;

        /// <summary>How long the last drawing took, and the preparation of the movement after it. They hold the window back.</summary>
        public double DrawingMs { get; private set; }
        public double FlowMs { get; private set; }

        /// <summary>Speed of the drawing, for the report.</summary>
        public string SpeedReport => Width + "x" + Height + ", drawing " + DrawingMs.ToString("0.0") + " ms, movement " + FlowMs.ToString("0.0")
            + " ms, each frame " + (flow == null ? 0 : flow.FrameMs).ToString("0.0") + " ms";
        private string focusedRow;
        private readonly DarkToolTip tip;
        public event Action<ProgramCard> ProgramClicked = delegate
        {
        };
        public event Action MoreClicked = delegate
        {
        };
        public event Action<int, int> CoreClicked = delegate
        {
        };
        private readonly List<CoreCell> cells = new List<CoreCell>();
        private int hoverCell = -1;
        public event Action<string> PartClicked = delegate
        {
        };
        /// <summary>Titles of the columns, which put the list in order.</summary>
        private readonly List<KeyValuePair<Rectangle, ProgramOrder>> columnTitles = new List<KeyValuePair<Rectangle, ProgramOrder>>();

        public ProgramOrder Order { get; set; }

        /// <summary>The user clicked the title of a column.</summary>
        public event Action OrderChanged = delegate
        {
        };
        private readonly List<KeyValuePair<Rectangle, string>> hotspots = new List<KeyValuePair<Rectangle, string>>();
        private bool overHotspot; // Hotspots: RAM and cards, which also open details.

        public HardwareMap() : this(AnimationsAreOn())
        {
        }

        /// <param name="isAnimated">Light running along the ribbons.</param>
        internal HardwareMap(bool isAnimated)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw,
                true);
            BackColor = Theme.Background;
            if (isAnimated)
            {
                flow = new FlowRenderer();
                runningTimer.Tick += (s, e) => UpdateRunning();
                runningTimer.Start();
            }

            tip = new DarkToolTip(this);
        }

        private static bool AnimationsAreOn()
        {
            int v = 1;
            try
            {
                SystemParametersInfo(0x1042, 0, ref v, 0);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return v != 0;
        }

        protected override void Dispose(bool d)
        {
            if (d)
            {
                runningTimer.Dispose();
                if (flow != null)
                    flow.Dispose();
                if (frame != null)
                    frame.Dispose();
            }

            base.Dispose(d);
        }

        private static int Px(double v) => (int)Math.Round(v * Theme.Scale);

        private static Color WithAlpha(int a, Color k) => Color.FromArgb(a, k);

        private static Color Mix(Color a, Color b, double f)
        {
            f = Math.Max(0, Math.Min(1, f));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));
        }

        private Color ColorOfCpu(int i) => i >= 0 && i < scene.Cpus.Count && scene.Cpus[i].IsGameCpu ? Theme.GameColor : Theme.AppColor;

        public void SetScene(Scene n)
        {
            scene = n;
            Rebuild();
            if (hover < 0)
                return;
            if (hover >= rows.Count || rows[hover].Program == null && !rows[hover].IsMoreRow)
            {
                hover = -1;
                focusedRow = null;
            }
            else
            {
                string newer = rows[hover].Program == null ? null : rows[hover].Program.Name;
                if (newer == focusedRow)
                    return;
                focusedRow = newer;
            }

            Rebuild();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Rebuild();
        }

        private static string FormatMegabytes(double v) => v >= 1000 ? (v / 1024).ToString("0.0") + " GB" : v.ToString("0") + " MB";

        private static string FormatPercent(double v) => v > 0 && v < 1 ? v.ToString("0.0") + "%" : v.ToString("0") + "%";

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = rows.FindIndex(f => (f.Program != null || f.IsMoreRow) && f.Bounds.Contains(e.Location));
            string d = null;
            if (i >= 0 && rows[i].Program != null)
            {
                var p = rows[i].Program;
                d = (p.Name == "*" ? p.Title : p.Name) + (p.Instances > 1 ? T(", {0} processes", p.Instances) : "")
                    + (p.Ram >= 1 ? T("\nUses {0} of RAM", FormatMegabytes(p.Ram)) : "")
                    + (p.MemoryTotal >= 1 && CloseTo(p) ? T("\nUses {0} of the graphics card memory", FormatMegabytes(p.MemoryTotal)) : "")
                    + "\n" + p.Reason + "\n" + (p.Path ?? (p.Name == "*" ? "" : T("No path")))
                    + (p.Name == "*" ? T("\n\nClick to see which drivers") : p.IsReadOnly ? "" : T("\n\nClick to see the options"));
            }
            else if (i < 0)
            {
                foreach (var z in tipZones)
                {
                    if (z.Key.Contains(e.Location))
                        d = z.Value;
                }
            }

            int k = cells.FindIndex(x => x.Bounds.Contains(e.X, e.Y));
            if (k >= 0)
            {
                var v = scene.Cpus[cells[k].Cpu];
                if (cells[k].Index < v.Tips.Count)
                    d = v.Tips[cells[k].Index];
            }

            if (k != hoverCell)
            {
                hoverCell = k;
                if (i == hover)
                {
                    Cursor = k >= 0 ? Cursors.Hand : Cursors.Default;
                    Rebuild();
                }
            }

            if (i != hover)
            {
                hover = i;
                focusedRow = i >= 0 && rows[i].Program != null ? rows[i].Program.Name : null;
                Cursor = i >= 0 && (rows[i].IsMoreRow || !rows[i].Program.IsReadOnly || rows[i].Program.Name == "*")
                    ? Cursors.Hand
                    : Cursors.Default;
                Rebuild();
            }

            bool tq = i < 0 && k < 0 && (hotspots.Exists(x => x.Key.Contains(e.Location))
                || columnTitles.Exists(x => x.Key.Contains(e.Location)));
            if (tq != overHotspot)
            {
                overHotspot = tq;
                if (i < 0 && k < 0)
                    Cursor = tq ? Cursors.Hand : Cursors.Default;
            }

            tip.Show(d);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hover >= 0 || hoverCell >= 0)
            {
                hover = hoverCell = -1;
                focusedRow = null;
                Rebuild();
            }

            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (hoverCell >= 0 && hoverCell < cells.Count)
                CoreClicked(cells[hoverCell].Cpu, cells[hoverCell].Index);
            else if (hover >= 0 && hover < rows.Count)
            {
                var f = rows[hover];
                if (f.IsMoreRow)
                    MoreClicked();
                else if (!f.Program.IsReadOnly || f.Program.Name == "*")
                    ProgramClicked(f.Program);
            }
            else
            {
                int title = columnTitles.FindIndex(x => x.Key.Contains(e.Location));
                if (title >= 0)
                {
                    // The second click on the same title goes back to the automatic order.
                    Order = Order == columnTitles[title].Value ? ProgramOrder.Automatic : columnTitles[title].Value;
                    Rebuild();
                    OrderChanged();
                }

                int q = hotspots.FindLastIndex(x => x.Key.Contains(e.Location));
                if (q >= 0)
                    PartClicked(hotspots[q].Value);
            }

            base.OnMouseClick(e);
        }

        public static string ShareOf(int a, int b, int q)
        {
            double t = a + b;
            return t == 0 ? "0%" : Math.Round((q == 0 ? a : b) / t * 100) + "%";
        }
    }
}
