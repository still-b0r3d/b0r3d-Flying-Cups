using System;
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
        readonly Flight flight;
        readonly bool sharedSky;
        readonly bool showClock;
        readonly StarfieldRenderer renderer = new StarfieldRenderer();

        // The part of the sky this window shows
        Rectangle view;

        // Fullscreen constructor, for one monitor. The view is the part of the flight's sky it shows, and
        // sharedSky says that other monitors show the rest of it.
        public ScreensaverForm(Rectangle bounds, Flight flight, Rectangle view, bool sharedSky, bool showClock, Action requestExit, Point initialMousePos)
        {
            this.previewMode = false;
            this.previewParentHandle = IntPtr.Zero;
            this.targetBounds = bounds;
            this.requestExit = requestExit;
            this.initialMousePos = initialMousePos;
            this.flight = flight;
            this.view = view;
            this.sharedSky = sharedSky;
            this.showClock = showClock;

            ConfigureCommonStyles();
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
        }

        // Embedded Windows Screen Saver Settings preview (/p <HWND>) constructor
        public ScreensaverForm(IntPtr previewParentHandle, Settings settings)
        {
            this.previewMode = true;
            this.previewParentHandle = previewParentHandle;
            this.targetBounds = new Rectangle(0, 0, 152, 112);
            this.requestExit = null;
            this.initialMousePos = Point.Empty;
            this.flight = new Flight(new StarfieldEngine(targetBounds.Width, targetBounds.Height, settings));
            this.view = flight.Engine.GetScreen(0);
            this.sharedSky = false;
            this.showClock = settings.Clock != ClockPlace.Off;

            ConfigureCommonStyles();
            StartPosition = FormStartPosition.Manual;
            TopMost = false;
            Bounds = targetBounds;
        }

        internal Flight Flight { get { return flight; } }
        internal Rectangle View { get { return view; } }
        internal bool ShowsClock { get { return showClock; } }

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
                FitView();
            }

            ShowNextFrame();
            flight.Moved += OnSkyMoved;
            flight.Start();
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
                FitView();
            }
        }

        // The view is as big as the window. A sky that only this window shows is, too.
        void FitView()
        {
            if (flight == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            view.Size = ClientSize;
            if (!sharedSky) flight.Engine.Resize(view.Width, view.Height);
        }

        void OnSkyMoved()
        {
            if (previewMode)
            {
                if (!NativeMethods.IsWindow(previewParentHandle))
                {
                    Close();
                    return;
                }
                SyncPreviewBounds();
            }
            ShowNextFrame();
        }

        // Draws the frame in memory and asks Windows to paint the parts of the window it changed.
        void ShowNextFrame()
        {
            renderer.Draw(flight.Engine, view, showClock);
            IntPtr changed = renderer.CreateChangedRegion();
            NativeMethods.InvalidateRgn(Handle, changed, false);
            NativeMethods.DeleteObject(changed);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            FitView();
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
                flight.Moved -= OnSkyMoved;
                flight.Dispose();
                renderer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
