using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace FlyingCups
{
    sealed class ScreensaverForm : Form
    {
        const int MouseDeadzonePixels = 10;
        const int MouseDeadzoneSq = MouseDeadzonePixels * MouseDeadzonePixels;

        readonly bool previewMode;
        readonly IntPtr previewParentHandle;
        readonly Rectangle targetBounds;
        readonly Action requestExit;
        readonly Point initialMousePos;
        readonly StarfieldEngine engine;
        readonly StarfieldRenderer renderer;
        readonly Timer frameTimer;
        readonly Stopwatch frameClock;
        long lastTicks;

        // Fullscreen monitor constructor
        public ScreensaverForm(Rectangle bounds, Settings settings, Action requestExit, Point initialMousePos)
        {
            this.previewMode = false;
            this.previewParentHandle = IntPtr.Zero;
            this.targetBounds = bounds;
            this.requestExit = requestExit;
            this.initialMousePos = initialMousePos;

            ConfigureCommonStyles();
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;

            this.engine = new StarfieldEngine(Math.Max(1, bounds.Width), Math.Max(1, bounds.Height), settings);
            this.renderer = new StarfieldRenderer();
            this.frameClock = Stopwatch.StartNew();
            this.lastTicks = frameClock.ElapsedTicks;

            this.frameTimer = new Timer();
            this.frameTimer.Interval = StarfieldRenderer.FrameInterval;
            this.frameTimer.Tick += OnFrameTick;
        }

        // Embedded Windows Screen Saver Settings preview (/p <HWND>) constructor
        public ScreensaverForm(IntPtr previewParentHandle, Settings settings)
        {
            this.previewMode = true;
            this.previewParentHandle = previewParentHandle;
            this.targetBounds = new Rectangle(0, 0, 152, 112);
            this.requestExit = null;
            this.initialMousePos = Point.Empty;

            ConfigureCommonStyles();
            StartPosition = FormStartPosition.Manual;
            TopMost = false;
            Bounds = targetBounds;

            this.engine = new StarfieldEngine(targetBounds.Width, targetBounds.Height, settings);
            this.renderer = new StarfieldRenderer();
            this.frameClock = Stopwatch.StartNew();
            this.lastTicks = frameClock.ElapsedTicks;

            this.frameTimer = new Timer();
            this.frameTimer.Interval = StarfieldRenderer.FrameInterval;
            this.frameTimer.Tick += OnFrameTick;
        }

        void ConfigureCommonStyles()
        {
            Text = "b0r3d Flying Cups";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = Color.Black;

            // No double buffering by Windows Forms: the renderer keeps the finished picture itself, and
            // Windows Forms would make a new buffer as big as the screen for every paint, which takes
            // longer than all the drawing.
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.Opaque,
                true);
            UpdateStyles();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            if (previewMode)
            {
                if (!AttachToPreviewParent())
                {
                    Close();
                    return;
                }
            }
            else
            {
                Bounds = targetBounds;
                engine.Resize(ClientSize.Width, ClientSize.Height);
            }

            ShowNextFrame();
            lastTicks = frameClock.ElapsedTicks;
            frameTimer.Start();
        }

        bool AttachToPreviewParent()
        {
            if (previewParentHandle == IntPtr.Zero || !NativeMethods.IsWindow(previewParentHandle))
                return false;

            NativeMethods.SetParent(Handle, previewParentHandle);
            int style = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_STYLE);
            style = (style & ~NativeMethods.WS_POPUP) | NativeMethods.WS_CHILD;
            NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_STYLE, style);

            SyncPreviewBounds();
            return true;
        }

        void SyncPreviewBounds()
        {
            NativeMethods.RECT rect;
            if (!NativeMethods.GetClientRect(previewParentHandle, out rect))
                return;

            int w = Math.Max(1, rect.Width);
            int h = Math.Max(1, rect.Height);
            if (Location.X != 0 || Location.Y != 0 || ClientSize.Width != w || ClientSize.Height != h)
            {
                NativeMethods.MoveWindow(Handle, 0, 0, w, h, true);
                engine.Resize(w, h);
            }
        }

        void OnFrameTick(object sender, EventArgs e)
        {
            if (previewMode)
            {
                if (!NativeMethods.IsWindow(previewParentHandle))
                {
                    frameTimer.Stop();
                    Close();
                    return;
                }
                SyncPreviewBounds();
            }

            long now = frameClock.ElapsedTicks;
            double dt = (double)(now - lastTicks) / Stopwatch.Frequency;
            lastTicks = now;

            engine.Step(dt);
            ShowNextFrame();
        }

        // Draws the frame in memory and asks Windows to paint the parts of the window it changed.
        void ShowNextFrame()
        {
            renderer.Draw(engine);
            IntPtr changed = renderer.CreateChangedRegion();
            NativeMethods.InvalidateRgn(Handle, changed, false);
            NativeMethods.DeleteObject(changed);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (engine != null && ClientSize.Width > 0 && ClientSize.Height > 0)
            {
                engine.Resize(ClientSize.Width, ClientSize.Height);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Painted completely in OnPaint to avoid redundant clears or flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            renderer.CopyTo(e.Graphics);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            TriggerFullscreenExit();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!previewMode)
            {
                TriggerFullscreenExit();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            TriggerFullscreenExit();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            TriggerFullscreenExit();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (previewMode) return;

            Point current = Cursor.Position;
            int dx = current.X - initialMousePos.X;
            int dy = current.Y - initialMousePos.Y;
            if (dx * dx + dy * dy > MouseDeadzoneSq)
            {
                TriggerFullscreenExit();
            }
        }

        void TriggerFullscreenExit()
        {
            if (previewMode) return;
            if (requestExit != null)
                requestExit();
            else
                Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (frameTimer != null)
                {
                    frameTimer.Stop();
                    frameTimer.Dispose();
                }
                if (renderer != null)
                {
                    renderer.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
