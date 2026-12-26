using System;
using System.Collections.Generic;
using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// One item of a <see cref="DetailsView"/>.
    /// </summary>
    internal class DrawerItem
    {
        public BlockKind Kind;
        public string A, B, C, Icon;
        public double Percent = -1;
        public Color Color = Theme.Text;
        public Action OnClick;
        public double[] Values, Highlight;
        public List<CpuFeature> Chips;
        public int Height;
    }
}
