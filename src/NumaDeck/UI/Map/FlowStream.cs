using System;
using System.Collections.Generic;
using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// The light that runs along one ribbon. The shape is worked out once; each frame only moves the pattern over it.
    /// </summary>
    internal class FlowStream
    {
        /// <summary>How far the light has gone. It outlives the stream, so the movement goes on when the map is drawn again.</summary>
        internal class Motion
        {
            /// <summary>After this many turns both layers of light are back at the start together.</summary>
            private const int Turns = 20;

            private const double SecondsToChangeSpeed = 0.6;

            public double Distance, Speed, TargetSpeed;

            public void Advance(double seconds)
            {
                Speed += (TargetSpeed - Speed) * Math.Min(1, seconds / SecondsToChangeSpeed);
                Distance = (Distance + Speed * seconds) % (FlowPattern.Length * Turns);
            }
        }

        /// <summary>The second layer is faster, so the light never looks like a moving picture.</summary>
        private const double SecondLayer = 1.35;

        /// <summary>Up to this thickness a single streak fills it, and from the other on all lanes are shown.</summary>
        private const double ThinRibbon = 9, WholeRibbon = 36;

        private readonly List<int> offsets = new List<int>();
        private readonly List<short> positions = new List<short>();
        private readonly List<byte> lanes = new List<byte>(), coverage = new List<byte>();
        private readonly int[] strength = new int[256];
        private readonly int lightRedBlue, lightGreen;
        private readonly Motion motion;
        private byte[] pattern = FlowPattern.Wide;

        /// <param name="load">From 0 to 100: a busy ribbon has more light, and brighter.</param>
        public FlowStream(Color light, double load, Motion motion)
        {
            this.motion = motion;
            lightRedBlue = light.R << 16 | light.B;
            lightGreen = light.G << 8;
            double least = 0.25 * (1 - Math.Min(1, load / 30)), most = 0.62 + 0.2 * Math.Min(1, load / 40);
            for (int i = 0; i < strength.Length; i++)
                strength[i] = (int)(256 * most * Math.Max(0, (i / 255.0 - least) / (1 - least)));
        }

        public int PixelCount => offsets.Count;

        /// <summary>
        /// Straight from start to bend and then curved until the end, like the ribbon. The thickness is vertical, also like it.
        /// </summary>
        /// <param name="size">Size of the picture; the points are relative to it.</param>
        /// <param name="isCovered">True where something else is drawn over the ribbon.</param>
        public void Trace(PointF start, PointF bend, PointF end, float startThickness, float endThickness, Size size, double scale,
            Func<int, int, bool> isCovered)
        {
            double distance = 0, curve = Math.Max(1, end.X - bend.X), whole = Math.Max(1, end.X - start.X), last = start.Y;
            double fade = 14 * scale;
            pattern = Math.Max(startThickness, endThickness) < ThinRibbon * scale ? FlowPattern.Thin : FlowPattern.Wide;
            for (int x = (int)Math.Ceiling(start.X); x < end.X; x++)
            {
                double part = x <= bend.X ? 0 : HeightAt((x - bend.X) / curve);
                double middle = bend.Y + (end.Y - bend.Y) * part, thickness = startThickness + (endThickness - startThickness) * part;
                double slope = Math.Abs(middle - last);
                last = middle;
                distance += Math.Sqrt(1 + slope * slope);
                if (x < 0 || x >= size.Width)
                    continue;
                double visible = Math.Min(1, Math.Min(x - start.X, end.X - x) / fade) * (1 - 0.35 * (x - start.X) / whole);
                AddColumn(x, middle, thickness, Math.Max(1, slope), distance / scale, visible, size, scale, isCovered);
            }
        }

        /// <summary>From 0 to 1, how much of the curve was already climbed at this part of its width.</summary>
        internal static double HeightAt(double x)
        {
            double low = 0, high = 1;
            for (int i = 0; i < 14; i++)
            {
                double u = (low + high) / 2;
                if (1.5 * u * (1 - u) + u * u * u < x)
                    low = u;
                else
                    high = u;
            }

            return low * low * (3 - 2 * low);
        }

        /// <param name="climb">How much the ribbon goes up or down inside this column; it spreads a thin one over more pixels.</param>
        private void AddColumn(int x, double middle, double thickness, double climb, double distance, double visible, Size size,
            double scale, Func<int, int, bool> isCovered)
        {
            const int CenterLane = FlowPattern.Lanes / 2;
            double half = (thickness + climb) / 2, narrow = Math.Min(thickness, climb);
            if (narrow <= 0)
                return;
            // A narrow ribbon only shows the lanes of the middle, so the streaks keep their width.
            double spread = Math.Min(1, thickness / (WholeRibbon * scale)) * (CenterLane - 0.5);
            var position = (short)((long)(distance * FlowPattern.SamplesPerPixel) % FlowPattern.Length);
            for (int y = Math.Max(0, (int)(middle - half)); y <= Math.Min(size.Height - 1, middle + half); y++)
            {
                double away = y + 0.5 - middle, covered = Math.Min(1, (half - Math.Abs(away)) / narrow) * narrow / climb * visible;
                if (covered < 0.02 || isCovered(x, y))
                    continue;
                offsets.Add(y * size.Width + x);
                positions.Add(position);
                lanes.Add((byte)Math.Max(0, Math.Min(FlowPattern.Lanes - 1, CenterLane + away / half * spread)));
                coverage.Add((byte)(covered * 255));
            }
        }

        public void Advance(double seconds) => motion.Advance(seconds);

        private int[] offsetList;
        private short[] positionList;
        private byte[] laneList, coverageList;

        /// <summary>Call after the last ribbon is traced: plain arrays are faster to go through.</summary>
        public FlowStream Close()
        {
            offsetList = offsets.ToArray();
            positionList = positions.ToArray();
            laneList = lanes.ToArray();
            coverageList = coverage.ToArray();
            return this;
        }

        public void AddLight(int[] pixels)
        {
            const int Wrap = FlowPattern.Length - 1;
            var values = pattern;
            int first = (int)motion.Distance, second = (int)(motion.Distance * SecondLayer) + FlowPattern.Length / 3;
            for (int i = 0; i < offsetList.Length; i++)
            {
                int lane = laneList[i], position = positionList[i];
                // The second layer goes through the lanes the other way around.
                int light = values[lane * FlowPattern.Length + (position - first & Wrap)]
                    + values[(FlowPattern.Lanes - 1 - lane) * FlowPattern.Length + (position - second & Wrap)] * 5 / 8;
                int amount = strength[light > 255 ? 255 : light] * coverageList[i] >> 8;
                if (amount == 0)
                    continue;
                int under = pixels[offsetList[i]], rest = 256 - amount;
                pixels[offsetList[i]] = (int)((uint)((under & 0xff00ff) * rest + lightRedBlue * amount) >> 8 & 0xff00ff
                    | (uint)((under & 0xff00) * rest + lightGreen * amount) >> 8 & 0xff00
                    | 0xff000000);
            }
        }
    }
}
