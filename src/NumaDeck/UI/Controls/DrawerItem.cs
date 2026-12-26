using System;
using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// One item of the details drawer.
    /// </summary>
    internal class DrawerItem
    {
        public BlockKind Kind;
        public string A, B, C, Icon;
        public double Percent = -1;
        public Color Color = Theme.Text;
        public Action OnClick;
        public double[] Values, Highlight;
        public int Height;
    }
}
