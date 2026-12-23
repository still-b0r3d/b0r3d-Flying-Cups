using System;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;

namespace FlyingCups
{
    public enum MultiMonitorMode
    {
        All,
        PrimaryOnly
    }

    public enum ClockPlace
    {
        Off,
        PrimaryMonitor,
        AllMonitors
    }

    // Portable-first plain-text INI settings.
    // Prefers b0r3dFlyingCups.ini beside the .scr when writable, and automatically
    // falls back to %LOCALAPPDATA%\b0r3d\FlyingCups\settings.ini in read-only locations.
    public sealed class Settings
    {
        public const string PortableFileName = "b0r3dFlyingCups.ini";
        public const string FallbackFileName = "settings.ini";

        public const int MinCupCount = 1;
        public const int MaxCupCount = 20;
        public const int DefaultCupCount = 7;

        public const int MinSpeed = 25;
        public const int MaxSpeed = 250;
        public const int DefaultSpeed = 100;

        public const int MinStarDensity = 0;
        public const int MaxStarDensity = 200;
        public const int DefaultStarDensity = 100;

        public const int MinCupSize = 50;
        public const int MaxCupSize = 180;
        public const int DefaultCupSize = 100;

        public const bool DefaultSpinCups = true;
        public const MultiMonitorMode DefaultMultiMonitor = MultiMonitorMode.All;
        public const bool DefaultRuckusCameo = false;
        public const bool DefaultMixedColors = false;
        public const ClockPlace DefaultClock = ClockPlace.Off;
        public const bool DefaultScanLines = false;
        public const bool DefaultBigSky = false;

        // Optional overrides for unit tests so tests never touch user AppData.
        public static string PortableDirOverride;
        public static string FallbackDirOverride;
        public static Func<string, bool> WritabilityChecker;

        public int CupCount = DefaultCupCount;
        public int Speed = DefaultSpeed;
        public int StarDensity = DefaultStarDensity;
        public int CupSize = DefaultCupSize;
        public bool SpinCups = DefaultSpinCups;
        public MultiMonitorMode MultiMonitor = DefaultMultiMonitor;
        public bool RuckusCameo = DefaultRuckusCameo;
        public bool MixedColors = DefaultMixedColors;
        public ClockPlace Clock = DefaultClock;
        public bool ScanLines = DefaultScanLines;
        public bool BigSky = DefaultBigSky;

        public void ResetDefaults()
        {
            CupCount = DefaultCupCount;
            Speed = DefaultSpeed;
            StarDensity = DefaultStarDensity;
            CupSize = DefaultCupSize;
            SpinCups = DefaultSpinCups;
            MultiMonitor = DefaultMultiMonitor;
            RuckusCameo = DefaultRuckusCameo;
            MixedColors = DefaultMixedColors;
            Clock = DefaultClock;
            ScanLines = DefaultScanLines;
            BigSky = DefaultBigSky;
        }

        public Settings Clone()
        {
            var copy = new Settings();
            copy.CupCount = CupCount;
            copy.Speed = Speed;
            copy.StarDensity = StarDensity;
            copy.CupSize = CupSize;
            copy.SpinCups = SpinCups;
            copy.MultiMonitor = MultiMonitor;
            copy.RuckusCameo = RuckusCameo;
            copy.MixedColors = MixedColors;
            copy.Clock = Clock;
            copy.ScanLines = ScanLines;
            copy.BigSky = BigSky;
            copy.Clamp();
            return copy;
        }

        public void Clamp()
        {
            CupCount = ClampInt(CupCount, MinCupCount, MaxCupCount);
            Speed = ClampInt(Speed, MinSpeed, MaxSpeed);
            StarDensity = ClampInt(StarDensity, MinStarDensity, MaxStarDensity);
            CupSize = ClampInt(CupSize, MinCupSize, MaxCupSize);
            if (MultiMonitor != MultiMonitorMode.All && MultiMonitor != MultiMonitorMode.PrimaryOnly)
                MultiMonitor = DefaultMultiMonitor;
            if (Clock != ClockPlace.PrimaryMonitor && Clock != ClockPlace.AllMonitors)
                Clock = ClockPlace.Off;
        }

