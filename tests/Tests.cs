using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FlyingCups.Tests
{
    static class TestMain
    {
        static int passed;
        static int failed;

        [STAThread]
        static int Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                Console.WriteLine("FAIL  unhandled UI exception: " + e.Exception);
                Environment.Exit(3);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Console.WriteLine("FAIL  unhandled exception: " + e.ExceptionObject);
                Environment.Exit(3);
            };

            Run("version: assembly carries the version and build stamp", TestVersionAndBuildInfo);
            Run("resources: embedded cupfull.png, cup.ico, ruckus.jpg and circular Ruckus sprite load cleanly", TestEmbeddedResources);

            Run("cli: bare launch and /s /S -s launch fullscreen", TestCliFullscreen);
            Run("cli: /p <HWND> and /p:<HWND> parse preview handle cleanly", TestCliPreview);
            Run("cli: /c and /c:<HWND> parse configure mode and optional parent handle", TestCliConfigure);

            Run("engine: initialization matches b0r3d 95 fov, star density, and cup count", TestEngineInit);
            Run("engine: delta time clamps to <= 0.05s and ignores negative/NaN", TestEngineDeltaTimeClamp);
            Run("engine: stars move, wrap, stay in bounds, and keep brightness in 0.15..1.0", TestEngineStarsWrapAndBounds);
            Run("engine: cups move, scale with speed, respect SpinCups, and wrap into 1000..1300", TestEngineCupsStepAndWrap);
            Run("engine: projected sprites are depth-sorted farthest-first (descending Z)", TestEngineDepthSort);
            Run("engine: Ruckus cameo stays off when disabled and spawns/flies/resets when enabled", TestEngineRuckusCameo);
            Run("engine: resize and live ApplySettings update counts and fov cleanly", TestEngineResizeAndApplySettings);

            Run("engine: a 4K screen shows as many cups as a Full HD one", TestEngineBigScreens);
            Run("engine: mixed colors give every cup one, and off means green", TestEngineMixedColors);
            Run("big sky: one sky lies over all screens, and the flight goes towards the primary one", TestBigSkyLayout);
            Run("big sky: the screens together show the same picture as the whole sky at once", TestBigSkyPicture);
            Run("big sky: a cup flies off one screen and onto the next", TestBigSkyCupCrosses);
            Run("big sky: all windows look into one sky, without it each has its own", TestFullscreenForms);

            Run("settings: defaults match specification", TestSettingsDefaults);
            Run("settings: INI serialize and parse round-trip preserves every field", TestSettingsRoundTrip);
            Run("settings: INI parser clamps out-of-range values and tolerates comments/casing/garbage", TestSettingsClampAndTolerantParse);
            Run("settings: a file from version 1.0 keeps its values and has the new options off", TestSettingsFromVersion10);
            Run("settings: portable-first saves b0r3dFlyingCups.ini when exe folder is writable", TestSettingsPortableFirst);
            Run("settings: falls back to LocalAppData settings.ini when exe folder is read-only", TestSettingsReadOnlyFallback);

            Run("renderer: offscreen render draws stars, cups, and Ruckus cameo cleanly", TestRendererSmoke);
            Run("renderer: a window that only gets the changed parts shows the whole picture", TestRendererChangedParts);
            Run("scan lines: every row keeps its share of the light, once, however many cups overlap", TestScanLines);
            Run("clock: shows the time the way Windows does, or in 24 hours where its signs don't suffice", TestClockText);
            Run("clock: its picture changes with the minute and shows the right dots", TestClockPicture);
            Run("clock: it keeps moving, slowly, and never leaves the screen", TestClockDrift);
            Run("colors: painted cups keep their shape and stay about as bright", TestCupColors);
            Run("speed: three big screens with 20 cups are drawn faster than GDI+ draws one big cup", TestDrawingSpeed);
            Run("ui: SettingsForm initializes controls, footer version/build stamp, and disposes cleanly", TestSettingsFormLayoutAndFooter);
            Run("ui: the new options follow the settings, and the window fits a small screen", TestSettingsFormNewOptions);
            Run("preview: ScreensaverForm attaches as WS_CHILD to parent HWND and detects parent close", TestPreviewParentAttach);

            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        static void Run(string name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("FAIL  " + name + ": " + ex.Message);
            }
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }

        static void TestVersionAndBuildInfo()
        {
            Assembly asm = typeof(Program).Assembly;
            var info = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                asm, typeof(AssemblyInformationalVersionAttribute));
            string expected = Program.Version + "+" + BuildInfo.Commit;
            Check(info != null && info.InformationalVersion == expected,
                "Expected InformationalVersion '" + expected + "', got '" + (info == null ? "null" : info.InformationalVersion) + "'");
            Check(asm.GetName().Version.ToString().StartsWith(Program.Version + "."),
                "Expected AssemblyVersion starting with " + Program.Version + "., got " + asm.GetName().Version);
            Check(!string.IsNullOrEmpty(BuildInfo.Commit), "BuildInfo.Commit is empty");
        }

        static void TestEmbeddedResources()
        {
            using (Bitmap cup = Resources.LoadCupBitmap())
            {
                Check(cup != null, "cupfull.png failed to load from embedded resources");
                Check(cup.Width == 512 && cup.Height == 512, "Expected 512x512 cup bitmap, got " + cup.Width + "x" + cup.Height);
            }

            using (Icon icon = Resources.LoadAppIcon())
            {
                Check(icon != null, "cup.ico failed to load from embedded resources");
                Check(icon.Width > 0 && icon.Height > 0, "cup.ico has invalid dimensions");
            }

            using (Bitmap rawRuckus = Resources.LoadRuckusRawBitmap())
            {
                Check(rawRuckus != null, "ruckus.jpg failed to load from embedded resources");
                Check(rawRuckus.Width > 100 && rawRuckus.Height > 100, "ruckus.jpg has unexpected size");
            }

            using (Bitmap sprite = Resources.LoadRuckusSprite(128))
            {
                Check(sprite != null, "LoadRuckusSprite returned null");
                Check(sprite.Width == 128 && sprite.Height == 128, "Expected 128x128 Ruckus sprite");
                Check(sprite.GetPixel(0, 0).A == 0, "Expected transparent corner on circular Ruckus sprite");
                Check(sprite.GetPixel(64, 64).A == 255, "Expected opaque center on circular Ruckus sprite");
            }
        }

        static void TestCliFullscreen()
        {
            LaunchOptions bare = Program.ParseArgs(new string[0]);
            Check(bare.Mode == ScreenSaverMode.Fullscreen && bare.ParentHandle == IntPtr.Zero, "Bare launch should be Fullscreen");

            LaunchOptions nullArgs = Program.ParseArgs(null);
            Check(nullArgs.Mode == ScreenSaverMode.Fullscreen && nullArgs.ParentHandle == IntPtr.Zero, "Null args should be Fullscreen");

            string[][] variants = new[]
            {
                new[] { "/s" },
                new[] { "/S" },
                new[] { "-s" },
                new[] { "  /S  " }
            };
            for (int i = 0; i < variants.Length; i++)
            {
                LaunchOptions opt = Program.ParseArgs(variants[i]);
                Check(opt.Mode == ScreenSaverMode.Fullscreen, "Variant " + i + " should be Fullscreen");
            }
        }

        static void TestCliPreview()
        {
            LaunchOptions spaceForm = Program.ParseArgs(new[] { "/p", "12345" });
            Check(spaceForm.Mode == ScreenSaverMode.Preview, "/p 12345 should be Preview");
            Check(spaceForm.ParentHandle == new IntPtr(12345), "/p 12345 should parse handle 12345");

            LaunchOptions upperSpace = Program.ParseArgs(new[] { "/P", "54321" });
            Check(upperSpace.Mode == ScreenSaverMode.Preview && upperSpace.ParentHandle == new IntPtr(54321), "/P 54321 failed");

            LaunchOptions colonForm = Program.ParseArgs(new[] { "/p:12345" });
            Check(colonForm.Mode == ScreenSaverMode.Preview && colonForm.ParentHandle == new IntPtr(12345), "/p:12345 failed");

            LaunchOptions dashColon = Program.ParseArgs(new[] { "-P:98765" });
            Check(dashColon.Mode == ScreenSaverMode.Preview && dashColon.ParentHandle == new IntPtr(98765), "-P:98765 failed");

            LaunchOptions missingHwnd = Program.ParseArgs(new[] { "/p" });
            Check(missingHwnd.Mode == ScreenSaverMode.Preview && missingHwnd.ParentHandle == IntPtr.Zero, "/p without HWND should yield IntPtr.Zero");

            LaunchOptions badHwnd = Program.ParseArgs(new[] { "/p:not_a_number" });
            Check(badHwnd.Mode == ScreenSaverMode.Preview && badHwnd.ParentHandle == IntPtr.Zero, "/p:not_a_number should yield IntPtr.Zero");

            if (IntPtr.Size == 8)
            {
                long wide = 0x123456789L;
                LaunchOptions wideOpt = Program.ParseArgs(new[] { "/p:" + wide });
                Check(wideOpt.Mode == ScreenSaverMode.Preview && wideOpt.ParentHandle == new IntPtr(wide), "64-bit HWND failed");
            }
        }

        static void TestCliConfigure()
        {
            LaunchOptions bareC = Program.ParseArgs(new[] { "/c" });
            Check(bareC.Mode == ScreenSaverMode.Configure && bareC.ParentHandle == IntPtr.Zero, "/c should be Configure with Zero handle");

            LaunchOptions upperC = Program.ParseArgs(new[] { "/C" });
            Check(upperC.Mode == ScreenSaverMode.Configure && upperC.ParentHandle == IntPtr.Zero, "/C failed");

            LaunchOptions colonC = Program.ParseArgs(new[] { "/c:999" });
            Check(colonC.Mode == ScreenSaverMode.Configure && colonC.ParentHandle == new IntPtr(999), "/c:999 should parse handle 999");

            LaunchOptions spaceC = Program.ParseArgs(new[] { "-c", "777" });
            Check(spaceC.Mode == ScreenSaverMode.Configure && spaceC.ParentHandle == new IntPtr(777), "-c 777 should parse handle 777");
        }

        static void TestEngineInit()
        {
            Check(Math.Abs(StarfieldEngine.ComputeFov(200) - 180.0) < 0.001, "Small viewport FOV should clamp to 180");
            Check(Math.Abs(StarfieldEngine.ComputeFov(1920) - 672.0) < 0.001, "1920px viewport FOV should be 672");

            var settings = new Settings();
            var engine = new StarfieldEngine(1920, 1080, settings, new Random(42));
            Check(engine.Width == 1920 && engine.Height == 1080, "Engine dimensions mismatch");
            Check(engine.Stars.Length == 450, "Expected 450 stars at 1920x1080 100%, got " + engine.Stars.Length);
            Check(engine.Cups.Length == 7, "Expected 7 default cups, got " + engine.Cups.Length);

            var zeroStars = new Settings { StarDensity = 0, CupCount = 12 };
            var engineZero = new StarfieldEngine(800, 600, zeroStars, new Random(42));
            Check(engineZero.Stars.Length == 0, "Expected 0 stars when StarDensity=0");
            Check(engineZero.Cups.Length == 12, "Expected 12 cups when CupCount=12");

            var doubleStars = new Settings { StarDensity = 200 };
            var engineDouble = new StarfieldEngine(1920, 1080, doubleStars, new Random(42));
            Check(engineDouble.Stars.Length == 900, "Expected 900 stars at 200% density, got " + engineDouble.Stars.Length);
        }

        static void TestEngineDeltaTimeClamp()
        {
            var s = new Settings { Speed = 100, StarDensity = 100, CupCount = 5 };
            var eClamped = new StarfieldEngine(1000, 800, s, new Random(7));
            var eExact = new StarfieldEngine(1000, 800, s, new Random(7));

            eClamped.Step(2.5);
            eExact.Step(StarfieldEngine.MaxDeltaTime);

            Check(Math.Abs(eClamped.ElapsedTime - StarfieldEngine.MaxDeltaTime) < 1e-9,
                "ElapsedTime should clamp dt to MaxDeltaTime");
            for (int i = 0; i < eClamped.Cups.Length; i++)
            {
                Check(Math.Abs(eClamped.Cups[i].Z - eExact.Cups[i].Z) < 1e-9,
                    "Oversized dt did not clamp identically to MaxDeltaTime for cup " + i);
            }

            double zBefore = eExact.Cups[0].Z;
            eExact.Step(-1.0);
            eExact.Step(double.NaN);
            eExact.Step(double.PositiveInfinity);
            Check(Math.Abs(eExact.Cups[0].Z - zBefore) < 1e-9, "Negative/NaN/Infinity dt should not move cups");
        }

        static void TestEngineStarsWrapAndBounds()
        {
            var engine = new StarfieldEngine(1280, 720, new Settings(), new Random(101));
            var visible = new List<ProjectedStar>();

            for (int frame = 0; frame < 300; frame++)
            {
                engine.Step(0.016);
                for (int i = 0; i < engine.Stars.Length; i++)
                {
                    Star s = engine.Stars[i];
                    Check(s.Z > StarfieldEngine.MinStarZ && s.Z <= StarfieldEngine.MaxStarZ,
                        "Star Z out of bounds: " + s.Z);
                }

                engine.GetVisibleStars(visible);
                for (int i = 0; i < visible.Count; i++)
                {
                    ProjectedStar ps = visible[i];
                    Check(ps.Sx >= 0f && ps.Sx < 1280f && ps.Sy >= 0f && ps.Sy < 720f,
                        "Projected visible star out of viewport bounds");
                    Check(ps.Brightness >= 0.15f - 1e-4f && ps.Brightness <= 1.0f + 1e-4f,
                        "Star brightness out of 0.15..1.0 range: " + ps.Brightness);
                }
            }
            Check(visible.Count > 50, "Expected plenty of visible stars after 300 frames, got " + visible.Count);
        }

        static void TestEngineCupsStepAndWrap()
        {
            var sFast = new Settings { Speed = 200, SpinCups = true, CupCount = 4 };
            var sSlow = new Settings { Speed = 100, SpinCups = false, CupCount = 4 };

            var eFast = new StarfieldEngine(1280, 720, sFast, new Random(55));
            var eSlow = new StarfieldEngine(1280, 720, sSlow, new Random(55));

            double z0 = eFast.Cups[0].Z;
            double rot0 = eFast.Cups[0].Rot;
            double speed0 = eFast.Cups[0].Speed;
            double rotSpeed0 = eFast.Cups[0].RotSpeed;

            // Ensure cup 0 won't wrap on a single step
            eFast.Cups[0].Z = 500.0;
            eSlow.Cups[0].Z = 500.0;

            eFast.Step(0.02);
            eSlow.Step(0.02);

            double fastDeltaZ = 500.0 - eFast.Cups[0].Z;
            double slowDeltaZ = 500.0 - eSlow.Cups[0].Z;
            Check(Math.Abs(fastDeltaZ - slowDeltaZ * 2.0) < 1e-6, "200% speed should move twice as fast as 100%");
            Check(Math.Abs((eFast.Cups[0].Rot - rot0) - rotSpeed0 * 0.02) < 1e-6, "SpinCups=true should advance rotation by rotSpeed * dt");
            Check(Math.Abs(eSlow.Cups[0].Rot - rot0) < 1e-9, "SpinCups=false should keep rotation constant");
            Check(z0 > 0 && speed0 >= 110.0 && speed0 <= 200.0, "Initial cup speed out of range");

            // Force cup 0 near wrap threshold and verify wrap into [1000, 1300]
            eFast.Cups[0].Z = 31.0;
            eFast.Step(0.05);
            Check(eFast.Cups[0].Z >= 1000.0 && eFast.Cups[0].Z <= 1300.0,
                "Wrapped cup Z should reset into [1000, 1300], got " + eFast.Cups[0].Z);
        }

        static void TestEngineDepthSort()
        {
            var settings = new Settings { CupCount = 10, RuckusCameo = true };
            var engine = new StarfieldEngine(1280, 720, settings, new Random(99));

            // Place every cup + Ruckus at center (0, 0) with scrambled Z values so all are visible
            double[] zs = { 180, 950, 420, 1100, 310, 760, 120, 640, 880, 505 };
            for (int i = 0; i < engine.Cups.Length; i++)
            {
                engine.Cups[i].X = 0;
                engine.Cups[i].Y = 0;
                engine.Cups[i].Z = zs[i];
            }
            engine.TriggerRuckusCameoNow();
            engine.Ruckus.X = 0;
            engine.Ruckus.Y = 0;
            engine.Ruckus.Z = 475;

            var sprites = new List<ProjectedSprite>();
            engine.GetDepthSortedSprites(sprites);
            Check(sprites.Count == 11, "Expected 10 cups + 1 Ruckus sprite, got " + sprites.Count);

            bool sawRuckus = false;
            for (int i = 0; i < sprites.Count; i++)
            {
                if (sprites[i].Kind == SpriteKind.Ruckus) sawRuckus = true;
                if (i > 0)
                {
                    Check(sprites[i - 1].Z >= sprites[i].Z,
                        "Sprites not sorted descending by Z at index " + i + ": " + sprites[i - 1].Z + " < " + sprites[i].Z);
                }
            }
            Check(sawRuckus, "Active Ruckus cameo should appear in depth-sorted sprites");
        }

        static void TestEngineRuckusCameo()
        {
            // Disabled: never spawns even after 120 seconds
            var offEngine = new StarfieldEngine(1280, 720, new Settings { RuckusCameo = false }, new Random(12));
            offEngine.TriggerRuckusCameoNow();
            Check(!offEngine.Ruckus.Active, "TriggerRuckusCameoNow should stay inactive when disabled");
            for (int i = 0; i < 2400; i++)
            {
                offEngine.Step(0.05);
                Check(!offEngine.Ruckus.Active, "Ruckus spawned while disabled");
            }

            // Enabled: spawns after cooldown, flies past, and deactivates cleanly
            var onEngine = new StarfieldEngine(1280, 720, new Settings { RuckusCameo = true }, new Random(12));
            Check(!onEngine.Ruckus.Active, "Ruckus should start inactive on cooldown");

            bool spawned = false;
            bool finishedPass = false;
            for (int i = 0; i < 2000; i++)
            {
                onEngine.Step(0.05);
                if (!spawned && onEngine.Ruckus.Active)
                {
                    spawned = true;
                }
                else if (spawned && !onEngine.Ruckus.Active)
                {
                    finishedPass = true;
                    break;
                }
            }
            Check(spawned, "Ruckus never spawned within 100s when enabled");
            Check(finishedPass, "Ruckus never completed its pass through space");
            Check(onEngine.RuckusCooldown >= StarfieldEngine.RuckusMinCooldownSeconds,
                "Ruckus cooldown did not reset after pass: " + onEngine.RuckusCooldown);
        }

        static void TestEngineResizeAndApplySettings()
        {
            var engine = new StarfieldEngine(320, 200, new Settings { CupCount = 3, StarDensity = 50, RuckusCameo = true }, new Random(8));
            engine.TriggerRuckusCameoNow();
            Check(engine.Ruckus.Active, "Expected Ruckus active before disabling");

            engine.ApplySettings(new Settings { CupCount = 15, StarDensity = 150, RuckusCameo = false });
            Check(engine.Cups.Length == 15, "ApplySettings did not update cup count");
            Check(!engine.Ruckus.Active, "ApplySettings disabling RuckusCameo should deactivate active cameo");

            engine.Resize(1920, 1080);
            Check(engine.Width == 1920 && engine.Height == 1080, "Resize did not update dimensions");
            Check(Math.Abs(engine.Fov - 672.0) < 0.001, "Resize did not update FOV");
        }

        // How many cups can be seen on average: their middle is on the screen and they aren't too faint
        static double CountSeenCups(int width, int height)
        {
            var engine = new StarfieldEngine(width, height, new Settings(), new Random(77));
            var sprites = new List<ProjectedSprite>();
            int seen = 0;
            for (int second = 0; second < 1500; second++)
            {
                for (int i = 0; i < 20; i++)
                    engine.Step(0.05);
                engine.GetDepthSortedSprites(sprites);
                foreach (ProjectedSprite sp in sprites)
                {
                    if (sp.Cx >= 0 && sp.Cx <= width && sp.Cy >= 0 && sp.Cy <= height && sp.Alpha > 0.1f) seen++;
                }
            }
            return seen / 1500.0;
        }

        static void TestEngineBigScreens()
        {
            double fullHd = CountSeenCups(1920, 1080);
            Check(fullHd > 2.5 && fullHd < 3.5, "Expected about 3 of 7 cups in view on 1920x1080, got " + fullHd);
            foreach (Size size in new[] { new Size(2560, 1440), new Size(3440, 1440), new Size(3840, 2160) })
            {
                double seen = CountSeenCups(size.Width, size.Height);
                Check(Math.Abs(seen - fullHd) < 0.35, size.Width + "x" + size.Height + " shows " + seen + " cups, Full HD " + fullHd);
            }
        }

        static void TestEngineMixedColors()
        {
            var sprites = new List<ProjectedSprite>();
            var engine = new StarfieldEngine(1280, 720, new Settings { CupCount = 12 }, new Random(4));
            for (int i = 0; i < engine.Cups.Length; i++)
            {
                engine.Cups[i].X = 0;
                engine.Cups[i].Y = 0;
                engine.Cups[i].Z = 300 + i;
            }
            engine.GetDepthSortedSprites(sprites);
            Check(sprites.Count == 12, "Expected all 12 cups in view");
            foreach (ProjectedSprite sp in sprites)
                Check(sp.Color == 0, "Without mixed colors every cup is green");

            engine.ApplySettings(new Settings { CupCount = 12, MixedColors = true });
            engine.GetDepthSortedSprites(sprites);
            var count = new int[CupColors.Count];
            foreach (ProjectedSprite sp in sprites)
                count[sp.Color]++;
            for (int i = 0; i < count.Length; i++)
                Check(count[i] == 2, "Expected each color twice among 12 cups, color " + i + " came " + count[i] + " times");
        }

        // A 4K TV left of the primary monitor and a little higher, and a small monitor on its right
        static readonly Rectangle[] ThreeMonitors =
        {
            new Rectangle(-1280, -300, 1280, 720),
            new Rectangle(0, 0, 640, 360),
            new Rectangle(640, 40, 500, 300)
        };

        static void TestBigSkyLayout()
        {
            var engine = new StarfieldEngine(ThreeMonitors, 1, new Settings { CupCount = 5, BigSky = true }, new Random(9));
            Check(engine.Width == 2420 && engine.Height == 720, "Expected a sky of 2420x720, got " + engine.Width + "x" + engine.Height);
            Check(engine.GetScreen(0) == new Rectangle(0, 0, 1280, 720), "First screen misplaced: " + engine.GetScreen(0));
            Check(engine.GetScreen(1) == new Rectangle(1280, 300, 640, 360), "Primary screen misplaced: " + engine.GetScreen(1));
            Check(engine.GetScreen(2) == new Rectangle(1920, 340, 500, 300), "Third screen misplaced: " + engine.GetScreen(2));
            Check(Math.Abs(engine.Fov - StarfieldEngine.ComputeFov(640)) < 0.001, "The primary screen sets the perspective");
            Check(engine.Stars.Length == StarfieldEngine.ComputeStarCount(1280, 720, 100) + StarfieldEngine.ComputeStarCount(640, 360, 100) + StarfieldEngine.ComputeStarCount(500, 300, 100),
                "Every screen brings its own stars, got " + engine.Stars.Length);

            // The first screen is four times as big as the primary one, the third about two thirds of it.
            Check(engine.Cups.Length == 20 + 5 + 3, "Expected 28 cups, got " + engine.Cups.Length);

            // What has no sideways position is exactly ahead: in the middle of the primary screen.
            engine.Cups[0].X = 0;
            engine.Cups[0].Y = 0;
            engine.Cups[0].Z = 31;
            var sprites = new List<ProjectedSprite>();
            engine.GetDepthSortedSprites(sprites);
            ProjectedSprite nearest = sprites[sprites.Count - 1];
            Check(nearest.Cx == 1600f && nearest.Cy == 480f, "The flight goes to " + nearest.Cx + "," + nearest.Cy + " instead of 1600,480");

            // Stars and cups come up everywhere, also far from the primary screen.
            var stars = new List<ProjectedStar>();
            var starsOn = new int[3];
            var cupsOn = new int[3];
            for (int n = 0; n < 4000; n++)
            {
                engine.Step(0.05);
                if (n % 20 != 0) continue;
                engine.GetVisibleStars(stars);
                engine.GetDepthSortedSprites(sprites);
                for (int i = 0; i < 3; i++)
                {
                    foreach (ProjectedStar s in stars)
                        if (engine.GetScreen(i).Contains((int)s.Sx, (int)s.Sy)) starsOn[i]++;
                    foreach (ProjectedSprite sp in sprites)
                        if (engine.GetScreen(i).Contains((int)sp.Cx, (int)sp.Cy)) cupsOn[i]++;
                }
            }
            for (int i = 0; i < 3; i++)
                Check(starsOn[i] > 200 * 30 && cupsOn[i] > 200 * 0.8, "Screen " + i + " is too empty: " + starsOn[i] / 200.0 + " stars and " + cupsOn[i] / 200.0 + " cups on average");
        }

        static int[] Draw(StarfieldRenderer renderer, StarfieldEngine engine, Rectangle screen, bool clock)
        {
            renderer.Draw(engine, screen, clock);
            var pixels = new int[screen.Width * screen.Height];
            using (var bmp = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                    renderer.CopyTo(g);
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, screen.Width, screen.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                bmp.UnlockBits(data);
            }
            return pixels;
        }

        static int Difference(int one, int other)
        {
            int most = 0;
            for (int shift = 0; shift < 24; shift += 8)
                most = Math.Max(most, Math.Abs((one >> shift & 255) - (other >> shift & 255)));
            return most;
        }

        static void TestBigSkyPicture()
        {
            var settings = new Settings { CupCount = 9, StarDensity = 200, MixedColors = true, RuckusCameo = true, BigSky = true };
            var engine = new StarfieldEngine(ThreeMonitors, 1, settings, new Random(15));
            engine.TriggerRuckusCameoNow();
            using (var whole = new StarfieldRenderer())
            {
                for (int i = 0; i < 3; i++)
                {
                    Rectangle screen = engine.GetScreen(i);
                    using (var part = new StarfieldRenderer())
                    {
                        for (int n = 0; n < 12; n++)
                        {
                            engine.Step(0.05);
                            int[] all = Draw(whole, engine, new Rectangle(0, 0, engine.Width, engine.Height), false);
                            int[] own = Draw(part, engine, screen, false);
                            int lit = 0;
                            for (int p = 0; p < own.Length; p++)
                            {
                                int x = p % screen.Width;
                                int y = p / screen.Width;
                                int there = all[(screen.Y + y) * engine.Width + screen.X + x];
                                if ((own[p] & 0xFFFFFF) != 0) lit++;

                                // Rounding may differ a little, since the places are counted from another corner.
                                if (Difference(own[p], there) > 4)
                                    throw new Exception("Screen " + i + " shows something else at " + x + "," + y + ": " + (own[p] & 0xFFFFFF).ToString("x6") + " instead of " + (there & 0xFFFFFF).ToString("x6"));
                            }
                            Check(lit > 100, "Screen " + i + " is empty");
                        }
                    }
                }
            }
        }

        static void TestBigSkyCupCrosses()
        {
            var engine = new StarfieldEngine(ThreeMonitors, 1, new Settings { CupCount = 1, StarDensity = 0, BigSky = true }, new Random(2));
            for (int i = 1; i < engine.Cups.Length; i++)
            {
                engine.Cups[i].X = 1e6;
                engine.Cups[i].Speed = 0;
            }
            FlyingSprite cup = engine.Cups[0];
            cup.X = -500;
            cup.Y = 0;
            cup.Z = 1000;
            cup.Speed = 150;

            Rectangle left = engine.GetScreen(0);
            Rectangle primary = engine.GetScreen(1);
            bool onlyPrimary = false;
            bool onBoth = false;
            bool onlyLeft = false;
            using (var leftRenderer = new StarfieldRenderer())
            using (var primaryRenderer = new StarfieldRenderer())
            {
                while (cup.Z > 100)
                {
                    engine.Step(0.05);
                    bool l = Array.Exists(Draw(leftRenderer, engine, left, false), p => (p & 0xFFFFFF) != 0);
                    bool m = Array.Exists(Draw(primaryRenderer, engine, primary, false), p => (p & 0xFFFFFF) != 0);
                    if (m && !l) { onlyPrimary = true; Check(!onBoth && !onlyLeft, "The cup came back"); }
                    if (m && l) { onBoth = true; Check(onlyPrimary && !onlyLeft, "The cup jumped"); }
                    if (l && !m) { onlyLeft = true; Check(onBoth, "The cup was never on both screens at once"); }
                }
            }
            Check(onlyLeft, "The cup never got to the screen on the left");
        }

        static void TestFullscreenForms()
        {
            // The windows are only made here, never shown. Windows Forms keeps a window no bigger than the real
            // desktop, and a build machine has a small one, so the monitors are half as big.
            Rectangle[] monitors = Array.ConvertAll(ThreeMonitors, m => new Rectangle(m.X / 2, m.Y / 2, m.Width / 2, m.Height / 2));
            var settings = new Settings { BigSky = true, Clock = ClockPlace.PrimaryMonitor };
            ScreensaverForm[] forms = Program.CreateForms(monitors, 1, settings, delegate { }, Point.Empty);
            try
            {
                Check(forms.Length == 3, "Expected a window for each monitor");
                for (int i = 0; i < 3; i++)
                {
                    Check(forms[i].Bounds == monitors[i], "Window " + i + " isn't on its monitor: " + forms[i].Bounds);
                    Check(forms[i].Flight == forms[0].Flight, "Window " + i + " has a sky of its own");
                    Check(forms[i].View == forms[0].Flight.Engine.GetScreen(i), "Window " + i + " shows the wrong part: " + forms[i].View);
                    Check(forms[i].ShowsClock == (i == 1), "The clock belongs on the primary monitor only");
                }
                Check(forms[0].Flight.Engine.Width == 1210, "Making the windows changed the size of the sky");
            }
            finally { foreach (ScreensaverForm form in forms) form.Dispose(); }

            settings = new Settings { BigSky = false, Clock = ClockPlace.AllMonitors };
            forms = Program.CreateForms(monitors, 1, settings, delegate { }, Point.Empty);
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    Check(i == 0 || forms[i].Flight != forms[0].Flight, "Two windows share a sky");
                    Check(forms[i].View == new Rectangle(Point.Empty, monitors[i].Size), "Window " + i + " doesn't show all of its sky");
                    Check(forms[i].ShowsClock, "The clock is missing on window " + i);
                }
            }
            finally { foreach (ScreensaverForm form in forms) form.Dispose(); }

            // One monitor: there's nothing to join.
            forms = Program.CreateForms(new[] { monitors[0] }, 0, new Settings { BigSky = true }, delegate { }, Point.Empty);
            Check(forms[0].Flight.Engine.Cups.Length == 7 && !forms[0].ShowsClock, "A single monitor got the wrong sky");
            forms[0].Dispose();
        }

        static void TestSettingsDefaults()
        {
            var s = new Settings();
            Check(!s.MixedColors && s.Clock == ClockPlace.Off && !s.ScanLines && !s.BigSky, "The options that are new in 1.1 should be off");
            Check(s.CupCount == 7, "Default CupCount should be 7");
            Check(s.Speed == 100, "Default Speed should be 100");
            Check(s.StarDensity == 100, "Default StarDensity should be 100");
            Check(s.CupSize == 100, "Default CupSize should be 100");
            Check(s.SpinCups, "Default SpinCups should be true");
            Check(s.MultiMonitor == MultiMonitorMode.All, "Default MultiMonitor should be All");
            Check(!s.RuckusCameo, "Default RuckusCameo should be false");
        }

        static void TestSettingsRoundTrip()
        {
            var orig = new Settings();
            orig.CupCount = 14;
            orig.Speed = 175;
            orig.StarDensity = 45;
            orig.CupSize = 155;
            orig.SpinCups = false;
            orig.MultiMonitor = MultiMonitorMode.PrimaryOnly;
            orig.RuckusCameo = true;
            orig.MixedColors = true;
            orig.Clock = ClockPlace.AllMonitors;
            orig.ScanLines = true;
            orig.BigSky = true;

            string ini = orig.Serialize();
            Settings loaded = Settings.Parse(ini);
            Check(loaded.MixedColors && loaded.Clock == ClockPlace.AllMonitors && loaded.ScanLines && loaded.BigSky, "The new options' round-trip failed");
            Settings copy = loaded.Clone();
            Check(copy.MixedColors && copy.Clock == ClockPlace.AllMonitors && copy.ScanLines && copy.BigSky, "Clone lost a new option");
            copy.ResetDefaults();
            Check(copy.Serialize() == new Settings().Serialize(), "ResetDefaults left something behind");
            orig.Clock = ClockPlace.PrimaryMonitor;
            Check(Settings.Parse(orig.Serialize()).Clock == ClockPlace.PrimaryMonitor, "The clock's place didn't round-trip");

            Check(loaded.CupCount == 14, "CupCount round-trip failed");
            Check(loaded.Speed == 175, "Speed round-trip failed");
            Check(loaded.StarDensity == 45, "StarDensity round-trip failed");
            Check(loaded.CupSize == 155, "CupSize round-trip failed");
            Check(!loaded.SpinCups, "SpinCups round-trip failed");
            Check(loaded.MultiMonitor == MultiMonitorMode.PrimaryOnly, "MultiMonitor round-trip failed");
            Check(loaded.RuckusCameo, "RuckusCameo round-trip failed");
        }

        static void TestSettingsClampAndTolerantParse()
        {
            string rawHigh =
                "[FlyingCups]\r\n" +
                "; comment line\r\n" +
                "# another comment\r\n" +
                "CupCount = 999\r\n" +
                "Speed = 9999\r\n" +
                "StarDensity = 500\r\n" +
                "CupSize = 999\r\n" +
                "SpinCups = yes\r\n" +
                "MultiMonitor = primary_only\r\n" +
                "RuckusCameo = 1\r\n" +
                "MixedColors = on\r\n" +
                "Clock = primary\r\n" +
                "ScanLines = YES\r\n" +
                "BigSky = 1\r\n" +
                "GarbageLineWithoutEquals\r\n";

            Settings high = Settings.Parse(rawHigh);
            Check(high.CupCount == Settings.MaxCupCount, "CupCount high clamp failed");
            Check(high.Speed == Settings.MaxSpeed, "Speed high clamp failed");
            Check(high.StarDensity == Settings.MaxStarDensity, "StarDensity high clamp failed");
            Check(high.CupSize == Settings.MaxCupSize, "CupSize high clamp failed");
            Check(high.SpinCups, "SpinCups=yes failed");
            Check(high.MultiMonitor == MultiMonitorMode.PrimaryOnly, "MultiMonitor=primary_only failed");
            Check(high.RuckusCameo, "RuckusCameo=1 failed");
            Check(high.MixedColors && high.Clock == ClockPlace.PrimaryMonitor && high.ScanLines && high.BigSky, "Other spellings of the new options failed");

            string rawLow =
                "cup_count=-10\n" +
                "speed=1\n" +
                "star_density=-50\n" +
                "cup_size=5\n" +
                "spin_cups=off\n" +
                "multi_monitor=invalid_value\n" +
                "ruckus_cameo=not_a_bool\n" +
                "mixed_colors=maybe\n" +
                "clock=7\n" +
                "scan_lines=\n" +
                "big_sky=2\n";

            Settings low = Settings.Parse(rawLow);
            Check(low.CupCount == Settings.MinCupCount, "CupCount low clamp failed");
            Check(low.Speed == Settings.MinSpeed, "Speed low clamp failed");
            Check(low.StarDensity == Settings.MinStarDensity, "StarDensity low clamp failed");
            Check(low.CupSize == Settings.MinCupSize, "CupSize low clamp failed");
            Check(!low.SpinCups, "SpinCups=off failed");
            Check(low.MultiMonitor == Settings.DefaultMultiMonitor, "Invalid MultiMonitor should keep default");
            Check(low.RuckusCameo == Settings.DefaultRuckusCameo, "Invalid RuckusCameo should keep default");
            Check(!low.MixedColors && low.Clock == ClockPlace.Off && !low.ScanLines && !low.BigSky, "Invalid new options should stay off");
            Check(Settings.Parse("clock=on").Clock == ClockPlace.PrimaryMonitor && Settings.Parse("clock=all").Clock == ClockPlace.AllMonitors, "Short words for the clock failed");
            Check(new Settings { Clock = (ClockPlace)9 }.Clone().Clock == ClockPlace.Off, "An unknown place for the clock should be off");
        }

        static void TestSettingsFromVersion10()
        {
            Settings s = Settings.Parse("# b0r3d Flying Cups settings\r\ncup_count=12\r\nspeed=100\r\nstar_density=100\r\ncup_size=100\r\nspin_cups=true\r\nmulti_monitor=All\r\nruckus_cameo=true\r\n");
            Check(s.CupCount == 12 && s.RuckusCameo && s.SpinCups, "A value got lost");
            Check(!s.MixedColors && s.Clock == ClockPlace.Off && !s.ScanLines && !s.BigSky, "A new option came on by itself");
        }

        static void TestSettingsPortableFirst()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "FlyingCupsTest-Portable-" + Guid.NewGuid().ToString("N"));
            string portableDir = Path.Combine(tempRoot, "exe");
            string fallbackDir = Path.Combine(tempRoot, "localappdata");
            Directory.CreateDirectory(portableDir);

            try
            {
                Settings.WritabilityChecker = null;
                var saved = new Settings { CupCount = 11, Speed = 140, RuckusCameo = true };
                string writtenPath = saved.SaveTo(portableDir, fallbackDir);

                string expectedPortable = Path.Combine(portableDir, Settings.PortableFileName);
                Check(string.Equals(writtenPath, expectedPortable, StringComparison.OrdinalIgnoreCase),
                    "Expected portable path " + expectedPortable + ", got " + writtenPath);
                Check(File.Exists(expectedPortable), "Portable INI file was not created");
                Check(!Directory.Exists(fallbackDir), "Fallback dir should not be created when portable dir is writable");

                Settings loaded = Settings.LoadFrom(portableDir, fallbackDir);
                Check(loaded.CupCount == 11 && loaded.Speed == 140 && loaded.RuckusCameo,
                    "Portable INI did not round-trip cleanly");
            }
            finally
            {
                Settings.WritabilityChecker = null;
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestSettingsReadOnlyFallback()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "FlyingCupsTest-Fallback-" + Guid.NewGuid().ToString("N"));
            string fakeSystem32 = Path.Combine(tempRoot, "readonly_system32");
            string fallbackDir = Path.Combine(tempRoot, "localappdata");
            Directory.CreateDirectory(fakeSystem32);

            try
            {
                // Simulate a read-only installation folder like C:\Windows\System32
                Settings.WritabilityChecker = delegate(string dir)
                {
                    if (string.Equals(dir, fakeSystem32, StringComparison.OrdinalIgnoreCase))
                        return false;
                    return Settings.ProbeDirectoryWritable(dir);
                };

                var saved = new Settings
                {
                    CupCount = 18,
                    Speed = 80,
                    StarDensity = 150,
                    CupSize = 120,
                    SpinCups = false,
                    MultiMonitor = MultiMonitorMode.PrimaryOnly,
                    RuckusCameo = true
                };

                string writtenPath = saved.SaveTo(fakeSystem32, fallbackDir);
                string expectedFallback = Path.Combine(fallbackDir, Settings.FallbackFileName);

                Check(string.Equals(writtenPath, expectedFallback, StringComparison.OrdinalIgnoreCase),
                    "Expected fallback path " + expectedFallback + ", got " + writtenPath);
                Check(File.Exists(expectedFallback), "Fallback settings.ini was not created");
                Check(!File.Exists(Path.Combine(fakeSystem32, Settings.PortableFileName)),
                    "Should not write portable INI into read-only folder");

                Settings loaded = Settings.LoadFrom(fakeSystem32, fallbackDir);
                Check(loaded.CupCount == 18 && loaded.Speed == 80 && loaded.StarDensity == 150 &&
                      loaded.CupSize == 120 && !loaded.SpinCups &&
                      loaded.MultiMonitor == MultiMonitorMode.PrimaryOnly && loaded.RuckusCameo,
                    "Fallback settings.ini did not round-trip cleanly");
            }
            finally
            {
                Settings.WritabilityChecker = null;
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestRendererSmoke()
        {
            var settings = new Settings { CupCount = 7, StarDensity = 100, RuckusCameo = true };
            var engine = new StarfieldEngine(320, 200, settings, new Random(123));
            engine.TriggerRuckusCameoNow();
            engine.Ruckus.X = 0;
            engine.Ruckus.Y = 0;
            engine.Ruckus.Z = 400;
            engine.Step(0.016);

            using (var renderer = new StarfieldRenderer())
            using (var bmp = new Bitmap(320, 200, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                renderer.Render(g, engine);

                int nonBlack = 0;
                for (int y = 0; y < bmp.Height; y += 2)
                {
                    for (int x = 0; x < bmp.Width; x += 2)
                    {
                        Color c = bmp.GetPixel(x, y);
                        if (c.R > 0 || c.G > 0 || c.B > 0)
                            nonBlack++;
                    }
                }
                Check(nonBlack > 50, "Expected visible rendered pixels on offscreen frame, got " + nonBlack);
            }
        }

        static void TestRendererChangedParts()
        {
            CheckChangedParts(new Settings { CupCount = 12, RuckusCameo = true });
            CheckChangedParts(new Settings { CupCount = 12, RuckusCameo = true, StarDensity = 200, Speed = 250, MixedColors = true, Clock = ClockPlace.PrimaryMonitor, ScanLines = true });
        }

        static void CheckChangedParts(Settings settings)
        {
            const int Width = 900;
            const int Height = 500;
            var engine = new StarfieldEngine(Width, Height, settings, new Random(31));
            engine.TriggerRuckusCameoNow();

            // Something else than black, so the first frame has to cover all of it
            var window = new int[Width * Height];
            for (int i = 0; i < window.Length; i++)
                window[i] = 0x123456;
            var frame = new int[Width * Height];

            using (var renderer = new StarfieldRenderer())
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppRgb))
            {
                for (int n = 0; n < 40; n++)
                {
                    engine.Step(0.04);
                    renderer.Draw(engine);
                    using (Graphics g = Graphics.FromImage(bmp))
                        renderer.CopyTo(g);
                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    Marshal.Copy(data.Scan0, frame, 0, frame.Length);
                    bmp.UnlockBits(data);

                    IntPtr changed = renderer.CreateChangedRegion();
                    using (Region region = Region.FromHrgn(changed))
                    using (var asIs = new Matrix())
                    {
                        foreach (RectangleF part in region.GetRegionScans(asIs))
                        {
                            for (int y = (int)part.Top; y < (int)part.Bottom; y++)
                                Array.Copy(frame, y * Width + (int)part.Left, window, y * Width + (int)part.Left, (int)part.Width);
                        }
                    }
                    NativeMethods.DeleteObject(changed);

                    for (int i = 0; i < frame.Length; i++)
                    {
                        if (((window[i] ^ frame[i]) & 0xFFFFFF) != 0)
                            throw new Exception("Frame " + n + " changed pixel " + i % Width + "," + i / Width + " without saying so");
                    }
                }
            }
        }

        static void TestScanLines()
        {
            Check(StarfieldRenderer.GetScanLines(112).Length == 2 && StarfieldRenderer.GetScanLines(768).Length == 2 &&
                  StarfieldRenderer.GetScanLines(1080).Length == 3 && StarfieldRenderer.GetScanLines(2160).Length == 6, "About 360 lines, but never thinner than two pixels");
            foreach (int height in new[] { 112, 1080, 1440, 2160 })
            {
                int[] shares = StarfieldRenderer.GetScanLines(height);
                int most = 0;
                int least = 256;
                foreach (int share in shares)
                {
                    most = Math.Max(most, share);
                    least = Math.Min(least, share);
                }
                Check(most > 215 && most <= 256 && least < 130 && least > 90, "Lines on a screen " + height + " high go from " + least + " to " + most);
            }

            // Many big cups on top of each other, once without the lines and once with them
            var settings = new Settings { CupCount = 20, CupSize = 180, RuckusCameo = true };
            var engine = new StarfieldEngine(1601, 1080, settings, new Random(6));
            engine.TriggerRuckusCameoNow();
            for (int i = 0; i < 100; i++) engine.Step(0.05);
            int[] rows = StarfieldRenderer.GetScanLines(1080);
            using (var renderer = new StarfieldRenderer())
            {
                int[] plain = Draw(renderer, engine, engine.GetScreen(0), false);
                settings.ScanLines = true;
                engine.ApplySettings(settings);
                int[] lines = Draw(renderer, engine, engine.GetScreen(0), false);
                int lit = 0;
                for (int i = 0; i < plain.Length; i++)
                {
                    int share = rows[i / 1601 % rows.Length];
                    for (int shift = 0; shift < 24; shift += 8)
                    {
                        int before = plain[i] >> shift & 255;
                        if (before > 0) lit++;
                        if ((lines[i] >> shift & 255) != before * share >> 8)
                            throw new Exception("Pixel " + i % 1601 + "," + i / 1601 + " went from " + before + " to " + (lines[i] >> shift & 255) + " in a row that keeps " + share + " of 256");
                    }
                }
                Check(lit > 100000, "Expected a picture full of cups, got " + lit + " lit values");
            }
        }

        static void TestClockText()
        {
            var evening = new DateTime(2026, 12, 22, 18, 5, 59);
            var midnight = new DateTime(2026, 12, 22, 0, 0, 0);
            string[,] want =
            {
                { "en-US", "6:05 PM", "12:00 AM" }, { "en-GB", "18:05", "00:00" }, { "de-DE", "18:05", "00:00" },
                { "en-AU", "6:05 PM", "12:00 AM" }, { "ja-JP", "18:05", "0:00" }, { "ko-KR", "18:05", "00:00" },
                { "ar-SA", "18:05", "00:00" }, { "fi-FI", "18:05", "00:00" }, { "fr-CA", "18:05", "00:00" }
            };
            for (int i = 0; i < want.GetLength(0); i++)
            {
                var culture = new CultureInfo(want[i, 0], false);
                string text = ClockFace.GetText(evening, culture);
                Check(text == want[i, 1], want[i, 0] + " shows " + text + " instead of " + want[i, 1]);
                text = ClockFace.GetText(midnight, culture);
                Check(text == want[i, 2], want[i, 0] + " shows " + text + " at midnight instead of " + want[i, 2]);
            }

            // A pattern of one's own from the Windows settings, with signs the clock doesn't have
            var own = (CultureInfo)new CultureInfo("en-US", false).Clone();
            own.DateTimeFormat.ShortTimePattern = "HH-mm";
            Check(ClockFace.GetText(evening, own) == "18:05", "Unknown signs should give the 24 hour time");
        }

        static void TestClockPicture()
        {
            CultureInfo before = System.Threading.Thread.CurrentThread.CurrentCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("en-GB", false);
            try
            {
                var clock = new ClockFace();
                Picture picture = clock.For(new DateTime(2026, 12, 22, 17, 41, 3), 4);
                Check(clock.For(new DateTime(2026, 12, 22, 17, 41, 58), 4) == picture, "The same minute should keep its picture");
                Check(clock.For(new DateTime(2026, 12, 22, 17, 42, 0), 4) != picture, "The next minute needs a new picture");

                // 17:41 is four digits of 5 dots and a colon of 1, with a gap of 1 between them.
                Check(picture.Width == (4 * 5 + 1 + 4) * 4 && picture.Height == 7 * 4, "Unexpected size " + picture.Width + "x" + picture.Height);
                string[] seven = { "11111", "00001", "00010", "00100", "01000", "01000", "01000" };
                for (int y = 0; y < 7; y++)
                {
                    for (int x = 0; x < 5; x++)
                    {
                        // The second digit starts after 6 dots; the clear border is 1 pixel, and this is a dot's middle.
                        int pixel = picture.Pixels[(1 + y * 4 + 2) * (picture.Width + 2) + 1 + (6 + x) * 4 + 2];
                        Check((pixel != 0) == (seven[y][x] == '1'), "The 7 is wrong at " + x + "," + y);
                    }
                }
                for (int x = 0; x < picture.Width + 2; x++)
                    Check(picture.Pixels[x] == 0 && picture.Pixels[picture.Pixels.Length - 1 - x] == 0, "The border isn't clear");
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = before; }
        }

        static void TestClockDrift()
        {
            foreach (int room in new[] { 112, 1080, 3840 })
            {
                int size = room / 6;
                int margin = room / 30;
                double low = room;
                double high = 0;
                double last = StarfieldRenderer.Drift(0, room, size, margin);
                for (int second = 1; second <= 610; second++)
                {
                    double at = StarfieldRenderer.Drift(second / 610.0, room, size, margin);
                    Check(at - size * 0.5 >= margin - 0.001 && at + size * 0.5 <= room - margin + 0.001, "The clock leaves a screen " + room + " wide");
                    Check(Math.Abs(at - last) < room * 0.006, "The clock races");
                    low = Math.Min(low, at);
                    high = Math.Max(high, at);
                    last = at;
                }
                Check(high - low > room * 0.7, "The clock hardly moves on a screen " + room + " wide");
            }
            Check(StarfieldRenderer.Drift(0.25, 100, 200, 10) == 50, "A clock that's too big for the screen should stay in the middle");
        }

        static void TestCupColors()
        {
            Picture green = Resources.GetCupPicture(0).For(200);
            for (int color = 0; color < CupColors.Count; color++)
            {
                Picture cup = Resources.GetCupPicture(color).For(200);
                Check(cup.Width == green.Width && cup.Height == green.Height, "Color " + color + " has another size");
                double light = 0;
                double greenLight = 0;
                int different = 0;
                for (int i = 0; i < cup.Pixels.Length; i++)
                {
                    int p = cup.Pixels[i];
                    int q = green.Pixels[i];
                    int alpha = p >> 24 & 255;
                    Check(alpha == (q >> 24 & 255), "Color " + color + " changed the cup's shape");
                    Check((p >> 16 & 255) <= alpha && (p >> 8 & 255) <= alpha && (p & 255) <= alpha, "Color " + color + " is brighter than its alpha allows");
                    light += 0.213 * (p >> 16 & 255) + 0.715 * (p >> 8 & 255) + 0.072 * (p & 255);
                    greenLight += 0.213 * (q >> 16 & 255) + 0.715 * (q >> 8 & 255) + 0.072 * (q & 255);
                    if (Difference(p, q) > 12) different++;
                }
                Check(Math.Abs(light / greenLight - 1) < 0.12, "Color " + color + " has " + light / greenLight + " times the green cup's light");
                Check(color == 0 ? different == 0 : different > cup.Pixels.Length / 4, "Color " + color + " differs in " + different + " pixels");
            }
        }

        // All screens are drawn on one thread, so a round of them has to stay far below a frame's 16 ms.
        // A limit in milliseconds would fail on a slow or busy PC. So the round races GDI+ shrinking and
        // turning a single big cup, which is how every cup was drawn at first: they take turns, and only
        // the fastest run of each counts.
        static void TestDrawingSpeed()
        {
            Size[] screens = { new Size(2560, 1440), new Size(1920, 1080), new Size(3840, 2160) };
            var engines = new StarfieldEngine[screens.Length];
            var renderers = new StarfieldRenderer[screens.Length];
            for (int i = 0; i < screens.Length; i++)
            {
                engines[i] = new StarfieldEngine(screens[i].Width, screens[i].Height, new Settings { CupCount = 20 }, new Random(60 + i));
                renderers[i] = new StarfieldRenderer();
            }

            long round = long.MaxValue;
            long oneCup = long.MaxValue;
            using (Bitmap cup = Resources.LoadCupBitmap())
            using (var bmp = new Bitmap(700, 700, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.TranslateTransform(350, 350);
                g.RotateTransform(20);
                for (int n = 0; n < 40; n++)
                {
                    long start = Stopwatch.GetTimestamp();
                    for (int i = 0; i < screens.Length; i++)
                    {
                        engines[i].Step(1.0 / 60.0);
                        renderers[i].Draw(engines[i]);
                    }
                    long between = Stopwatch.GetTimestamp();
                    g.DrawImage(cup, new Rectangle(-230, -230, 460, 460));
                    long end = Stopwatch.GetTimestamp();
                    round = Math.Min(round, between - start);
                    oneCup = Math.Min(oneCup, end - between);
                }
            }
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].Dispose();

            double toMs = 1000.0 / Stopwatch.Frequency;
            Check(round < oneCup, "Three screens took " + (round * toMs).ToString("0.0") + " ms, one cup with GDI+ " +
                (oneCup * toMs).ToString("0.0") + " ms");
        }

        static void TestSettingsFormLayoutAndFooter()
        {
            var initial = new Settings
            {
                CupCount = 9,
                Speed = 125,
                StarDensity = 80,
                CupSize = 110,
                SpinCups = false,
                MultiMonitor = MultiMonitorMode.PrimaryOnly,
                RuckusCameo = true
            };

            using (var form = new SettingsForm(initial))
            {
                form.CreateControl();
                form.PerformLayout();
                string expectedFooter = "b0r3d Flying Cups v" + Program.Version + " \u2014 Build: " + BuildInfo.Commit + " \u00B7 b0r3d.org";
                LinkLabel footer = FindControl<LinkLabel>(form);
                Check(footer != null, "SettingsForm footer LinkLabel not found");
                Check(footer.Text == expectedFooter,
                    "Expected footer '" + expectedFooter + "', got '" + footer.Text + "'");

                Panel preview = FindPreviewPanel(form);
                Check(preview != null, "SettingsForm live preview panel not found");
                Check(preview.Width >= 250 && preview.Height >= 120,
                    "SettingsForm live preview collapsed: " + preview.Width + "x" + preview.Height);

                Settings res = form.ResultSettings;
                Check(res.CupCount == 9 && res.Speed == 125 && res.StarDensity == 80 &&
                      res.CupSize == 110 && !res.SpinCups &&
                      res.MultiMonitor == MultiMonitorMode.PrimaryOnly && res.RuckusCameo,
                    "SettingsForm did not preserve initial settings");
            }
        }

        static void TestSettingsFormNewOptions()
        {
            var initial = new Settings { MixedColors = true, Clock = ClockPlace.AllMonitors, ScanLines = true, BigSky = true };
            using (var form = new SettingsForm(initial))
            {
                form.CreateControl();
                form.PerformLayout();
                Settings result = form.ResultSettings;
                Check(result.MixedColors && result.Clock == ClockPlace.AllMonitors && result.ScanLines && result.BigSky, "The window lost a new option");

                ComboBox monitors = FindControl<ComboBox>(form, c => c.Items.Count == 2);
                ComboBox clock = FindControl<ComboBox>(form, c => c.Items.Count == 3);
                CheckBox bigSky = FindControl<CheckBox>(form, c => c.Text.Contains("big sky"));
                CheckBox lines = FindControl<CheckBox>(form, c => c.Text.StartsWith("Scan lines"));
                CheckBox colors = FindControl<CheckBox>(form, c => c.Text.Contains("mixed colors"));
                Check(bigSky.Text.EndsWith("(beta)"), "The big sky should be marked as a beta");
                Check(bigSky.Checked && lines.Checked && colors.Checked && clock.SelectedIndex == 2, "The controls don't show the settings");

                monitors.SelectedIndex = 1;
                Check(!bigSky.Enabled && form.ResultSettings.BigSky, "With one monitor the big sky should be out of reach, but not forgotten");
                monitors.SelectedIndex = 0;
                Check(bigSky.Enabled, "The big sky should be back with all monitors");
                clock.SelectedIndex = 1;
                lines.Checked = colors.Checked = bigSky.Checked = false;
                result = form.ResultSettings;
                Check(result.Clock == ClockPlace.PrimaryMonitor && !result.ScanLines && !result.MixedColors && !result.BigSky, "A change in the window didn't arrive");

                int tall = form.Height;
                form.ShrinkToFit(tall);
                Check(form.Height == tall, "A window that fits should stay as it is");
                form.ShrinkToFit(tall - 90);
                Check(form.Height <= tall - 90, "The window is still " + form.Height + " high, " + (tall - 90) + " was the room");
                Check(FindPreviewPanel(form).Height > 40, "Nothing is left of the preview");
                Button ok = FindControl<Button>(form, b => b.Text == "OK");
                Check(form.PointToClient(ok.PointToScreen(new Point(0, ok.Height))).Y < form.ClientSize.Height, "The buttons don't fit");
            }
        }

        static Panel FindPreviewPanel(Control root)
        {
            if (root is Panel && !(root is TableLayoutPanel) && root.BackColor == Color.Black)
                return (Panel)root;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Panel found = FindPreviewPanel(root.Controls[i]);
                if (found != null) return found;
            }
            return null;
        }

        static T FindControl<T>(Control root, Predicate<T> wanted = null) where T : Control
        {
            if (root is T && (wanted == null || wanted((T)root))) return (T)root;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                T found = FindControl(root.Controls[i], wanted);
                if (found != null) return found;
            }
            return null;
        }

        static void TestPreviewParentAttach()
        {
            // Mimics Windows Screen Saver Settings (desk.cpl), which hosts a 152x112 child control.
            using (var host = new Form())
            using (var crtBox = new Panel())
            {
                host.FormBorderStyle = FormBorderStyle.None;
                host.ShowInTaskbar = false;
                host.StartPosition = FormStartPosition.Manual;
                host.Bounds = new Rectangle(-20000, -20000, 300, 220);
                host.Opacity = 0.0;

                crtBox.Bounds = new Rectangle(10, 10, 152, 112);
                host.Controls.Add(crtBox);

                host.Show();
                IntPtr parentHandle = crtBox.Handle;
                Check(NativeMethods.IsWindow(parentHandle), "Preview host control handle invalid");

                using (var preview = new ScreensaverForm(parentHandle, new Settings()))
                {
                    preview.Show();
                    Application.DoEvents();

                    int style = NativeMethods.GetWindowLong(preview.Handle, NativeMethods.GWL_STYLE);
                    Check((style & NativeMethods.WS_CHILD) != 0, "Preview form missing WS_CHILD style");
                    Check((style & NativeMethods.WS_POPUP) == 0, "Preview form should not keep WS_POPUP style");
                    Check(preview.ClientSize.Width == 152 && preview.ClientSize.Height == 112,
                        "Expected preview size 152x112, got " + preview.ClientSize.Width + "x" + preview.ClientSize.Height);

                    preview.Close();
                }

                host.Close();
                Check(!NativeMethods.IsWindow(parentHandle), "Closed parent handle should report IsWindow == false");
            }
        }
    }
}
