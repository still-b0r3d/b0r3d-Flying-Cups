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
        // How far the ends of a star's streak stick out, in pixels
        const float StreakEnd = 0.3f;

        // Streaks are drawn in pieces of this many pixels. One box around a long slanted one would be
        // mostly empty, and all of it would have to be wiped and copied.
        const int StreakPiece = 32;

        readonly List<ProjectedStar> starBuffer = new List<ProjectedStar>(1024);
        readonly List<ProjectedSprite> spriteBuffer = new List<ProjectedSprite>(32);
        readonly ClockFace clock = new ClockFace();
        int[] scanLines;
        Canvas canvas;
        bool disposed;

        // Draws the next frame of the whole sky and puts all of it on g.
        public void Render(Graphics g, StarfieldEngine engine)
        {
            if (disposed || g == null || engine == null) return;
            Draw(engine);
            CopyTo(g);
        }

        // Draws the next frame of the whole sky in memory.
        public void Draw(StarfieldEngine engine)
        {
            Draw(engine, new Rectangle(0, 0, engine.Width, engine.Height), engine.Settings.Clock != ClockPlace.Off);
        }

        // Draws the next frame of one screen in memory. "screen" is the part of the sky it shows.
        public void Draw(StarfieldEngine engine, Rectangle screen, bool withClock)
        {
            if (disposed) return;
            if (canvas == null || canvas.Width != screen.Width || canvas.Height != screen.Height)
            {
                if (canvas != null) canvas.Dispose();
                canvas = null;
                canvas = new Canvas(screen.Width, screen.Height);
                scanLines = GetScanLines(Math.Min(screen.Width, screen.Height));
            }
            LoadPictures(engine.Settings);

            canvas.StartFrame();
            DrawStars(engine, screen);
            if (withClock) DrawClock(engine.ElapsedTime);
            DrawSprites(engine, screen);
            if (engine.Settings.ScanLines) canvas.DimRows(scanLines);
        }

        // Asked for before the first cup or cameo needs them, so the flight never waits. They're made only once.
        static void LoadPictures(Settings settings)
        {
            for (int color = 0; color < (settings.MixedColors ? CupColors.Count : 1); color++)
                Resources.GetCupPicture(color);
            if (settings.RuckusCameo)
                Resources.GetRuckusPicture();
        }

        void DrawStars(StarfieldEngine engine, Rectangle screen)
        {
            engine.GetVisibleStars(starBuffer);
            for (int i = 0; i < starBuffer.Count; i++)
            {
                ProjectedStar s = starBuffer[i];
                float x = s.Sx - screen.X;
                float y = s.Sy - screen.Y;
                int level = Math.Max(0, Math.Min(255, (int)(255.0f * s.Brightness)));
                if (Math.Abs(s.Sx - s.Px) < 0.75f && Math.Abs(s.Sy - s.Py) < 0.75f)
                {
                    // Distant stars, and all of them at very high frame rates, still paint a visible speck.
                    DrawStreak(x, y, x + 0.9f, y + 0.2f, level);
                }
                else
                {
                    DrawStreak(s.Px - screen.X, s.Py - screen.Y, x, y, level);
                }
            }
        }

        // The cups (and now and then Ruckus), the farthest first
        void DrawSprites(StarfieldEngine engine, Rectangle screen)
        {
            engine.GetDepthSortedSprites(spriteBuffer);
            for (int i = 0; i < spriteBuffer.Count; i++)
            {
                ProjectedSprite sp = spriteBuffer[i];
                if (sp.Alpha <= 0.005f) continue;
                SizedPicture picture = sp.Kind == SpriteKind.Ruckus ? Resources.GetRuckusPicture() : Resources.GetCupPicture(sp.Color);
                Picture copy = picture.For(sp.Size);
                DrawPicture(copy, sp.Cx - screen.X, sp.Cy - screen.Y, copy.Width / (double)sp.Size, sp.RotationRadians, sp.Alpha);
            }
        }

        // The clock hangs among the stars, behind the cups. It never stands still: a clock that does
        // burns itself into some screens, which is what a screen saver is there to prevent.
        void DrawClock(double seconds)
        {
            int dot = (int)Math.Ceiling(Math.Min(canvas.Width, canvas.Height) / 140.0);
            Picture face = clock.For(DateTime.Now, dot);
            double x = Drift(seconds / 610.0 + 0.085, canvas.Width, face.Width, dot * 6);
            double y = Drift(seconds / 430.0 - 0.085, canvas.Height, face.Height, dot * 6);
            DrawPicture(face, x, y, 1.0, 0.0, 1.0);
        }

        // Where the clock's middle is after so many rounds between the two edges of the screen
        internal static double Drift(double rounds, int room, int size, int margin)
        {
            double reach = Math.Max(0.0, (room - size) * 0.5 - margin);
            return room * 0.5 + reach * Math.Sin(rounds * 2.0 * Math.PI);
        }

        // An old monitor shows about 360 lines, whatever the size of the screen: bright in their middle and
        // dark between them. This is what each row keeps, of 256.
        internal static int[] GetScanLines(int height)
        {
            var shares = new int[Math.Max(2, (int)Math.Round(height / 360.0))];
            double shift = shares.Length == 2 ? 0.0 : 0.5;
            for (int i = 0; i < shares.Length; i++)
            {
                double dark = 0.5 - 0.5 * Math.Cos((i + shift) / shares.Length * 2.0 * Math.PI);
                shares[i] = (int)Math.Round(256.0 * (1.0 - 0.6 * dark));
            }
            return shares;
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

            // Only the part that can be on this screen
            first = Math.Max(first, 0);
            last = Math.Min(last, (steep ? canvas.Height : canvas.Width) - 1);

            for (int from = first; from <= last; from += StreakPiece)
            {
                int to = Math.Min(last, from + StreakPiece - 1);
                float bFrom = b0 + (from - a0) * slope;
                float bTo = b0 + (to - a0) * slope;
                int low = (int)Math.Floor(Math.Min(bFrom, bTo));
                int high = (int)Math.Floor(Math.Max(bFrom, bTo)) + 1;
                int left = Math.Max(0, steep ? low : from);
                int top = Math.Max(0, steep ? from : low);
                int right = Math.Min(canvas.Width, (steep ? high : to) + 1);
                int bottom = Math.Min(canvas.Height, (steep ? to : high) + 1);
                if (left >= right || top >= bottom) continue;
                canvas.MarkPainted(left, top, right, bottom);
                Rectangle box = Rectangle.FromLTRB(left, top, right, bottom);

                for (int a = from; a <= to; a++)
                {
                    float part = Math.Min(end, a + 0.5f) - Math.Max(start, a - 0.5f);
                    float b = b0 + (a - a0) * slope;
                    int near = (int)Math.Floor(b);
                    float beyond = b - near;
                    Light(box, steep ? near : a, steep ? a : near, level, part * (1.0f - beyond));
                    Light(box, steep ? near + 1 : a, steep ? a : near + 1, level, part * beyond);
                }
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

        // Turns, shrinks and blends a ready-made picture around the point cx, cy. For every pixel on the
        // screen it walks back into the picture and mixes the four picture pixels around that spot.
        // "scale" is how many of the picture's pixels go into one on the screen.
        void DrawPicture(Picture picture, double cx, double cy, double scale, double angle, double alphaPart)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            double reachX = (picture.Width * Math.Abs(cos) + picture.Height * Math.Abs(sin)) * 0.5 / scale;
            double reachY = (picture.Width * Math.Abs(sin) + picture.Height * Math.Abs(cos)) * 0.5 / scale;
            int left = Math.Max(0, (int)Math.Floor(cx - reachX));
            int top = Math.Max(0, (int)Math.Floor(cy - reachY));
            int right = Math.Min(canvas.Width, (int)Math.Ceiling(cx + reachX));
            int bottom = Math.Min(canvas.Height, (int)Math.Ceiling(cy + reachY));
            if (left >= right || top >= bottom) return;
            canvas.MarkPainted(left, top, right, bottom);

            // Places in the picture are kept as whole numbers of 1/65536 pixel.
            cos *= scale;
            sin *= scale;
            int stepU = (int)Math.Round(cos * 65536.0);
            int stepV = (int)Math.Round(-sin * 65536.0);
            int stride = picture.Width + 2;
            int limitU = (picture.Width + 1) << 16;
            int limitV = (picture.Height + 1) << 16;
            double middleU = picture.Width * 0.5 + 0.5;
            double middleV = picture.Height * 0.5 + 0.5;
            uint opacity = (uint)(alphaPart * 256.0 + 0.5);

            fixed (int* pixels = picture.Pixels)
            {
                for (int y = top; y < bottom; y++)
                {
                    double dx = left + 0.5 - cx;
                    double dy = y + 0.5 - cy;
                    int u = (int)Math.Floor((middleU + dx * cos + dy * sin) * 65536.0);
                    int v = (int)Math.Floor((middleV + dy * cos - dx * sin) * 65536.0);
                    int from = 0;
                    int to = right - left;
                    KeepInside(u, stepU, limitU, ref from, ref to);
                    KeepInside(v, stepV, limitV, ref from, ref to);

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