        public static string GetPortableDirectory()
        {
            if (!string.IsNullOrEmpty(PortableDirOverride))
                return PortableDirOverride;
            try
            {
                string dir = Path.GetDirectoryName(typeof(Program).Assembly.Location);
                if (!string.IsNullOrEmpty(dir)) return dir;
            }
            catch { }
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        public static string GetFallbackDirectory()
        {
            if (!string.IsNullOrEmpty(FallbackDirOverride))
                return FallbackDirOverride;
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(localAppData, "b0r3d"), "FlyingCups");
        }

        public static bool IsDirectoryWritable(string dir)
        {
            if (WritabilityChecker != null)
                return WritabilityChecker(dir);
            return ProbeDirectoryWritable(dir);
        }

        public static bool ProbeDirectoryWritable(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return false;

            string probePath = Path.Combine(dir, ".b0r3d_fc_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var fs = new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16, FileOptions.DeleteOnClose))
                {
                    fs.WriteByte(0x20);
                }
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (SecurityException) { return false; }
            catch (IOException) { return false; }
            catch (ArgumentException) { return false; }
            finally
            {
                try { if (File.Exists(probePath)) File.Delete(probePath); } catch { }
            }
        }

        public static string ResolveLoadPath(string portableDir, string fallbackDir)
        {
            string portablePath = string.IsNullOrEmpty(portableDir) ? null : Path.Combine(portableDir, PortableFileName);
            string fallbackPath = string.IsNullOrEmpty(fallbackDir) ? null : Path.Combine(fallbackDir, FallbackFileName);

            bool hasPortable = !string.IsNullOrEmpty(portablePath) && File.Exists(portablePath);
            bool hasFallback = !string.IsNullOrEmpty(fallbackPath) && File.Exists(fallbackPath);

            if (hasPortable && (IsDirectoryWritable(portableDir) || !hasFallback))
                return portablePath;
            if (hasFallback)
                return fallbackPath;
            return null;
        }

        public static Settings Load()
        {
            return LoadFrom(GetPortableDirectory(), GetFallbackDirectory());
        }

        public static Settings LoadFrom(string portableDir, string fallbackDir)
        {
            string path = ResolveLoadPath(portableDir, fallbackDir);
            if (string.IsNullOrEmpty(path))
                return new Settings();

            try
            {
                string content = File.ReadAllText(path, Encoding.UTF8);
                return Parse(content);
            }
            catch
            {
                return new Settings();
            }
        }

        public string Save()
        {
            return SaveTo(GetPortableDirectory(), GetFallbackDirectory());
        }

        public string SaveTo(string portableDir, string fallbackDir)
        {
            Clamp();
            string content = Serialize();

            if (!string.IsNullOrEmpty(portableDir) && IsDirectoryWritable(portableDir))
            {
                string portablePath = Path.Combine(portableDir, PortableFileName);
                try
                {
                    WriteFileAtomic(portablePath, content);
                    return portablePath;
                }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
                catch (IOException) { }
            }

            if (string.IsNullOrEmpty(fallbackDir))
                throw new InvalidOperationException("No writable directory available for settings.");

            Directory.CreateDirectory(fallbackDir);
            string fallbackPath = Path.Combine(fallbackDir, FallbackFileName);
            WriteFileAtomic(fallbackPath, content);
            return fallbackPath;
        }

        public string Serialize()
        {
            Clamp();
            var sb = new StringBuilder();
            sb.Append("# b0r3d Flying Cups settings\r\n");
            sb.Append("cup_count=").Append(CupCount.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("speed=").Append(Speed.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("star_density=").Append(StarDensity.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("cup_size=").Append(CupSize.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("spin_cups=").Append(SpinCups ? "true" : "false").Append("\r\n");
            sb.Append("multi_monitor=").Append(MultiMonitor == MultiMonitorMode.PrimaryOnly ? "PrimaryOnly" : "All").Append("\r\n");
            sb.Append("ruckus_cameo=").Append(RuckusCameo ? "true" : "false").Append("\r\n");
            sb.Append("mixed_colors=").Append(MixedColors ? "true" : "false").Append("\r\n");
            sb.Append("clock=").Append(Clock.ToString()).Append("\r\n");
            sb.Append("scan_lines=").Append(ScanLines ? "true" : "false").Append("\r\n");
            sb.Append("big_sky=").Append(BigSky ? "true" : "false").Append("\r\n");
            return sb.ToString();
        }

        public static Settings Parse(string text)
        {
            var s = new Settings();
            if (string.IsNullOrEmpty(text))
                return s;

            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[')
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string value = line.Substring(eq + 1).Trim();
                int number;
                bool flag;

                switch (key)
                {
                    case "cup_count":
                    case "cupcount":
                        if (TryParseInt(value, out number)) s.CupCount = number;
                        break;
                    case "speed":
                        if (TryParseInt(value, out number)) s.Speed = number;
                        break;
                    case "star_density":
                    case "stardensity":
                        if (TryParseInt(value, out number)) s.StarDensity = number;
                        break;
                    case "cup_size":
                    case "cupsize":
                        if (TryParseInt(value, out number)) s.CupSize = number;
                        break;
                    case "spin_cups":
                    case "spincups":
                        if (TryParseBool(value, out flag)) s.SpinCups = flag;
                        break;
                    case "multi_monitor":
                    case "multimonitor":
                        s.MultiMonitor = ParseMultiMonitor(value, s.MultiMonitor);
                        break;
                    case "ruckus_cameo":
                    case "ruckuscameo":
                        if (TryParseBool(value, out flag)) s.RuckusCameo = flag;
                        break;
                    case "mixed_colors":
                    case "mixedcolors":
                        if (TryParseBool(value, out flag)) s.MixedColors = flag;
                        break;
                    case "clock":
                        s.Clock = ParseClock(value, s.Clock);
                        break;
                    case "scan_lines":
                    case "scanlines":
                        if (TryParseBool(value, out flag)) s.ScanLines = flag;
                        break;
                    case "big_sky":
                    case "bigsky":
                        if (TryParseBool(value, out flag)) s.BigSky = flag;
                        break;
                }
            }

            s.Clamp();
            return s;
        }

        static void WriteFileAtomic(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            var utf8NoBom = new UTF8Encoding(false);
            try
            {
                File.WriteAllText(tempPath, content, utf8NoBom);
                if (File.Exists(targetPath))
                    File.Replace(tempPath, targetPath, null);
                else
                    File.Move(tempPath, targetPath);
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                throw;
            }
        }

        static bool TryParseInt(string value, out int result)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }

        static bool TryParseBool(string value, out bool result)
        {
            string lower = (value ?? "").Trim().ToLowerInvariant();
            if (lower == "true" || lower == "yes" || lower == "1" || lower == "on")
            {
                result = true;
                return true;
            }
            if (lower == "false" || lower == "no" || lower == "0" || lower == "off")
            {
                result = false;
                return true;
            }
            result = false;
            return false;
        }

        static MultiMonitorMode ParseMultiMonitor(string value, MultiMonitorMode fallback)
        {
            string lower = (value ?? "").Trim().ToLowerInvariant();
            if (lower == "all" || lower == "allmonitors" || lower == "all_monitors")
                return MultiMonitorMode.All;
            if (lower == "primaryonly" || lower == "primary_only" || lower == "primary")
                return MultiMonitorMode.PrimaryOnly;
            return fallback;
        }

        static ClockPlace ParseClock(string value, ClockPlace fallback)
        {
            string lower = (value ?? "").Trim().ToLowerInvariant();
            if (lower == "allmonitors" || lower == "all_monitors" || lower == "all")
                return ClockPlace.AllMonitors;
            if (lower == "primarymonitor" || lower == "primary_monitor" || lower == "primary")
                return ClockPlace.PrimaryMonitor;
            bool flag;
            if (TryParseBool(value, out flag))
                return flag ? ClockPlace.PrimaryMonitor : ClockPlace.Off;
            return fallback;
        }

        static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
