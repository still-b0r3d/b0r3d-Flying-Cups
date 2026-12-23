using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;

namespace FlyingCups
{
    // The time in dots, like the display of an old handheld. It is drawn when the minute changes and
    // kept as a ready picture until the next one.
    sealed class ClockFace
    {
        const int GlyphRows = 7;

        // The mug's green, a little see-through
        static readonly Color DotColor = Color.FromArgb(214, 139, 200, 110);

        // Every sign the clock can show, and its dots, row by row
        const string Signs = "0123456789:APM ";
        static readonly string[] Dots =
        {
            "01110 10001 10001 10001 10001 10001 01110",
            "00100 01100 00100 00100 00100 00100 01110",
            "01110 10001 00001 00110 01000 10000 11111",
            "11111 00010 00100 00010 00001 10001 01110",
            "00010 00110 01010 10010 11111 00010 00010",
            "11111 10000 11110 00001 00001 10001 01110",
            "00110 01000 10000 11110 10001 10001 01110",
            "11111 00001 00010 00100 01000 01000 01000",
            "01110 10001 10001 01110 10001 10001 01110",
            "01110 10001 10001 01111 00001 00010 01100",
            "0 1 1 0 1 1 0",
            "01110 10001 10001 11111 10001 10001 10001",
            "11110 10001 10001 11110 10000 10000 10000",
            "10001 11011 10101 10101 10001 10001 10001",
            "0 0 0 0 0 0 0",
        };

        Picture picture;
        string shownText;
        int shownDot;

        // The clock's picture for this moment, with dots of this many pixels
        public Picture For(DateTime time, int dot)
        {
            string text = GetText(time, CultureInfo.CurrentCulture);
            if (picture == null || text != shownText || dot != shownDot)
            {
                picture = Draw(text, dot);
                shownText = text;
                shownDot = dot;
            }
            return picture;
        }

        // The time the way Windows is set to show it. Where that takes other signs than the clock has, it's
        // the 24 hour time, which everybody can read.
        public static string GetText(DateTime time, CultureInfo culture)
        {
            string text = time.ToString("t", culture).ToUpperInvariant();
            foreach (char sign in text)
            {
                if (Signs.IndexOf(sign) < 0)
                    return time.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            return text;
        }

        static Picture Draw(string text, int dot)
        {
            int across = 0;
            foreach (char sign in text)
                across += Dots[Signs.IndexOf(sign)].IndexOf(' ') + 1;

            // Between the dots there's a gap, but not when they are only a pixel or two big.
            int gap = dot / 6;
            var face = new Picture((across - 1) * dot, GlyphRows * dot);
            using (var bitmap = new Bitmap(face.Width + 2, face.Height + 2, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                using (var brush = new SolidBrush(DotColor))
                {
                    int left = 1;
                    foreach (char sign in text)
                    {
                        string[] rows = Dots[Signs.IndexOf(sign)].Split(' ');
                        for (int y = 0; y < rows.Length; y++)
                        {
                            for (int x = 0; x < rows[y].Length; x++)
                            {
                                if (rows[y][x] == '1')
                                    g.FillRectangle(brush, left + x * dot, 1 + y * dot, dot - gap, dot - gap);
                            }
                        }
                        left += (rows[0].Length + 1) * dot;
                    }
                }
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                Marshal.Copy(data.Scan0, face.Pixels, 0, face.Pixels.Length);
                bitmap.UnlockBits(data);
            }
            return face;
        }
    }
}
