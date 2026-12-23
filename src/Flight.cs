using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace FlyingCups
{
    // A sky and the timer that moves it. The windows that show the sky, or a part of it, draw whenever
    // it has moved.
    sealed class Flight : IDisposable
    {
        // Windows rounds a timer's wait up to its next beat of 15.6 ms: asking for 15 gives 64 frames
        // a second, asking for 16 only 32.
        const int FrameInterval = 15;

        public readonly StarfieldEngine Engine;
        public event Action Moved;

        readonly Timer timer = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        long lastTicks;

        public Flight(StarfieldEngine engine)
        {
            Engine = engine;
            timer.Interval = FrameInterval;
            timer.Tick += OnTick;
        }

        public void Start()
        {
            lastTicks = clock.ElapsedTicks;
            timer.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            long now = clock.ElapsedTicks;
            double dt = (double)(now - lastTicks) / Stopwatch.Frequency;
            lastTicks = now;

            Engine.Step(dt);
            if (Moved != null) Moved();
        }

        public void Dispose()
        {
            timer.Dispose();
        }
    }
}
