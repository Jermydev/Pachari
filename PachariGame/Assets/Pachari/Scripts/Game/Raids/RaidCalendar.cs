using System;

namespace Pachari.Game
{
    /// <summary>The time of day the raids go by. Tests put their own in.</summary>
    public interface IRaidClock
    {
        /// <summary>The player's own local time. Guests follow the host's, which comes with the host's messages.</summary>
        DateTime LocalNow { get; }
    }

    public sealed class SystemRaidClock : IRaidClock
    {
        public DateTime LocalNow => DateTime.Now;
    }

    /// <summary>Raids are open from Saturday 00:00 until the end of Sunday.</summary>
    public static class RaidCalendar
    {
        public static bool IsOpen(DateTime local) => local.DayOfWeek == DayOfWeek.Saturday || local.DayOfWeek == DayOfWeek.Sunday;

        /// <summary>Until the raids close (while open) or open (while closed).</summary>
        public static TimeSpan UntilChange(DateTime local)
        {
            int days = IsOpen(local) ? (local.DayOfWeek == DayOfWeek.Saturday ? 2 : 1) : DayOfWeek.Saturday - local.DayOfWeek;
            return local.Date.AddDays(days) - local;
        }

        /// <summary>The weekend this day belongs to: the day number of its Saturday. Monday to Friday count with the one to come.</summary>
        public static int WeekendOf(DateTime local)
        {
            int toSaturday = local.DayOfWeek == DayOfWeek.Sunday ? -1 : DayOfWeek.Saturday - local.DayOfWeek;
            return (int)(local.Date.AddDays(toSaturday).Ticks / TimeSpan.TicksPerDay);
        }
    }
}
