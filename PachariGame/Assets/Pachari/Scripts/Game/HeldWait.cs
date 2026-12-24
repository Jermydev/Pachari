using System;

namespace Pachari.Game
{
    /// <summary>
    /// How long goods stay held while the player who knows what became of them does not turn up. Counted in days the game
    /// was really played, not by the computer's clock: a new day counts once the game has been open for an hour since
    /// the last one. Setting the clock ahead does not shorten it.
    /// Saved with whatever is held; plain fields, so JsonUtility can write and read it.
    /// </summary>
    [Serializable]
    public sealed class HeldWait
    {
        public const int Days = 7;
        private const double OpenSecondsPerDay = 3600;

        public int days;
        /// <summary>The date (as a day number) counted last; 0 before the first tick.</summary>
        public long day;
        public double open;

        public int DaysLeft => Math.Max(0, Days - days);
        public bool IsOver => days >= Days;

        /// <summary>The same wait in an object of its own, for the save: what happens to one does not change the other.</summary>
        public HeldWait Copy() => (HeldWait)MemberwiseClone();

        /// <summary>Time passes with the game open. True when another day was counted.</summary>
        public bool Tick(double seconds, DateTime localNow)
        {
            long today = localNow.Date.Ticks / TimeSpan.TicksPerDay;
            if (day == 0) day = today;
            open = Math.Min(OpenSecondsPerDay, open + Math.Clamp(seconds, 0, 60)); // a frame after the computer slept is not time played
            if (open < OpenSecondsPerDay || today == day) return false;
            days++;
            day = today;
            open = 0;
            return true;
        }
    }
}
