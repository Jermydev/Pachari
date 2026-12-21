using System;

namespace Pachari.Skills
{
    /// <summary>
    /// The XP curve shared by every skill. Levels run from 1 to <see cref="MaxLevel"/>.
    /// Going from level L to L+1 costs BaseXp * Growth^(L-1), and with the gathering tiers that is about 1.25 days
    /// to 40, 3.75 more to 60, 8.6 more to 80 and 16.5 more to 99: about 30 days from level 1 to 99.
    /// The first levels cost less, so a new player sees more of the game on the first evening: up to level 20 only
    /// two thirds, which makes it 1.5 hours instead of 2.3. What they save is paid back between 30 and 40, so level 40
    /// and everything after it needs the same XP in all as without this. No level ever needs more XP in all than on the
    /// plain curve: a save from before keeps its XP and its levels, and may find itself a level higher.
    /// Tuned together with the gathering action XP in PachariSetup; BalanceTests checks the timings.
    /// </summary>
    public static class XpTable
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 99;
        public const double BaseXp = 230;
        public const double Growth = 1.158;
        /// <summary>The part of the plain cost that a level up to <see cref="QuickUntil"/> asks for.</summary>
        public const double QuickShare = 2 / 3.0;
        /// <summary>Up to QuickUntil a level costs that part; by PlainFrom it is back at the plain cost; at EvenAt the total is the plain one again.</summary>
        public const int QuickUntil = 20, PlainFrom = 30, EvenAt = 40;

        // TotalXp[level] = total XP needed to reach that level. Index 0 is unused.
        private static readonly long[] TotalXp = Build();

        private static long[] Build()
        {
            var table = PlainCurve();
            long PlainCost(int level) => table[level] - table[level - 1];
            // From 20 to 30 the cost comes back to the plain one, step by step, so no level is a wall.
            double Share(int level) => level <= QuickUntil ? QuickShare
                : QuickShare + (1 - QuickShare) * (level - QuickUntil) / (PlainFrom - QuickUntil + 1);
            var saved = new long[EvenAt + 1]; // XP needed less than on the plain curve
            for (int level = MinLevel + 1; level <= PlainFrom; level++)
                saved[level] = saved[level - 1] + (long)Math.Floor(PlainCost(level) * (1 - Share(level)));
            long toPayBack = saved[PlainFrom], costThere = table[EvenAt] - table[PlainFrom];
            for (int level = PlainFrom + 1; level <= EvenAt; level++)
                saved[level] = toPayBack - (long)(toPayBack * (double)(table[level] - table[PlainFrom]) / costThere);
            for (int level = MinLevel + 1; level < EvenAt; level++) table[level] -= saved[level];
            return table;
        }

        /// <summary>The total XP for every level without the quick start.</summary>
        internal static long[] PlainCurve()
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
