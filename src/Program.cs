using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FlyingCups
{
    public enum ScreenSaverMode
    {
        Fullscreen,
        Preview,
        Configure
    }

    public struct LaunchOptions
    {
        public ScreenSaverMode Mode;
        public IntPtr ParentHandle;
    }

    public static class Program
    {
        public const string Version = "1.1";

        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            LaunchOptions options = ParseArgs(args);
            Settings settings = Settings.Load();

            switch (options.Mode)
            {
                case ScreenSaverMode.Configure:
                    RunConfigure(options.ParentHandle, settings);
                    return 0;

                case ScreenSaverMode.Preview:
                    RunPreview(options.ParentHandle, settings);
                    return 0;

                case ScreenSaverMode.Fullscreen:
                default:
                    RunFullscreen(settings);
                    return 0;
            }
        }

        // Parses the standard Windows .scr command-line contract (case-insensitive):
        //   (none) or /s          -> Fullscreen
        //   /p <HWND> or /p:<HWND> -> Preview inside parent window
        //   /c or /c:<HWND>        -> Settings dialog (optionally parented to HWND)
        public static LaunchOptions ParseArgs(string[] args)
        {
            var result = new LaunchOptions();
            result.Mode = ScreenSaverMode.Fullscreen;
            result.ParentHandle = IntPtr.Zero;

            if (args == null || args.Length == 0)
                return result;

            string rawFirst = (args[0] ?? "").Trim();
            if (rawFirst.Length == 0)
                return result;

            string flag = rawFirst;
            string inlineValue = null;

            int colon = rawFirst.IndexOf(':');
            if (colon >= 0)
            {
                flag = rawFirst.Substring(0, colon).Trim();
                inlineValue = rawFirst.Substring(colon + 1).Trim();
            }

            if (flag.Length >= 2 && (flag[0] == '/' || flag[0] == '-'))
            {
                char cmd = char.ToLowerInvariant(flag[1]);
                if (cmd == 's')
                {
                    result.Mode = ScreenSaverMode.Fullscreen;
                    return result;
                }
                if (cmd == 'p')
                {
                    result.Mode = ScreenSaverMode.Preview;
                    result.ParentHandle = ParseHandle(inlineValue, args.Length > 1 ? args[1] : null);
                    return result;
                }
                if (cmd == 'c')
                {
                    result.Mode = ScreenSaverMode.Configure;
                    result.ParentHandle = ParseHandle(inlineValue, args.Length > 1 ? args[1] : null);
                    return result;
                }
            }

            return result;
        }

        static IntPtr ParseHandle(string inlineValue, string nextArg)
        {
            string candidate = !string.IsNullOrEmpty(inlineValue) ? inlineValue : (nextArg ?? "").Trim();
            if (string.IsNullOrEmpty(candidate))
                return IntPtr.Zero;

            long parsed;
            if (!long.TryParse(candidate, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) || parsed <= 0)
                return IntPtr.Zero;

            if (IntPtr.Size == 4 && parsed > int.MaxValue)
                return IntPtr.Zero;

            return new IntPtr(parsed);
        }

        static void RunConfigure(IntPtr parentHandle, Settings settings)
        {
            using (var form = new SettingsForm(settings))
            {
                if (parentHandle != IntPtr.Zero && NativeMethods.IsWindow(parentHandle))
                {
                    form.StartPosition = FormStartPosition.CenterParent;
                    form.ShowDialog(new WindowWrapper(parentHandle));
                }
                else
                {
                    form.StartPosition = FormStartPosition.CenterScreen;
                    form.ShowDialog();
                }
            }
        }

        static void RunPreview(IntPtr parentHandle, Settings settings)
        {
            if (parentHandle == IntPtr.Zero || !NativeMethods.IsWindow(parentHandle))
                return;

            using (var form = new ScreensaverForm(parentHandle, settings))
            {
                Application.Run(form);
            }
        }

        static void RunFullscreen(Settings settings)
        {
            Screen[] screens = settings.MultiMonitor == MultiMonitorMode.PrimaryOnly
                ? new[] { Screen.PrimaryScreen }
                : Screen.AllScreens;

            if (screens == null || screens.Length == 0)
                screens = new[] { Screen.PrimaryScreen };

            var monitors = new Rectangle[screens.Length];
            int primary = 0;
            for (int i = 0; i < screens.Length; i++)
            {
                monitors[i] = screens[i].Bounds;
                if (screens[i].Primary) primary = i;
            }

            using (var context = new FullscreenSessionContext(monitors, primary, settings))
            {
                Application.Run(context);
            }
        }

        // One window for each monitor. Each has a sky of its own, or they all look into the same one.
        internal static ScreensaverForm[] CreateForms(Rectangle[] monitors, int primary, Settings settings, Action requestExit, Point initialMouse)
        {
            bool sharedSky = settings.BigSky && monitors.Length > 1;
            Flight flight = sharedSky ? new Flight(new StarfieldEngine(monitors, primary, settings, null)) : null;
            var forms = new ScreensaverForm[monitors.Length];
            for (int i = 0; i < monitors.Length; i++)
            {
                if (!sharedSky)
                    flight = new Flight(new StarfieldEngine(monitors[i].Width, monitors[i].Height, settings));
                Rectangle view = flight.Engine.GetScreen(sharedSky ? i : 0);
                bool showClock = settings.Clock == ClockPlace.AllMonitors ||
                    settings.Clock == ClockPlace.PrimaryMonitor && i == primary;
                forms[i] = new ScreensaverForm(monitors[i], flight, view, sharedSky, showClock, requestExit, initialMouse);
            }
            return forms;
        }

        // Coordinates fullscreen forms across all connected monitors so any input on any
        // monitor cleanly closes every window and always restores the mouse cursor.
        sealed class FullscreenSessionContext : ApplicationContext
        {
            readonly List<ScreensaverForm> forms = new List<ScreensaverForm>();
            bool cursorHidden;
            bool exiting;

            public FullscreenSessionContext(Rectangle[] monitors, int primary, Settings settings)
            {
                Point initialMouse = Cursor.Position;

                Cursor.Hide();
                cursorHidden = true;

                try
                {
                    forms.AddRange(CreateForms(monitors, primary, settings, RequestExit, initialMouse));
                    for (int i = 0; i < forms.Count; i++)
                    {
                        forms[i].FormClosed += OnAnyFormClosed;
                        forms[i].Show();
                    }
                    forms[primary].Activate();
                }
                catch
                {
                    RestoreCursor();
                    throw;
                }
            }

            void OnAnyFormClosed(object sender, FormClosedEventArgs e)
            {
                RequestExit();
            }

            public void RequestExit()
            {
                if (exiting) return;
                exiting = true;

                for (int i = 0; i < forms.Count; i++)
                {
                    ScreensaverForm form = forms[i];
                    form.FormClosed -= OnAnyFormClosed;
                    if (!form.IsDisposed)
                    {
                        try { form.Close(); } catch { }
                    }
                }

                RestoreCursor();
                ExitThread();
            }

            void RestoreCursor()
            {
                if (cursorHidden)
                {
                    Cursor.Show();
                    cursorHidden = false;
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    RestoreCursor();
                    for (int i = 0; i < forms.Count; i++)
                    {
                        if (!forms[i].IsDisposed)
                            forms[i].Dispose();
                    }
                    forms.Clear();
                }
                base.Dispose(disposing);
            }
        }
    }
}
