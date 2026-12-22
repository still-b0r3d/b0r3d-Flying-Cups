using System;
using System.Collections.Generic;
using System.Drawing;

namespace FlyingCups
{
    // Draws the stars, the cups and Ruckus, for fullscreen, the /p preview and the Settings preview.
    // It paints a picture in memory with its own small loops, because GDI+ takes about 10 ms for one
    // big turned cup and three screens have to fit into 16 ms.
    sealed unsafe class StarfieldRenderer : IDisposable
    {
        // Windows rounds a timer's wait up to its next beat of 15.6 ms: asking for 15 gives 64 frames
        // a second, asking for 16 only 32.
        public const int FrameInterval = 15;

        // How far the ends of a star's streak stick out, in pixels
        const float StreakEnd = 0.3f;

        readonly List<ProjectedStar> starBuffer = new List<ProjectedStar>(1024);
        readonly List<ProjectedSprite> spriteBuffer = new List<ProjectedSprite>(32);
        SizedPicture cupPicture;
        SizedPicture ruckusPicture;
        Canvas canvas;
        bool disposed;

        // Draws the next frame and puts all of it on g.
        public void Render(Graphics g, StarfieldEngine engine)
        {
            if (disposed || g == null || engine == null) return;
            Draw(engine);
            CopyTo(g);
        }

        // Draws the next frame in memory.
        public void Draw(StarfieldEngine engine)
        {
            if (disposed || engine == null) return;
            if (canvas == null || canvas.Width != engine.Width || canvas.Height != engine.Height)
            {
                if (canvas != null) canvas.Dispose();
                canvas = null;
                canvas = new Canvas(engine.Width, engine.Height);
            }

            // Asked for before the first cup or cameo needs them, so the flight never waits.
            if (cupPicture == null) cupPicture = Resources.CupPicture;
            if (ruckusPicture == null && engine.Settings.RuckusCameo) ruckusPicture = Resources.RuckusPicture;

            canvas.StartFrame();

            // 1. The streaking stars
            engine.GetVisibleStars(starBuffer);
            for (int i = 0; i < starBuffer.Count; i++)
            {
                ProjectedStar s = starBuffer[i];
                int level = Math.Max(0, Math.Min(255, (int)(255.0f * s.Brightness)));
                if (Math.Abs(s.Sx - s.Px) < 0.75f && Math.Abs(s.Sy - s.Py) < 0.75f)
                {
                    // Distant stars, and all of them at very high frame rates, still paint a visible speck.
                    DrawStreak(s.Sx, s.Sy, s.Sx + 0.9f, s.Sy + 0.2f, level);
                }
                else
                {
                    DrawStreak(s.Px, s.Py, s.Sx, s.Sy, level);
                }
            }

            // 2. The cups (and now and then Ruckus), the farthest first
            engine.GetDepthSortedSprites(spriteBuffer);
            for (int i = 0; i < spriteBuffer.Count; i++)
            {
                ProjectedSprite sp = spriteBuffer[i];
                SizedPicture picture = sp.Kind == SpriteKind.Ruckus ? ruckusPicture : cupPicture;
                if (sp.Alpha <= 0.005f || picture == null) continue;
                DrawSprite(picture.For(sp.Size), sp);
            }
        }

        // The parts of the picture that the last frame changed, as a Windows region. The caller deletes it.
        public IntPtr CreateChangedRegion()
        {
            return canvas.CreateChangedRegion();
        }

        // Copies the last frame to a window or a bitmap. In a paint event Windows only lets the
        // invalidated parts through.
        public void CopyTo(Graphics g)
        {
            if (disposed) return;
            if (canvas == null)
            {
                g.Clear(Color.Black);
                return;
            }
            IntPtr dc = g.GetHdc();
            try { canvas.CopyTo(dc); }
            finally { g.ReleaseHdc(dc); }
        }

        // A thin line with soft edges, the way GDI+ draws it: one pixel thick, its light shared by the two
        // pixels it runs between. Whole numbers are the middle of a pixel here.
        void DrawStreak(float x0, float y0, float x1, float y1, int level)
        {
            // "a" runs along the longer side of the line, "b" across it.
            bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            bool backwards = steep ? y0 > y1 : x0 > x1;
            float a0 = steep ? y0 : x0;
            float b0 = steep ? x0 : y0;
            float slope = steep ? (x1 - x0) / (y1 - y0) : (y1 - y0) / (x1 - x0);
            float start = (backwards ? (steep ? y1 : x1) : a0) - StreakEnd;
            float end = (backwards ? a0 : (steep ? y1 : x1)) + StreakEnd;
            int first = (int)Math.Floor(start + 0.5f);
            int last = (int)Math.Floor(end + 0.5f);

            float bFirst = b0 + (first - a0) * slope;
            float bLast = b0 + (last - a0) * slope;
            int low = (int)Math.Floor(Math.Min(bFirst, bLast));
            int high = (int)Math.Floor(Math.Max(bFirst, bLast)) + 1;
            int left = Math.Max(0, steep ? low : first);
            int top = Math.Max(0, steep ? first : low);
            int right = Math.Min(canvas.Width, (steep ? high : last) + 1);
            int bottom = Math.Min(canvas.Height, (steep ? last : high) + 1);
            if (left >= right || top >= bottom) return;
            canvas.MarkPainted(left, top, right, bottom);
            Rectangle box = Rectangle.FromLTRB(left, top, right, bottom);

            for (int a = first; a <= last; a++)
            {
                float part = Math.Min(end, a + 0.5f) - Math.Max(start, a - 0.5f);
                float b = b0 + (a - a0) * slope;
                int near = (int)Math.Floor(b);
                float beyond = b - near;
                Light(box, steep ? near : a, steep ? a : near, level, part * (1.0f - beyond));
                Light(box, steep ? near + 1 : a, steep ? a : near + 1, level, part * beyond);
            }
        }

