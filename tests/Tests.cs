using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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

            Run("version: assembly carries version 1.0 and build stamp", TestVersionAndBuildInfo);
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

            Run("settings: defaults match specification", TestSettingsDefaults);
            Run("settings: INI serialize and parse round-trip preserves every field", TestSettingsRoundTrip);
            Run("settings: INI parser clamps out-of-range values and tolerates comments/casing/garbage", TestSettingsClampAndTolerantParse);
            Run("settings: portable-first saves b0r3dFlyingCups.ini when exe folder is writable", TestSettingsPortableFirst);
            Run("settings: falls back to LocalAppData settings.ini when exe folder is read-only", TestSettingsReadOnlyFallback);

            Run("renderer: offscreen render draws stars, cups, and Ruckus cameo cleanly", TestRendererSmoke);
            Run("renderer: a window that only gets the changed parts shows the whole picture", TestRendererChangedParts);
            Run("speed: three big screens with 20 cups are drawn faster than GDI+ draws one big cup", TestDrawingSpeed);
            Run("ui: SettingsForm initializes controls, footer version/build stamp, and disposes cleanly", TestSettingsFormLayoutAndFooter);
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

        static void TestSettingsDefaults()
        {
            var s = new Settings();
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

            string ini = orig.Serialize();
            Settings loaded = Settings.Parse(ini);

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
                "GarbageLineWithoutEquals\r\n";

            Settings high = Settings.Parse(rawHigh);
            Check(high.CupCount == Settings.MaxCupCount, "CupCount high clamp failed");
            Check(high.Speed == Settings.MaxSpeed, "Speed high clamp failed");
            Check(high.StarDensity == Settings.MaxStarDensity, "StarDensity high clamp failed");
            Check(high.CupSize == Settings.MaxCupSize, "CupSize high clamp failed");
            Check(high.SpinCups, "SpinCups=yes failed");
            Check(high.MultiMonitor == MultiMonitorMode.PrimaryOnly, "MultiMonitor=primary_only failed");
            Check(high.RuckusCameo, "RuckusCameo=1 failed");

            string rawLow =
                "cup_count=-10\n" +
                "speed=1\n" +
                "star_density=-50\n" +
                "cup_size=5\n" +
                "spin_cups=off\n" +
                "multi_monitor=invalid_value\n" +
                "ruckus_cameo=not_a_bool\n";

            Settings low = Settings.Parse(rawLow);
            Check(low.CupCount == Settings.MinCupCount, "CupCount low clamp failed");
            Check(low.Speed == Settings.MinSpeed, "Speed low clamp failed");
            Check(low.StarDensity == Settings.MinStarDensity, "StarDensity low clamp failed");
            Check(low.CupSize == Settings.MinCupSize, "CupSize low clamp failed");
            Check(!low.SpinCups, "SpinCups=off failed");
            Check(low.MultiMonitor == Settings.DefaultMultiMonitor, "Invalid MultiMonitor should keep default");
            Check(low.RuckusCameo == Settings.DefaultRuckusCameo, "Invalid RuckusCameo should keep default");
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
            const int Width = 900;
            const int Height = 500;
            var engine = new StarfieldEngine(Width, Height, new Settings { CupCount = 12, RuckusCameo = true }, new Random(31));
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

        static T FindControl<T>(Control root) where T : Control
        {
            if (root is T) return (T)root;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                T found = FindControl<T>(root.Controls[i]);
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
