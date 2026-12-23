using System;
using System.Collections.Generic;
using System.Drawing;

namespace FlyingCups
{
    public enum SpriteKind
    {
        Cup,
        Ruckus
    }

    public sealed class Star
    {
        public double X;
        public double Y;
        public double Z;
        public double PZ;
        public Rectangle Home; // the screen it starts over, in the sky's pixels
    }

    public sealed class FlyingSprite
    {
        public SpriteKind Kind;
        public double X;
        public double Y;
        public double Z;
        public double Speed;
        public double Rot;
        public double RotSpeed;
        public bool Active;
        public Rectangle Home; // the screen a cup starts over
        public int Color; // see CupColors
    }

    public struct ProjectedStar
    {
        public float Px;
        public float Py;
        public float Sx;
        public float Sy;
        public float Brightness;
    }

    public struct ProjectedSprite
    {
        public SpriteKind Kind;
        public int Color;
        public float Cx;
        public float Cy;
        public float Size;
        public float RotationRadians;
        public float Alpha;
        public double Z;
    }

    // Pure, testable 3D starfield and Flying Cups simulation engine
    // matching b0r3d 95's initStarfield & renderStarfield physics with real delta-time.
    public sealed class StarfieldEngine
    {
        public const double MaxDeltaTime = 0.05;
        public const double StarBaseSpeed = 400.0;
        public const double MinStarZ = 2.0;
        public const double MaxStarZ = 1000.0;
        public const double MinCupZ = 30.0;
        public const double SpawnCupZMin = 1000.0;
        public const double SpawnCupZRange = 300.0;
        public const double RuckusMinCooldownSeconds = 35.0;
        public const double RuckusCooldownSpanSeconds = 20.0;

        readonly Random rng;
        Settings settings;
        Star[] stars;
        FlyingSprite[] cups;
        readonly FlyingSprite ruckus;

        // The screens that show the sky, and how big they are together, in pixels from their common top
        // left corner. Usually that's one screen, and it is the whole sky.
        Rectangle[] screens;
        Rectangle ahead;
        int width;
        int height;
        int widest;

        // Where everything flies out of: the middle of the screen ahead
        double centerX;
        double centerY;
        double fov;
        int nextColor;
        double ruckusCooldown;
        double elapsedTime;

        static readonly Comparison<ProjectedSprite> DepthDescendingComparer = CompareDepthDescending;

        public StarfieldEngine(int width, int height, Settings settings, Random random)
            : this(new[] { new Rectangle(0, 0, Math.Max(1, width), Math.Max(1, height)) }, 0, settings, random)
        {
        }

        // One sky for several screens, placed the way Windows has them. The flight goes towards the
        // middle of screens[ahead], which shows what it would show alone. What leaves that screen
        // flies on over the others.
        public StarfieldEngine(Rectangle[] screens, int ahead, Settings settings, Random random)
        {
            this.rng = random ?? new Random();
            this.settings = (settings ?? new Settings()).Clone();
            this.ruckus = new FlyingSprite { Kind = SpriteKind.Ruckus, Active = false };
            this.nextColor = this.rng.Next(CupColors.Count);
            Initialize(screens, ahead);
        }

        public StarfieldEngine(int width, int height, Settings settings)
            : this(width, height, settings, null)
        {
        }

        public int Width { get { return width; } }
        public int Height { get { return height; } }
        public double Fov { get { return fov; } }
        public Settings Settings { get { return settings; } }
        public Star[] Stars { get { return stars; } }
        public FlyingSprite[] Cups { get { return cups; } }
        public FlyingSprite Ruckus { get { return ruckus; } }
        public double RuckusCooldown { get { return ruckusCooldown; } }
        public double ElapsedTime { get { return elapsedTime; } }

        // The part of the sky that a screen shows
        public Rectangle GetScreen(int index)
        {
            return screens[index];
        }

        public static double ComputeFov(int width)
        {
            return Math.Max(180.0, width * 0.35);
        }

        public static int ComputeStarCount(int width, int height, int starDensityPercent)
        {
            if (starDensityPercent <= 0) return 0;
            int baseCount = Math.Min(450, Math.Max(120, (int)Math.Floor((width * (double)height) / 2500.0)));
            return Math.Max(1, (int)Math.Round(baseCount * (starDensityPercent / 100.0)));
        }

        // Makes it a sky of this size for a single screen.
        public void Resize(int newWidth, int newHeight)
        {
            int w = Math.Max(1, newWidth);
            int h = Math.Max(1, newHeight);
            if (w == width && h == height) return;
            Initialize(new[] { new Rectangle(0, 0, w, h) }, 0);
        }

        public void ApplySettings(Settings newSettings)
        {
            Settings next = (newSettings ?? new Settings()).Clone();
            bool rebuildStars = next.StarDensity != settings.StarDensity;
            bool rebuildCups = next.CupCount != settings.CupCount;
            bool ruckusDisabled = !next.RuckusCameo;
            settings = next;

            if (rebuildStars)
                BuildStars();
            if (rebuildCups)
                BuildCups();
            if (ruckusDisabled)
                ruckus.Active = false;
        }

