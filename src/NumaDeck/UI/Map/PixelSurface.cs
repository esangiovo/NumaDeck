using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// A picture whose pixels are an array: the animation reads and writes the numbers directly.
    /// </summary>
    internal sealed class PixelSurface : IDisposable
    {
        [DllImport("gdi32")]
        private static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int width, int height, int sourceX, int sourceY, int firstLine,
            int lines, IntPtr pixels, ref BitmapHeader header, int usage);

        [DllImport("user32")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        public readonly int Width, Height;
        public readonly int[] Pixels;
        public readonly Bitmap Image;
        private GCHandle handle;

        public PixelSurface(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[width * height];
            handle = GCHandle.Alloc(Pixels, GCHandleType.Pinned);
            Image = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, handle.AddrOfPinnedObject());
        }

        /// <summary>Fills this one with the part of the other that starts at the point.</summary>
        public void CopyFrom(DrawingSurface source, Point start)
        {
            source.Finish();
            for (int y = 0; y < Height; y++)
                source.CopyRow(start.X, y + start.Y, Pixels, y * Width, Width);
        }

        /// <summary>Puts it on the window right away, from any thread. Windows leaves out what is covered by other windows.</summary>
        public void Present(IntPtr window, Point position)
        {
            IntPtr dc = window == IntPtr.Zero ? IntPtr.Zero : GetDC(window);
            if (dc == IntPtr.Zero)
                return;
            var header = BitmapHeader.Of(Width, Height);
            SetDIBitsToDevice(dc, position.X, position.Y, Width, Height, 0, 0, 0, Height, handle.AddrOfPinnedObject(), ref header, 0);
            ReleaseDC(window, dc);
        }

        public void Dispose()
        {
            Image.Dispose();
            if (handle.IsAllocated)
                handle.Free();
        }
    }
}
