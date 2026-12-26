using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// Removes the background of a product photo: learns the colors of the border, erases what is connected to it with those
    /// colors and keeps only the largest piece.
    /// </summary>
    internal class PhotoCutout
    {
        private const int Opaque = 255 << 24, MinimumSize = 40;

        private readonly int width, height, count;
        private readonly int[] pixels;

        private PhotoCutout(Bitmap photo)
        {
            width = photo.Width;
            height = photo.Height;
            count = width * height;
            pixels = new int[count];
            var data = photo.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(data.Scan0, pixels, 0, count);
            photo.UnlockBits(data);
        }

        /// <summary>
        /// Returns the cropped card. If the result does not look like a card, returns the photo as it came.
        /// Otherwise the original photo is disposed.
        /// </summary>
        public static Bitmap Apply(Bitmap photo)
        {
            if (photo.Width < MinimumSize || photo.Height < MinimumSize)
                return photo;
            var result = new PhotoCutout(photo).Cut();
            if (result == null)
                return photo;
            photo.Dispose();
            return result;
        }

        private Bitmap Cut()
        {
            bool isFlat;
            var background = FindBackground(out isFlat);
            var shape = Array.ConvertAll(background, x => !x);
            // An uneven background leaves more stray pixels behind.
            int passes = isFlat ? 1 : 2;
            for (int i = 0; i < passes; i++)
                shape = Morph(shape, false);
            for (int i = 0; i < passes; i++)
                shape = Morph(shape, true);
            var card = LargestPiece(shape);
            // Filling from the border keeps the holes inside the card, such as white fans.
            var outside = FillFromBorder(i => !card[i]);
            int filled;
            var bounds = BoundsOf(outside, out filled);
            if (filled == 0)
                return null;
            double size = filled / (double)count, solidity = filled / ((double)bounds.Width * bounds.Height);
            if (size < 0.06 || size > 0.93 || solidity < 0.4)
                return null;
            Erase(outside);
            return Crop(bounds);
        }

        private bool[] FindBackground(out bool isFlat)
        {
            int transparent = 0;
            foreach (int c in pixels)
            {
                if (IsTransparent(c))
                    transparent++;
            }

            isFlat = true;
            if (transparent > count / 20)
                return Array.ConvertAll(pixels, IsTransparent);
            var border = BorderPixels();
            var median = MedianColor(border);
            isFlat = border.FindAll(c => Distance(c, median) < 20).Count > border.Count * 0.85;
            if (isFlat)
                return FillFromBorder(i => Distance(pixels[i], median) < 30);
            var common = CommonColors(border);
            return FillFromBorder(i => common[ColorBin(pixels[i])]);
        }

        private static bool IsTransparent(int c) => (c >> 24 & 255) < 40;

        private static int Red(int c) => c >> 16 & 255;

        private static int Green(int c) => c >> 8 & 255;

        private static int Blue(int c) => c & 255;

        private static int Distance(int a, int b)
            => Math.Max(Math.Abs(Red(a) - Red(b)), Math.Max(Math.Abs(Green(a) - Green(b)), Math.Abs(Blue(a) - Blue(b))));

        /// <summary>One of 4096 groups of similar colors: 16 levels for each channel.</summary>
        private static int ColorBin(int c) => Red(c) >> 4 << 8 | Green(c) >> 4 << 4 | Blue(c) >> 4;

        private List<int> BorderPixels()
        {
            int thickness = Math.Max(2, Math.Min(width, height) / 60);
            var border = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int x = i % width, y = i / width;
                if (y < thickness || y >= height - thickness || x < thickness || x >= width - thickness)
                    border.Add(pixels[i]);
            }

            return border;
        }

        private static int MedianColor(List<int> colors)
        {
            Func<Func<int, int>, int> median = channel =>
            {
                var values = colors.ConvertAll(c => channel(c));
                values.Sort();
                return values[values.Count / 2];
            };
            return Opaque | median(Red) << 16 | median(Green) << 8 | median(Blue);
        }

        /// <summary>Groups of colors that show up often on the border, plus their neighbors.</summary>
        private static bool[] CommonColors(List<int> border)
        {
            var histogram = new int[4096];
            foreach (int c in border)
                histogram[ColorBin(c)]++;
            var common = new bool[4096];
            for (int bin = 0; bin < 4096; bin++)
            {
                if (histogram[bin] <= border.Count * 0.0015)
                    continue;
                common[bin] = true;
                foreach (int shift in new[] { 8, 4, 0 })
                {
                    int level = bin >> shift & 15;
                    if (level > 0)
                        common[bin - (1 << shift)] = true;
                    if (level < 15)
                        common[bin + (1 << shift)] = true;
                }
            }

            return common;
        }

        /// <summary>Marks every allowed pixel that can be reached from the border.</summary>
        private bool[] FillFromBorder(Func<int, bool> isAllowed)
        {
            var filled = new bool[count];
            var queue = new Queue<int>();
            Action<int> visit = i =>
            {
                if (filled[i] || !isAllowed(i))
                    return;
                filled[i] = true;
                queue.Enqueue(i);
            };
            for (int x = 0; x < width; x++)
            {
                visit(x);
                visit(count - 1 - x);
            }

            for (int y = 0; y < height; y++)
            {
                visit(y * width);
                visit(y * width + width - 1);
            }

            while (queue.Count > 0)
                VisitNeighbors(queue.Dequeue(), visit);
            return filled;
        }

        private void VisitNeighbors(int i, Action<int> visit)
        {
            int x = i % width;
            if (x > 0)
                visit(i - 1);
            if (x < width - 1)
                visit(i + 1);
            if (i >= width)
                visit(i - width);
            if (i < count - width)
                visit(i + width);
        }

        /// <summary>Shrinks or grows the shape by one pixel. Shrinking and growing back removes stray threads.</summary>
        private bool[] Morph(bool[] shape, bool grow)
        {
            var result = new bool[count];
            for (int i = 0; i < count; i++)
            {
                int x = i % width;
                bool left = x > 0 && shape[i - 1], right = x < width - 1 && shape[i + 1], up = i >= width && shape[i - width],
                    down = i < count - width && shape[i + width];
                result[i] = grow ? shape[i] || left || right || up || down : shape[i] && left && right && up && down;
            }

            return result;
        }

        private bool[] LargestPiece(bool[] shape)
        {
            var pieceOf = new int[count];
            var queue = new Queue<int>();
            int pieces = 0, largest = -1, largestArea = 0;
            Action<int> visit = i =>
            {
                if (!shape[i] || pieceOf[i] != 0)
                    return;
                pieceOf[i] = pieces;
                queue.Enqueue(i);
            };
            for (int start = 0; start < count; start++)
            {
                if (!shape[start] || pieceOf[start] != 0)
                    continue;
                pieces++;
                int area = 0;
                visit(start);
                while (queue.Count > 0)
                {
                    area++;
                    VisitNeighbors(queue.Dequeue(), visit);
                }

                if (area > largestArea)
                {
                    largestArea = area;
                    largest = pieces;
                }
            }

            return Array.ConvertAll(pieceOf, p => p == largest);
        }

        private Rectangle BoundsOf(bool[] outside, out int filled)
        {
            int left = width, right = -1, top = height, bottom = -1;
            filled = 0;
            for (int i = 0; i < count; i++)
            {
                if (outside[i])
                    continue;
                filled++;
                left = Math.Min(left, i % width);
                right = Math.Max(right, i % width);
                top = Math.Min(top, i / width);
                bottom = Math.Max(bottom, i / width);
            }

            return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        /// <summary>Clears the outside and softens the edge of the card.</summary>
        private void Erase(bool[] outside)
        {
            for (int i = 0; i < count; i++)
            {
                if (outside[i])
                {
                    pixels[i] = 0;
                    continue;
                }

                int open = 0;
                VisitNeighbors(i, n =>
                {
                    if (outside[n])
                        open++;
                });
                if (open > 0)
                    pixels[i] = pixels[i] & 0xFFFFFF | (open == 1 ? 150 : 90) << 24;
            }
        }

        private Bitmap Crop(Rectangle bounds)
        {
            using (var full = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                var data = full.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(pixels, 0, data.Scan0, count);
                full.UnlockBits(data);
                return full.Clone(bounds, PixelFormat.Format32bppArgb);
            }
        }
    }
}