        public void TriggerRuckusCameoNow()
        {
            if (!settings.RuckusCameo) return;
            SpawnRuckus();
        }

        public void Step(double dt)
        {
            if (double.IsNaN(dt) || double.IsInfinity(dt) || dt < 0.0)
                dt = 0.0;
            if (dt > MaxDeltaTime)
                dt = MaxDeltaTime;

            elapsedTime += dt;

            double speedScale = settings.Speed / 100.0;
            double starSpeed = StarBaseSpeed * speedScale;

            for (int i = 0; i < stars.Length; i++)
            {
                Star s = stars[i];
                s.PZ = s.Z;
                s.Z -= starSpeed * dt;
                if (s.Z <= MinStarZ)
                {
                    RespawnStar(s, false);
                    continue;
                }

                double k = fov / s.Z;
                double sx = centerX + s.X * k;
                double sy = centerY + s.Y * k;
                if (sx < 0.0 || sx >= width || sy < 0.0 || sy >= height)
                {
                    RespawnStar(s, false);
                }
            }

            for (int i = 0; i < cups.Length; i++)
            {
                FlyingSprite c = cups[i];
                c.Z -= c.Speed * speedScale * dt;
                if (settings.SpinCups)
                    c.Rot += c.RotSpeed * dt;

                if (c.Z <= MinCupZ)
                {
                    RespawnCup(c);
                }
            }

            if (!settings.RuckusCameo)
            {
                ruckus.Active = false;
            }
            else if (ruckus.Active)
            {
                ruckus.Z -= ruckus.Speed * speedScale * dt;
                ruckus.Rot += ruckus.RotSpeed * dt;
                if (ruckus.Z <= MinCupZ)
                {
                    ruckus.Active = false;
                    ruckusCooldown = NextRuckusCooldown();
                }
            }
            else
            {
                ruckusCooldown -= dt;
                if (ruckusCooldown <= 0.0)
                {
                    SpawnRuckus();
                }
            }
        }

        public void GetVisibleStars(List<ProjectedStar> output)
        {
            output.Clear();

            for (int i = 0; i < stars.Length; i++)
            {
                Star s = stars[i];
                if (s.Z <= MinStarZ || s.PZ <= MinStarZ) continue;

                double k = fov / s.Z;
                double pk = fov / s.PZ;
                double sx = centerX + s.X * k;
                double sy = centerY + s.Y * k;
                if (sx < 0.0 || sx >= width || sy < 0.0 || sy >= height) continue;

                double px = centerX + s.X * pk;
                double py = centerY + s.Y * pk;
                double brightness = ClampDouble((MaxStarZ - s.Z) / 900.0, 0.15, 1.0);

                var ps = new ProjectedStar();
                ps.Px = (float)px;
                ps.Py = (float)py;
                ps.Sx = (float)sx;
                ps.Sy = (float)sy;
                ps.Brightness = (float)brightness;
                output.Add(ps);
            }
        }

        public void GetDepthSortedSprites(List<ProjectedSprite> output)
        {
            output.Clear();
            double sizeScale = settings.CupSize / 100.0;
            double baseMaxSize = (widest < 300 ? 60.0 : Math.Max(140.0, widest * 0.12)) * sizeScale;

            for (int i = 0; i < cups.Length; i++)
            {
                AddProjectedSpriteIfVisible(output, cups[i], sizeScale, baseMaxSize, 90.0);
            }

            if (settings.RuckusCameo && ruckus.Active)
            {
                AddProjectedSpriteIfVisible(output, ruckus, sizeScale, baseMaxSize * 0.78, 68.0);
            }

            // Far sprites first, nearer sprites last so nearer ones draw in front.
            if (output.Count > 1)
                output.Sort(DepthDescendingComparer);
        }

        void AddProjectedSpriteIfVisible(
            List<ProjectedSprite> output,
            FlyingSprite sprite,
            double sizeScale,
            double maxSize,
            double referenceSize)
        {
            if (sprite.Z <= MinCupZ) return;

            double k = fov / sprite.Z;
            double cx = centerX + sprite.X * k;
            double cy = centerY + sprite.Y * k;
            double size = ClampDouble(referenceSize * k * sizeScale, 6.0, Math.Max(6.0, maxSize));

            if (cx < -size || cx > width + size || cy < -size || cy > height + size)
                return;

            double alpha = ClampDouble((1300.0 - sprite.Z) / 900.0, 0.0, 1.0);
            var ps = new ProjectedSprite();
            ps.Kind = sprite.Kind;
            ps.Color = settings.MixedColors ? sprite.Color : 0;
            ps.Cx = (float)cx;
            ps.Cy = (float)cy;
            ps.Size = (float)size;
            ps.RotationRadians = (float)sprite.Rot;
            ps.Alpha = (float)alpha;
            ps.Z = sprite.Z;
            output.Add(ps);
        }

