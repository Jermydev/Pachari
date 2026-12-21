using System;
using Pachari.Skills;

namespace Pachari.UI
{
    /// <summary>
    /// The level goal in a skill's bottom bar. A goal that has been passed moves on to the next ten
    /// levels, and at the top level the bar says the skill is mastered instead of "Level 11 reached".
    /// </summary>
    public static class ForecastGoal
    {
        /// <summary>
        /// The goal to show. A goal still ahead stays. One that was passed (the level is above it) moves on to the
        /// next ten levels. Sitting exactly on the goal is kept, so "Level 20 reached" shows for the moment it is met.
        /// At the top level the goal is the top level.
        /// </summary>
        public static int Next(int goal, int level)
        {
            if (level >= XpTable.MaxLevel) return XpTable.MaxLevel;
            if (goal < 2 || goal < level) return Math.Min(XpTable.MaxLevel, level + 10);
            return Math.Min(goal, XpTable.MaxLevel);
        }

        /// <summary>The same for a screen that has just opened: a goal that is met, even exactly, moves on.</summary>
        public static int NextOnOpen(int goal, int level) => Next(goal <= level ? 0 : goal, level);

        /// <summary>The line for a goal that needs no more XP, or null when there is still some way to go.</summary>
        public static string DoneText(int level, int goal, long xpRemaining)
        {
            if (level >= XpTable.MaxLevel) return $"Mastered · level {XpTable.MaxLevel}";
            return xpRemaining <= 0 ? $"Level {goal} reached" : null;
        }

        /// <summary>A time to wait in plain words: seconds up to days, then years (so a slow goal never reads "36500d").</summary>
        public static string Duration(double seconds)
        {
            if (seconds >= 60.0 * 60 * 24 * 365 * 100) return "over 100 years";
            if (seconds >= 60.0 * 60 * 24 * 365)
            {
                double years = seconds / (60.0 * 60 * 24 * 365);
                return years < 10 ? $"{years:0.#} years" : $"{Math.Round(years):0} years";
            }
            long wholeSeconds = Math.Max(0, (long)Math.Ceiling(seconds));
            var time = TimeSpan.FromSeconds(wholeSeconds);
            if (time.TotalDays >= 1) return $"{(int)time.TotalDays}d {time.Hours}h";
            if (time.TotalHours >= 1) return $"{(int)time.TotalHours}h {time.Minutes}m";
            if (time.TotalMinutes >= 1) return $"{time.Minutes}m {time.Seconds}s";
            return $"{time.Seconds}s";
        }

        /// <summary>How many entries of a row fit as a whole, by where each ends. When some do not, there has to be room for the word that says so.</summary>
        public static int HowManyFit(System.Collections.Generic.IReadOnlyList<float> ends, float room, float moreWidth)
        {
            const float rounding = .5f;
            if (ends.Count == 0 || ends[^1] <= room + rounding) return ends.Count;
            int fits = 0;
            while (fits < ends.Count && ends[fits] + moreWidth <= room + rounding) fits++;
            return fits;
        }

        /// <summary>
        /// The goal line of the farming page. Farming XP comes only from harvests, so one wheat plot at level 95 truly needs
        /// a lifetime. When the plots could do much better, the line says what a full field of the best crop would do.
        /// </summary>
        public static string FarmingEta(double xpRemaining, double xpPerHour, double fullFieldXpPerHour, string bestCrop, int openPlots, int goal, out string detail)
        {
            detail = null;
            double now = xpPerHour > 0 ? xpRemaining * 3600.0 / xpPerHour : double.PositiveInfinity;
            double full = fullFieldXpPerHour > 0 ? xpRemaining * 3600.0 / fullFieldXpPerHour : double.PositiveInfinity;
            string plain = $"~{Duration(now)} to level {goal}";
            if (now <= 60.0 * 60 * 24 * 30 || full > now * 0.8) return plain;
            detail = $"To level {goal} at the rate of your plots now: {Duration(now)}. With all {openPlots} plots on {bestCrop}: {Duration(full)}.";
            return $"~{Duration(full)} with a full field";
        }
    }
}
