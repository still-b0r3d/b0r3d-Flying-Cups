using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FlyingCups
{
    // Zero-allocation per-frame GDI+ renderer shared by fullscreen, /p preview, and Settings preview.
    sealed class StarfieldRenderer : IDisposable
    {
        const float RadToDeg = (float)(180.0 / Math.PI);

        readonly Bitmap cupBitmap;
        readonly Bitmap ruckusBitmap;
        readonly Pen starPen;
        readonly ColorMatrix colorMatrix;
        readonly ImageAttributes imageAttributes;
        readonly PointF[] destPoints;
        readonly List<ProjectedStar> starBuffer;
        readonly List<ProjectedSprite> spriteBuffer;
        bool disposed;

        public StarfieldRenderer()
        {
            cupBitmap = Resources.LoadCupBitmap();
            ruckusBitmap = Resources.LoadRuckusSprite(192);
            starPen = new Pen(Color.White, 1.0f);
            colorMatrix = new ColorMatrix();
            imageAttributes = new ImageAttributes();
            destPoints = new PointF[3];
            starBuffer = new List<ProjectedStar>(512);
            spriteBuffer = new List<ProjectedSprite>(32);
        }

        public void Render(Graphics g, StarfieldEngine engine)
        {
            if (disposed || g == null || engine == null) return;

            g.Clear(Color.Black);

            // 1. Render streaking 3D starfield
            g.SmoothingMode = SmoothingMode.AntiAlias;
            starPen.Width = engine.Width > 600 ? 1.5f : 1.0f;

            engine.GetVisibleStars(starBuffer);
            for (int i = 0; i < starBuffer.Count; i++)
            {
                ProjectedStar s = starBuffer[i];
                int col = (int)(255.0f * s.Brightness);
                if (col < 0) col = 0;
                if (col > 255) col = 255;
                starPen.Color = Color.FromArgb(col, col, col);

                float dx = s.Sx - s.Px;
                float dy = s.Sy - s.Py;
                if (Math.Abs(dx) < 0.75f && Math.Abs(dy) < 0.75f)
                {
                    // Ensure distant or ultra-high-Hz stars always paint a visible speck.
                    g.DrawLine(starPen, s.Sx, s.Sy, s.Sx + 0.9f, s.Sy + 0.2f);
                }
                else
                {
                    g.DrawLine(starPen, s.Px, s.Py, s.Sx, s.Sy);
                }
            }

            // 2. Render depth-sorted rotating cups (and optional rare Ruckus cameo)
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.HighSpeed;

            engine.GetDepthSortedSprites(spriteBuffer);
            for (int i = 0; i < spriteBuffer.Count; i++)
            {
                ProjectedSprite sp = spriteBuffer[i];
                if (sp.Alpha <= 0.005f) continue;

                Bitmap bmp = sp.Kind == SpriteKind.Ruckus ? ruckusBitmap : cupBitmap;
                if (bmp == null) continue;

                colorMatrix.Matrix33 = sp.Alpha;
                imageAttributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

                float half = sp.Size * 0.5f;
                destPoints[0] = new PointF(-half, -half);
                destPoints[1] = new PointF(half, -half);
                destPoints[2] = new PointF(-half, half);

                GraphicsState state = g.Save();
                try
                {
                    g.TranslateTransform(sp.Cx, sp.Cy);
                    g.RotateTransform(sp.RotationRadians * RadToDeg);
                    g.DrawImage(
                        bmp,
                        destPoints,
                        new RectangleF(0, 0, bmp.Width, bmp.Height),
                        GraphicsUnit.Pixel,
                        imageAttributes);
                }
                finally
                {
                    g.Restore(state);
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (cupBitmap != null) cupBitmap.Dispose();
            if (ruckusBitmap != null) ruckusBitmap.Dispose();
            if (starPen != null) starPen.Dispose();
            if (imageAttributes != null) imageAttributes.Dispose();
        }
    }
}