        // Brings one pixel closer to a star's grey, but never one outside the box that was noted: it
        // would not be wiped again.
        void Light(Rectangle box, int x, int y, int level, float part)
        {
            if (!box.Contains(x, y)) return;
            uint* pixel = canvas.Pixels + y * canvas.Width + x;

            // Only grey stars have been painted so far, so one color tells all three.
            int old = (int)(*pixel & 255);
            int lit = old + (int)((level - old) * part + 0.5f);
            *pixel = 0xFF000000 | (uint)lit * 0x010101;
        }

        // Turns, shrinks and blends a ready-made picture. For every pixel on the screen it walks back
        // into the picture and mixes the four picture pixels around that spot.
        void DrawSprite(SizedPicture.Copy copy, ProjectedSprite sp)
        {
            double cos = Math.Cos(sp.RotationRadians);
            double sin = Math.Sin(sp.RotationRadians);
            double reach = sp.Size * 0.5 * (Math.Abs(cos) + Math.Abs(sin));
            int left = Math.Max(0, (int)Math.Floor(sp.Cx - reach));
            int top = Math.Max(0, (int)Math.Floor(sp.Cy - reach));
            int right = Math.Min(canvas.Width, (int)Math.Ceiling(sp.Cx + reach));
            int bottom = Math.Min(canvas.Height, (int)Math.Ceiling(sp.Cy + reach));
            if (left >= right || top >= bottom) return;
            canvas.MarkPainted(left, top, right, bottom);

            // Places in the picture are kept as whole numbers of 1/65536 pixel.
            double scale = copy.Size / (double)sp.Size;
            cos *= scale;
            sin *= scale;
            int stepU = (int)Math.Round(cos * 65536.0);
            int stepV = (int)Math.Round(-sin * 65536.0);
            int stride = copy.Size + 2;
            int limit = (copy.Size + 1) << 16;
            double middle = copy.Size * 0.5 + 0.5;
            uint opacity = (uint)(sp.Alpha * 256.0f + 0.5f);

            fixed (int* pixels = copy.Pixels)
            {
                for (int y = top; y < bottom; y++)
                {
                    double dx = left + 0.5 - sp.Cx;
                    double dy = y + 0.5 - sp.Cy;
                    int u = (int)Math.Floor((middle + dx * cos + dy * sin) * 65536.0);
                    int v = (int)Math.Floor((middle + dy * cos - dx * sin) * 65536.0);
                    int from = 0;
                    int to = right - left;
                    KeepInside(u, stepU, limit, ref from, ref to);
                    KeepInside(v, stepV, limit, ref from, ref to);

                    u += stepU * from;
                    v += stepV * from;
                    uint* row = canvas.Pixels + y * canvas.Width + left;
                    for (int x = from; x < to; x++, u += stepU, v += stepV)
                    {
                        uint* at = (uint*)pixels + (v >> 16) * stride + (u >> 16);
                        uint a = at[0], b = at[1], c = at[stride], d = at[stride + 1];
                        if ((a | b | c | d) == 0) continue;

                        // How much each of the four counts, 256 together
                        uint fu = (uint)(u >> 8) & 255;
                        uint fv = (uint)(v >> 8) & 255;
                        uint wd = fu * fv >> 8;
                        uint wb = fu - wd;
                        uint wc = fv - wd;
                        uint wa = 256 - fu - fv + wd;

                        // Two colors at a time: red and blue, then alpha and green
                        uint rb = (a & 0xFF00FF) * wa + (b & 0xFF00FF) * wb + (c & 0xFF00FF) * wc + (d & 0xFF00FF) * wd;
                        uint ag = (a >> 8 & 0xFF00FF) * wa + (b >> 8 & 0xFF00FF) * wb + (c >> 8 & 0xFF00FF) * wc + (d >> 8 & 0xFF00FF) * wd;
                        rb = (rb + 0x800080) >> 8 & 0xFF00FF;
                        ag = (ag + 0x800080) >> 8 & 0xFF00FF;
                        if (opacity < 256)
                        {
                            rb = (rb * opacity + 0x800080) >> 8 & 0xFF00FF;
                            ag = (ag * opacity + 0x800080) >> 8 & 0xFF00FF;
                        }

                        uint alpha = ag >> 16;
                        if (alpha < 255)
                        {
                            uint under = row[x];
                            uint left256 = 256 - alpha;
                            rb += (under & 0xFF00FF) * left256 >> 8 & 0xFF00FF;
                            ag += (under >> 8 & 0xFF00FF) * left256 >> 8 & 0xFF00FF;
                        }
                        row[x] = ag << 8 | rb;
                    }
                }
            }
        }

        // Narrows from..to down to the steps n where 0 <= start + step * n < limit.
        static void KeepInside(int start, int step, int limit, ref int from, ref int to)
        {
            if (step == 0)
            {
                if (start < 0 || start >= limit) to = from;
                return;
            }
            if (step < 0)
            {
                start = limit - 1 - start;
                step = -step;
            }
            if (start < 0)
                from = Math.Max(from, (step - 1 - start) / step);
            to = start >= limit ? from : Math.Min(to, (limit - start + step - 1) / step);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (canvas != null) canvas.Dispose();
        }
    }
}
