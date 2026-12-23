using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace FlyingCups
{
    static class Resources
    {
        public const string CupResourceName = "FlyingCups.cupfull.png";
        public const string IconResourceName = "FlyingCups.cup.ico";
        public const string RuckusResourceName = "FlyingCups.ruckus.jpg";

        public static Stream OpenStream(string resourceName)
        {
            Assembly asm = typeof(Program).Assembly;
            return asm.GetManifestResourceStream(resourceName);
        }

        public static Bitmap LoadCupBitmap()
        {
            return LoadDetachedBitmap(CupResourceName);
        }

        public static Bitmap LoadRuckusRawBitmap()
        {
            return LoadDetachedBitmap(RuckusResourceName);
        }

        // The pictures in their ready-made sizes, made once and shared by all screens
        static readonly SizedPicture[] cupPictures = new SizedPicture[CupColors.Count];
        static SizedPicture ruckusPicture;

        public static SizedPicture GetCupPicture(int color)
        {
            if (cupPictures[color] == null)
            {
                if (color > 0)
                {
                    cupPictures[color] = new SizedPicture(GetCupPicture(0), color);
                }
                else
                {
                    using (Bitmap cup = LoadCupBitmap())
                        cupPictures[0] = new SizedPicture(cup);
                }
            }
            return cupPictures[color];
        }

        public static SizedPicture GetRuckusPicture()
        {
            if (ruckusPicture == null)
            {
                using (Bitmap ruckus = LoadRuckusSprite(384))
                    ruckusPicture = new SizedPicture(ruckus);
            }
            return ruckusPicture;
        }

        public static Icon LoadAppIcon()
        {
            using (Stream stream = OpenStream(IconResourceName))
            {
                if (stream == null) return null;
                using (var icon = new Icon(stream))
                {
                    return (Icon)icon.Clone();
                }
            }
        }

        // Creates a circular medallion portrait sprite centered on Ruckus's face
        // with a subtle brass rim and transparent corners for smooth space rotation.
        public static Bitmap LoadRuckusSprite(int size)
        {
            if (size < 16) size = 16;
            using (Bitmap raw = LoadRuckusRawBitmap())
            {
                if (raw == null) return null;

                var sprite = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(sprite))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    // Frame Ruckus's head and ears in the center of chubs-ruk1.jpg
                    int cropSize = Math.Min(raw.Width, (int)Math.Round(raw.Height * 0.56));
                    int cropX = (raw.Width - cropSize) / 2;
                    int cropY = (int)Math.Round(raw.Height * 0.27);
                    if (cropY + cropSize > raw.Height) cropY = raw.Height - cropSize;
                    if (cropY < 0) cropY = 0;

                    float pad = Math.Max(2f, size * 0.03f);
                    var destRect = new RectangleF(pad, pad, size - pad * 2f, size - pad * 2f);

                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(destRect);
                        g.SetClip(path);
                        g.DrawImage(
                            raw,
                            destRect,
                            new RectangleF(cropX, cropY, cropSize, cropSize),
                            GraphicsUnit.Pixel);
                        g.ResetClip();
                    }

                    float borderWidth = Math.Max(1.5f, size * 0.025f);
                    using (var rimPen = new Pen(Color.FromArgb(220, 206, 174, 108), borderWidth))
                    {
                        g.DrawEllipse(rimPen, destRect);
                    }
                }
                return sprite;
            }
        }

        static Bitmap LoadDetachedBitmap(string resourceName)
        {
            using (Stream stream = OpenStream(resourceName))
            {
                if (stream == null) return null;
                using (var temp = new Bitmap(stream))
                {
                    var copy = new Bitmap(temp.Width, temp.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(copy))
                    {
                        g.DrawImage(temp, 0, 0, temp.Width, temp.Height);
                    }
                    return copy;
                }
            }
        }
    }
}
