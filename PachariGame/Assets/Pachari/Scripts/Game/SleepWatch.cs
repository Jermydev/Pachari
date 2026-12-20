using System;

namespace Pachari.Game
{
    /// <summary>
    /// Notices that the computer slept while the game was open: far more time went by between two frames than any frame takes.
    /// It goes by how long the computer has been on, which also counts sleep, so changing the clock does nothing here.
    /// </summary>
    public sealed class SleepWatch
    {
        /// <summary>Shorter gaps are a slow frame or a window being dragged.</summary>
        public const int ShortestSeconds = 60;

        private int last;
        private bool started;

        /// <param name="milliseconds">How long the computer has been on (Environment.TickCount, which starts over after 49 days).</param>
        /// <returns>How long it slept since the last frame; zero when it did not.</returns>
        public TimeSpan Look(int milliseconds)
        {
            long gap = started ? unchecked((uint)(milliseconds - last)) : 0;
            (last, started) = (milliseconds, true);
            return gap >= ShortestSeconds * 1000L ? TimeSpan.FromMilliseconds(gap) : TimeSpan.Zero;
        }
    }
}
