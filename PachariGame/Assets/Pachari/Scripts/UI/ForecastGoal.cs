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
    }
}
