using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// The picture of the map. It belongs to Windows (a DIB section): on an ordinary <see cref="Bitmap"/> each text copies the whole picture
    /// twice, which in a large window adds up to almost half a second.
    /// </summary>
    internal sealed class DrawingSurface : IDisposable
    {
        [DllImport("gdi32", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, int usage, out IntPtr pixels, IntPtr file, int offset);

        [DllImport("gdi32")]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

        [DllImport("gdi32")]
        private static extern int DeleteObject(IntPtr item);

        [DllImport("gdi32")]
        private static extern int DeleteDC(IntPtr dc);

        [DllImport("gdi32")]
        private static extern int GdiFlush();

        [DllImport("gdi32")]
        private static extern int BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);

        public readonly int Width, Height;
        private readonly IntPtr pixels;
        private IntPtr dc, bitmap, previous;

        public DrawingSurface(int width, int height)
        {
            Width = width;
            Height = height;
            var header = BitmapHeader.Of(width, height);
            dc = CreateCompatibleDC(IntPtr.Zero);
            bitmap = dc == IntPtr.Zero ? IntPtr.Zero : CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                Dispose();
                throw new Win32Exception(error);
            }

            previous = SelectObject(dc, bitmap);
        }

        ~DrawingSurface()
        {
            Release();
        }

        public Graphics CreateGraphics() => Graphics.FromHdc(dc);

        /// <summary>Copies one row of pixels, from the point to the right.</summary>
        public void CopyRow(int x, int y, int[] target, int start, int count)
            => Marshal.Copy(IntPtr.Add(pixels, (y * Width + x) * sizeof(int)), target, start, count);

        /// <summary>Waits until Windows finishes what it was asked to draw. Call it before reading the pixels.</summary>
        public void Finish() => GdiFlush();

        public void Paint(Graphics g, Rectangle area)
        {
            const uint Copy = 0xCC0020;
            IntPtr target = g.GetHdc();
            try
            {
                BitBlt(target, area.X, area.Y, area.Width, area.Height, dc, area.X, area.Y, Copy);
            }
            finally
            {
                g.ReleaseHdc(target);
            }
        }

        public void Dispose()
        {
            Release();
            GC.SuppressFinalize(this);
        }

        private void Release()
        {
            if (dc != IntPtr.Zero)
            {
                if (previous != IntPtr.Zero)
                    SelectObject(dc, previous);
                DeleteDC(dc);
            }

            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            dc = bitmap = previous = IntPtr.Zero;
        }
    }
}
