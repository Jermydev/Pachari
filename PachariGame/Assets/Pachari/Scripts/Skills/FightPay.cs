using System;

namespace Pachari.Skills
{
    /// <summary>
    /// What an enemy pays by its level. The XP written on the enemies gives a way to level 99 of about ten days; these shares
    /// make it about 30 days of fighting without a pause and without any bonus, like gathering (FightClimbTests). The first
    /// levels stay as quick as they were. The gold of a fight, less its potions, is about what good gathering of that level earns.
    /// </summary>
    public static class FightPay
    {
        private static readonly (int level, double share)[] Xp =
        {
            (8, 1), (14, .83), (20, .65), (25, .55), (30, .48), (35, .42), (40, .335), (45, .275), (50, .215), (55, .175), (65, .18), (75, .23), (85, .39), (90, .5), (98, .47)
        };
        private static readonly (int level, double share)[] Gold =
        {
            (1, 1), (5, .6), (10, .45), (20, .37), (30, .31), (40, .32), (50, .36), (60, .42), (65, .45), (75, .43), (85, .54), (92, .58), (98, .5)
        };

        /// <summary>The share of its written XP that an enemy of this level pays.</summary>
        public static double XpShare(int enemyLevel) => At(Xp, enemyLevel);

        /// <summary>The same for its gold.</summary>
        public static double GoldShare(int enemyLevel) => At(Gold, enemyLevel);

        // Between two steps the share changes evenly, by the same part with every level.
        private static double At((int level, double share)[] steps, int level)
        {
            if (level <= steps[0].level) return steps[0].share;
            for (int i = 1; i < steps.Length; i++)
                if (level <= steps[i].level)
                    return steps[i - 1].share * Math.Pow(steps[i].share / steps[i - 1].share, (level - steps[i - 1].level) / (double)(steps[i].level - steps[i - 1].level));
            return steps[steps.Length - 1].share;
        }
    }
}
