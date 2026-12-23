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

        readonly List<Picture> copies = new List<Picture>(); // biggest first

        public SizedPicture(Bitmap picture)
        {
            // Each size is 7/8 of the one before. The first is a little over the picture's own size, so
            // no copy is the untouched picture: that one would look sharper than its neighbors.
            for (int size = picture.Width * 15 / 14; size >= SmallestSize; size = size * 7 / 8)
                copies.Add(MakeCopy(picture, size));
        }

        // The same picture of a cup in another color
        public SizedPicture(SizedPicture green, int color)
        {
            foreach (Picture copy in green.copies)
            {
                var painted = new Picture(copy.Width, copy.Height);
                copy.Pixels.CopyTo(painted.Pixels, 0);
                CupColors.Paint(painted.Pixels, color);
                copies.Add(painted);
            }
        }

        // The copy closest to the size asked for. It is shrunk or stretched by some 7 percent at most, so
        // a growing cup stays equally soft. Only cups bigger than the biggest copy are stretched more.
        public Picture For(float size)
        {
            int i = copies.Count - 1;
            while (i > 0 && copies[i].Width < size * 0.935f) i--;
            return copies[i];
        }

        static Picture MakeCopy(Bitmap picture, int size)
        {
            int full = size + 2;
            var copy = new Picture(size, size);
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
