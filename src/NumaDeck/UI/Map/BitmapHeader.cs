using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// BITMAPINFOHEADER of Windows, for pictures of 32 bits per pixel.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, ImageSize, HorizontalResolution, VerticalResolution, ColorsUsed, ColorsImportant, Palette;

        /// <summary>The negative height means that the first row is the one on top.</summary>
        public static BitmapHeader Of(int width, int height) => new BitmapHeader { Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32 };
    }
}
