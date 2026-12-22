using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace FlyingCups
{
    // A square picture in a row of ready-made sizes. Shrinking a big picture well is slow, so it
    // is done once, and a cup that grows moves from one size to the next.
    sealed class SizedPicture
    {
        public const int SmallestSize = 6;

        public sealed class Copy
        {
            // The picture's width and height, without the clear border of one pixel around it
            public int Size;

            // (Size + 2) * (Size + 2) pixels, 0xAARRGGBB with the colors already times the alpha
            public int[] Pixels;
        }

        readonly List<Copy> copies = new List<Copy>(); // biggest first

        public SizedPicture(Bitmap picture)
        {
            // Each size is 7/8 of the one before. The first is a little over the picture's own size, so
            // no copy is the untouched picture: that one would look sharper than its neighbors.
            for (int size = picture.Width * 15 / 14; size >= SmallestSize; size = size * 7 / 8)
                copies.Add(MakeCopy(picture, size));
        }

        // The copy closest to the size asked for. It is shrunk or stretched by some 7 percent at most, so
        // a growing cup stays equally soft. Only cups bigger than the biggest copy are stretched more.
        public Copy For(float size)
        {
            int i = copies.Count - 1;
            while (i > 0 && copies[i].Size < size * 0.935f) i--;
            return copies[i];
        }

        static Copy MakeCopy(Bitmap picture, int size)
        {
            int full = size + 2;
            var copy = new Copy { Size = size, Pixels = new int[full * full] };
            using (var bitmap = new Bitmap(full, full, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(picture, new Rectangle(1, 1, size, size),
                        0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
                }
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, full, full),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                Marshal.Copy(data.Scan0, copy.Pixels, 0, copy.Pixels.Length);
                bitmap.UnlockBits(data);
            }
            return copy;
        }
    }
}
