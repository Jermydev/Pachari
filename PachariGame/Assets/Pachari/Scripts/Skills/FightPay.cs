using System;

namespace Pachari.Skills
{
    /// <summary>
    /// What an enemy pays by its level. The XP written on the enemies gives a way to level 99 of about ten days; these shares
    /// make it 25 to 27 days of fighting without a pause for a player with normal gear, crafted or from the chests, and about 30 with
    /// only one crafted weapon and no necklace (FightClimbTests). The first levels stay as quick as they were. The gold of a fight, less its potions, is about what good gathering of that level earns.
    /// </summary>
    public static class FightPay
    {
        private static readonly (int level, double share)[] Xp =
        {
            (8, 1), (14, .83), (20, .65), (25, .55), (30, .48), (35, .42), (40, .335), (45, .275), (50, .215), (55, .175), (65, .18), (75, .23), (85, .39), (90, .5), (98, .47)
        };
        private static readonly (int level, double share)[] Gold =
        {
            (1, 1), (5, .6), (9, .43), (20, .41), (30, .31), (40, .32), (50, .36), (60, .42), (65, .45), (75, .46), (85, .54), (92, .58), (98, .5)
        };

        /// <summary>The one number for how long the later levels take: from level 55 on this part of the XP is paid, by the enemies and by the raid bosses alike. It falls in from
        /// level 45 on. With it a fighter with normal gear is at level 99 after 25 to 27 days.</summary>
        public const double LateXp = .82;
        private static readonly (int level, double share)[] Late = { (45, 1), (55, LateXp) };

        /// <summary>The part that is left of the XP at this level because of <see cref="LateXp"/>.</summary>
        public static double LateShare(int level) => At(Late, level);

        /// <summary>The share of its written XP that an enemy of this level pays.</summary>
        public static double XpShare(int enemyLevel) => At(Xp, enemyLevel) * LateShare(enemyLevel);

        // Since crafted weapons are stronger, enemies die quicker. So each one pays a little less gold, and an hour brings as much as before.
        private static readonly (int level, double share)[] QuickerWins =
        {
            (5, 1), (10, .935), (20, .935), (30, .965), (40, .94), (50, .9), (80, .89)
        };

        /// <summary>The same for its gold.</summary>
        public static double GoldShare(int enemyLevel) => At(Gold, enemyLevel) * At(QuickerWins, enemyLevel);

        /// <summary>So many levels below the fighter, an enemy still pays all of its XP.</summary>
        public const int FullXpLevels = 5;
        /// <summary>However weak it is, it pays this part of it.</summary>
        public const double LeastXp = .1;

        /// <summary>
        /// The part of its XP that an enemy pays a fighter of this level: all of it down to five levels below, then 7% less with every
        /// level, and a tenth from 18 levels below on. So the best place to learn is always near the own level (BestEnemyTests). Its gold and its loot stay as they are.
        /// </summary>
        public static double XpLeft(int fighterLevel, int enemyLevel) => Math.Clamp(1 - (fighterLevel - enemyLevel - FullXpLevels) * .07, LeastXp, 1);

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
