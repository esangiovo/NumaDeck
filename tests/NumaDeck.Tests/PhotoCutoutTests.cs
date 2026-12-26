using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace NumaDeck.Tests
{
    public class PhotoCutoutTests
    {
        private static Bitmap Photo(Color background, Rectangle card)
        {
            var photo = new Bitmap(200, 120, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(photo))
            using (var paint = new SolidBrush(Color.FromArgb(40, 40, 45)))
            {
                g.Clear(background);
                g.FillRectangle(paint, card);
            }

            return photo;
        }

        [Fact]
        public void KeepsOnlyTheCard()
        {
            using (var result = PhotoCutout.Apply(Photo(Color.White, new Rectangle(30, 30, 140, 60))))
            {
                Assert.Equal(new Size(140, 60), result.Size);
                Assert.Equal(255, result.GetPixel(70, 30).A);
            }
        }

        [Fact]
        public void KeepsWhitePartsInsideTheCard()
        {
            var photo = Photo(Color.White, new Rectangle(30, 30, 140, 60));
            using (var g = Graphics.FromImage(photo))
                g.FillRectangle(Brushes.White, 80, 50, 20, 20);
            using (var result = PhotoCutout.Apply(photo))
                Assert.Equal(255, result.GetPixel(60, 30).A);
        }

        [Fact]
        public void IgnoresSmallPiecesNearby()
        {
            var photo = Photo(Color.White, new Rectangle(30, 30, 100, 60));
            using (var g = Graphics.FromImage(photo))
                g.FillRectangle(Brushes.Black, 170, 50, 10, 10);
            using (var result = PhotoCutout.Apply(photo))
                Assert.Equal(new Size(100, 60), result.Size);
        }

        [Fact]
        public void LeavesThePhotoAloneWhenThereIsNoCard()
        {
            var photo = Photo(Color.White, new Rectangle(90, 50, 6, 6));
            using (var result = PhotoCutout.Apply(photo))
                Assert.Same(photo, result);
        }
    }
}
