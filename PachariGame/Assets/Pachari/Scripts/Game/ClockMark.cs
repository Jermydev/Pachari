using System;

namespace Pachari.Game
{
    /// <summary>
    /// The latest time the game has ever seen on the player's clock, kept in the save. Things that pay once
    /// per day, per week or for time away count only past it, so putting the clock back and forward again
    /// gives nothing twice. It never punishes: while the clock is behind, those things just wait.
    ///
    /// The wait is limited to <see cref="MaxWaitDays"/> days. A clock that was once set years ahead by mistake
    /// (or a trip across the world) holds things back for three days at most, then carries on as normal.
    /// The price of that limit: a clock put forward again and again pays for every jump, and the waiting comes
    /// only once, when it is right again. Nothing in the game can tell that from time that really went by, and it
    /// only touches the player's own profile.
    /// </summary>
    public sealed class ClockMark
    {
        public const int MaxWaitDays = 3;
        internal static readonly long MaxWaitTicks = TimeSpan.FromDays(MaxWaitDays).Ticks;

        private long markTicks;

        /// <summary>For the save: 0 when no time has been seen yet.</summary>
        public long Ticks => markTicks;

        public void Restore(long ticks) => markTicks = Math.Max(0, ticks);

        /// <summary>
        /// The time to go by for now: the clock's time, or the highest time seen before if the clock is
        /// behind it (but never more than the wait limit ahead of the clock). Remembers the result.
        /// </summary>
        public DateTime Observe(DateTime nowUtc)
        {
            long now = nowUtc.ToUniversalTime().Ticks;
            long limit = now > long.MaxValue - MaxWaitTicks ? long.MaxValue : now + MaxWaitTicks;
            long seen = Math.Min(markTicks, limit);
            markTicks = Math.Max(now, seen);
            return new DateTime(markTicks, DateTimeKind.Utc);
        }

        /// <summary>The same for a time on the player's own clock face (bounties and weeks go by it).</summary>
        public DateTime ObserveLocal(DateTime local) => Observe(local.ToUniversalTime()).ToLocalTime();
    }
}
