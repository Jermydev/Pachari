using System;

namespace Pachari.Skills
{
    /// <summary>
    /// How much of its written XP an action pays, by the level it needs. The shop's upgrades and Mastery make a
    /// trained player much faster, so the later actions pay a little less on their own: a player who buys the
    /// upgrades as they can afford them lands on the planned climbs (about 30 days for a gathering skill, 60 for
    /// a crafting skill and 90 for farming, see BalanceTests). The first levels pay in full.
    /// </summary>
    public static class SkillPace
    {
        private static readonly int[] Levels = { 12, 27, 36, 40, 50, 70, 90 };
        private static readonly int[] Gathering = { 100, 100, 100, 100, 74, 74, 70 }; // its first XP numbers are small: rounding them down would make two ores pay the same
        private static readonly int[] Crafting = { 100, 91, 91, 89, 83, 76, 70 };
        private static readonly int[] Weaving = { 100, 91, 90, 87, 79, 70, 65 }; // its cloth was the quickest climb of the crafts
        private static readonly int[] Farming = { 100, 91, 91, 88, 82, 77, 73 };

        /// <summary>The share of its written XP, in percent, that an action for this level pays. Fighting always pays all of it.</summary>
        public static double PercentFor(string skillId, SkillGroup group, int requiredLevel)
        {
            if (group == SkillGroup.Combat) return 100;
            var row = skillId == "farming" ? Farming : skillId == "weaving" ? Weaving : group == SkillGroup.Crafting ? Crafting : Gathering;
            if (requiredLevel <= Levels[0]) return row[0];
            for (int i = 1; i < Levels.Length; i++)
                if (requiredLevel <= Levels[i])
                    return row[i - 1] + (row[i] - row[i - 1]) * (requiredLevel - Levels[i - 1]) / (double)(Levels[i] - Levels[i - 1]);
            return row[row.Length - 1];
        }

        public static int Apply(int xp, string skillId, SkillGroup group, int requiredLevel) =>
            xp <= 0 ? xp : Math.Max(1, (int)Math.Round(xp * PercentFor(skillId, group, requiredLevel) / 100.0));
    }
}
