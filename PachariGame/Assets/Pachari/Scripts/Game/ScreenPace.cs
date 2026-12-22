using System;

namespace Pachari.Game
{
    /// <summary>
    /// Whether vsync keeps to the frame cap. With more than one screen Windows shows a window at another pace than its own screen
    /// says: on a screen with 60 refreshes beside one with 240 the game drew 240 pictures a second instead of 60. So with vsync on
    /// the pictures are counted, and when far too many come the cap alone decides. Waiting for more refreshes instead is no way out:
    /// in full screen the same screen then gave 30.
    /// </summary>
    public sealed class ScreenPace
    {
        private const double CountFor = 2, StillWatching = 1; // seconds

        private int fromFrame;
        private double from, last = double.NegativeInfinity;

        /// <summary>Too many pictures were counted on this screen.</summary>
        public bool TooFast { get; private set; }

        /// <summary>Vsync is left out. Never without a cap: then nothing at all would hold the game back.</summary>
        public bool CapAlone(int cap) => TooFast && cap > 0;

        /// <summary>Another screen, or another kind of window: what was counted says nothing about it.</summary>
        public void Forget()
        {
            TooFast = false;
            CountAnew();
        }

        /// <summary>The drawing changes, so the count starts again.</summary>
        public void CountAnew() => last = double.NegativeInfinity;

        /// <summary>Asked a few times a second while the window is in front. True when it has just turned out to be too fast.</summary>
        public bool Watch(int frame, double now, int waits, int cap, double screenSays)
        {
            if (now - last > StillWatching) (fromFrame, from) = (frame, now);
            last = now;
            if (TooFast || now - from < CountFor) return false;
            TooFast = IsTooFast((frame - fromFrame) / (now - from), waits, cap, screenSays);
            (fromFrame, from) = (frame, now);
            return TooFast;
        }

        /// <summary>A screen with 75 refreshes may show 75 pictures with a cap of 60; more than what it says itself is too much.</summary>
        public static bool IsTooFast(double frames, int waits, int cap, double screenSays) =>
            cap > 0 && waits > 0 && frames > Math.Max(cap, screenSays / waits) * 1.2;
    }
}