        void Initialize(Rectangle[] places, int aheadIndex)
        {
            Rectangle all = places[0];
            for (int i = 1; i < places.Length; i++)
                all = Rectangle.Union(all, places[i]);
            screens = new Rectangle[places.Length];
            widest = 0;
            for (int i = 0; i < places.Length; i++)
            {
                screens[i] = places[i];
                screens[i].Offset(-all.X, -all.Y);
                widest = Math.Max(widest, screens[i].Width);
            }
            width = all.Width;
            height = all.Height;
            ahead = screens[aheadIndex];
            centerX = ahead.X + ahead.Width * 0.5;
            centerY = ahead.Y + ahead.Height * 0.5;
            fov = ComputeFov(ahead.Width);
            BuildStars();
            BuildCups();
            ruckus.Active = false;
            ruckusCooldown = NextRuckusCooldown();
        }

        void BuildStars()
        {
            // Every screen has its own stars and cups, also when the sky is one.
            var all = new List<Star>();
            for (int n = 0; n < screens.Length; n++)
            {
                int count = ComputeStarCount(screens[n].Width, screens[n].Height, settings.StarDensity);
                for (int i = 0; i < count; i++)
                {
                    var s = new Star();
                    s.Home = screens[n];
                    RespawnStar(s, true);
                    all.Add(s);
                }
            }
            stars = all.ToArray();
        }

        void BuildCups()
        {
            var all = new List<FlyingSprite>();
            for (int n = 0; n < screens.Length; n++)
            {
                int count = CountCups(screens[n]);
                for (int i = 0; i < count; i++)
                {
                    var c = new FlyingSprite();
                    c.Kind = SpriteKind.Cup;
                    c.Active = true;
                    c.Home = screens[n];
                    RespawnCup(c);
                    c.Z = 150.0 + ((double)i / count) * 1000.0 + rng.NextDouble() * 120.0;
                    all.Add(c);
                }
            }
            cups = all.ToArray();
        }

        // How many cups start over a screen. In a sky over several screens they have the size they'd have on
        // the one ahead, so a screen that's bigger than that one gets more, but at most four times as many.
        int CountCups(Rectangle screen)
        {
            double share = (double)screen.Width * screen.Height / ((double)ahead.Width * ahead.Height);
            return Math.Max(1, (int)Math.Round(settings.CupCount * Math.Min(4.0, share)));
        }

        void RespawnStar(Star s, bool initial)
        {
            // Match b0r3d 95's 2.2x spread while ensuring stars spawned at z=1000 stay inside
            // wide/4K screens where fov/1000 > 0.45.
            double spread = Math.Min(2.2, MaxStarZ / fov * 0.96);

            s.X = (s.Home.X + rng.NextDouble() * s.Home.Width - centerX) * spread;
            s.Y = (s.Home.Y + rng.NextDouble() * s.Home.Height - centerY) * spread;
            if (initial)
            {
                s.Z = (MinStarZ + 1.0) + rng.NextDouble() * (MaxStarZ - MinStarZ - 1.0);
                s.PZ = s.Z;
            }
            else
            {
                s.Z = MaxStarZ;
                s.PZ = MaxStarZ;
            }
        }

        void RespawnCup(FlyingSprite c)
        {
            c.Z = SpawnCupZMin + rng.NextDouble() * SpawnCupZRange;
            Place(c, c.Home, 1.0, 1.0);
            c.Speed = 110.0 + rng.NextDouble() * 90.0;
            c.Rot = (rng.NextDouble() - 0.5) * 0.8;
            c.RotSpeed = (rng.NextDouble() - 0.5) * 1.2;
            c.Color = nextColor++ % CupColors.Count;
        }

        // Puts a sprite somewhere over a screen, far away. The spread is b0r3d 95's, but never wider than what
        // can be seen at the depth where cups start. Without that limit, most cups on a screen wider than
        // 1920 pixels flew past outside the picture, and a 4K screen was often empty.
        void Place(FlyingSprite sprite, Rectangle screen, double partX, double partY)
        {
            double spread = Math.Min(1.5, SpawnCupZMin / fov);
            sprite.X = (screen.X + screen.Width * (0.5 + (rng.NextDouble() - 0.5) * partX) - centerX) * spread;
            sprite.Y = (screen.Y + screen.Height * (0.5 + (rng.NextDouble() - 0.5) * partY) - centerY) * spread;
        }

        void SpawnRuckus()
        {
            ruckus.Active = true;
            ruckus.Z = 1250.0;
            Place(ruckus, ahead, 2.0 / 3.0, 0.6);
            ruckus.Speed = 135.0 + rng.NextDouble() * 45.0;
            ruckus.Rot = (rng.NextDouble() - 0.5) * 0.6;
            double spinDir = rng.Next(2) == 0 ? -1.0 : 1.0;
            ruckus.RotSpeed = spinDir * (0.65 + rng.NextDouble() * 0.75);
        }

        double NextRuckusCooldown()
        {
            return RuckusMinCooldownSeconds + rng.NextDouble() * RuckusCooldownSpanSeconds;
        }

        static int CompareDepthDescending(ProjectedSprite a, ProjectedSprite b)
        {
            return b.Z.CompareTo(a.Z);
        }

        static double ClampDouble(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
