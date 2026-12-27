using System;

namespace NumaDeck
{
    /// <summary>
    /// The current that runs inside the ribbons: streaks of light with a soft tip and a long tail, spread over the width. It repeats itself
    /// without a seam.
    /// </summary>
    internal static class FlowPattern
    {
        /// <summary>Points along the ribbon, 4 for each pixel at 100% so that slow movement does not advance in steps.</summary>
        public const int Length = 2048, SamplesPerPixel = 4;

        /// <summary>Points across the ribbon.</summary>
        public const int Lanes = 64;

        /// <summary>Brightness from 0 to 255, one lane after the other: many thin streaks side by side.</summary>
        public static readonly byte[] Wide = Build(13, 2.9);

        /// <summary>For ribbons with room for a single streak: a few, each as wide as the ribbon.</summary>
        public static readonly byte[] Thin = Build(5, Lanes);

        /// <param name="streaks">How many along the whole length.</param>
        /// <param name="width">Spread of each one over the lanes.</param>
        private static byte[] Build(int streaks, double width)
        {
            var random = new Random(11);
            var light = new double[Length * Lanes];
            for (int i = 0; i < streaks; i++)
            {
                double tip = (i + random.NextDouble()) * Length / streaks;
                double lane = Lanes * (0.12 + 0.76 * random.NextDouble());
                double tail = (38 + 52 * random.NextDouble()) * SamplesPerPixel, front = 5 * SamplesPerPixel;
                double strength = 0.6 + 0.4 * random.NextDouble();
                for (int y = 0; y < Lanes; y++)
                {
                    double across = Math.Exp(-Math.Pow((y - lane) / width, 2) / 2) * strength;
                    for (int x = 0; x < Length; x++)
                    {
                        double behind = (tip - x + Length * 1.5) % Length - Length / 2.0; // Negative in front of the tip.
                        double along = behind < 0 ? Math.Exp(-Math.Pow(behind / front, 2)) : Math.Exp(-Math.Pow(behind / tail, 1.4));
                        light[y * Length + x] += across * along;
                    }
                }
            }

            return Array.ConvertAll(light, x => (byte)(255 * Math.Min(1, x)));
        }
    }
}
