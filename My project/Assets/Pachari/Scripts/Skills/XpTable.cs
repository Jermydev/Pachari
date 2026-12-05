using System;

namespace Pachari.Skills
{
    /// <summary>
    /// The XP curve shared by every skill. Levels run from 1 to <see cref="MaxLevel"/>.
    /// Going from level L to L+1 costs BaseXp * Growth^(L-1), so early levels are quick
    /// and late levels take days (about 9.1M total XP to reach 99).
    /// </summary>
    public static class XpTable
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 99;
        public const double BaseXp = 80;
        public const double Growth = 1.1;

        // TotalXp[level] = total XP needed to reach that level. Index 0 is unused.
        private static readonly long[] TotalXp = Build();

        private static long[] Build()
        {
            var table = new long[MaxLevel + 1];
            double total = 0;
            for (int level = MinLevel + 1; level <= MaxLevel; level++)
            {
                total += Math.Floor(BaseXp * Math.Pow(Growth, level - 2));
                table[level] = (long)total;
            }
            return table;
        }

        /// <summary>Total XP at which <paramref name="level"/> is reached.</summary>
        public static long XpForLevel(int level)
        {
            if (level <= MinLevel) return 0;
            if (level >= MaxLevel) return TotalXp[MaxLevel];
            return TotalXp[level];
        }

        /// <summary>XP at which the skill is maxed out; extra XP past this is discarded.</summary>
        public static long MaxXp => TotalXp[MaxLevel];

        public static int LevelForXp(long xp)
        {
            if (xp <= 0) return MinLevel;
            // Binary search for the highest level whose threshold is <= xp.
            int lo = MinLevel, hi = MaxLevel;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TotalXp[mid] <= xp) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>Progress through the current level, 0 to 1. Always 1 at max level.</summary>
        public static float ProgressInLevel(long xp)
        {
            int level = LevelForXp(xp);
            if (level >= MaxLevel) return 1f;
            long start = XpForLevel(level);
            long end = XpForLevel(level + 1);
            return (float)(xp - start) / (end - start);
        }

        /// <summary>XP still needed to reach the next level; 0 at max level.</summary>
        public static long XpToNextLevel(long xp)
        {
            int level = LevelForXp(xp);
            if (level >= MaxLevel) return 0;
            return XpForLevel(level + 1) - Math.Max(0, xp);
        }
    }
}
