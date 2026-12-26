using System;
using System.Collections.Generic;
using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// Splits an area into rectangles proportional to the sizes, as square as possible ("squarified treemap").
    /// </summary>
    internal static class TreemapLayout
    {
        /// <param name="sizes">Positive sizes, largest first.</param>
        public static RectangleF[] Arrange(IList<long> sizes, RectangleF area)
        {
            var result = new RectangleF[sizes.Count];
            double total = 0;
            foreach (long s in sizes)
                total += s;
            if (total <= 0 || area.Width < 1 || area.Height < 1)
                return result;
            double scale = area.Width * (double)area.Height / total;
            int start = 0;
            while (start < sizes.Count && area.Width > 0.5f && area.Height > 0.5f)
            {
                double sum;
                int end = FindStrip(sizes, start, scale, Math.Min(area.Width, area.Height), out sum);
                area = PlaceStrip(sizes, start, end, scale, sum, area, result);
                start = end;
            }

            return result;
        }

        /// <summary>Adds items to a strip while that makes its rectangles more square.</summary>
        private static int FindStrip(IList<long> sizes, int start, double scale, double side, out double sum)
        {
            double best = double.MaxValue;
            sum = 0;
            int end = start;
            for (; end < sizes.Count; end++)
            {
                double next = sum + sizes[end] * scale;
                double worst = WorstRatio(sizes[start] * scale, sizes[end] * scale, next, side);
                if (end > start && worst > best)
                    break;
                best = worst;
                sum = next;
            }

            return end;
        }

        private static double WorstRatio(double largest, double smallest, double sum, double side)
            => Math.Max(side * side * largest / (sum * sum), sum * sum / (side * side * smallest));

        /// <summary>Fills a column on the left, or a row at the top, and returns the area that is left.</summary>
        private static RectangleF PlaceStrip(IList<long> sizes, int start, int end, double scale, double sum, RectangleF area,
            RectangleF[] result)
        {
            bool isColumn = area.Width >= area.Height;
            float side = isColumn ? area.Height : area.Width, thickness = (float)(sum / side), offset = 0;
            for (int i = start; i < end; i++)
            {
                float length = (float)(sizes[i] * scale / thickness);
                result[i] = isColumn
                    ? new RectangleF(area.X, area.Y + offset, thickness, length)
                    : new RectangleF(area.X + offset, area.Y, length, thickness);
                offset += length;
            }

            return isColumn
                ? new RectangleF(area.X + thickness, area.Y, Math.Max(0, area.Width - thickness), area.Height)
                : new RectangleF(area.X, area.Y + thickness, area.Width, Math.Max(0, area.Height - thickness));
        }
    }
}
