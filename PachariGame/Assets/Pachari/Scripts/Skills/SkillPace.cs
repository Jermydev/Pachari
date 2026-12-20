using System;

namespace Pachari.Skills
{
    /// <summary>
    /// The way to level 99 without any bonus: about 30 days of nonstop work for a gathering skill, 60 for a crafting skill
    /// (its materials gathered too) and 90 for farming. Every bonus shortens that for real: gear, the shop's upgrades,
    /// mastery, meals, companions, the camp and skill surges. Nothing here makes up for them (see BalanceTests).
    /// The XP written on the actions gives those times. Only weaving pays a little less: its cloth is the quickest to make.
    /// </summary>
    public static class SkillPace
    {
        private static readonly int[] Levels = { 12, 27, 36, 40, 50, 70, 90 };
        private static readonly int[] Weaving = { 100, 98, 96, 95, 92, 90, 89 };

        /// <summary>The share of its written XP, in percent, that an action for this level pays.</summary>
        public static double PercentFor(string skillId, SkillGroup group, int requiredLevel)
        {
            if (skillId != "weaving" || requiredLevel <= Levels[0]) return 100;
            for (int i = 1; i < Levels.Length; i++)
                if (requiredLevel <= Levels[i])
                    return Weaving[i - 1] + (Weaving[i] - Weaving[i - 1]) * (requiredLevel - Levels[i - 1]) / (double)(Levels[i] - Levels[i - 1]);
            return Weaving[Weaving.Length - 1];
        }

        public static int Apply(int xp, string skillId, SkillGroup group, int requiredLevel) =>
            xp <= 0 ? xp : Math.Max(1, (int)Math.Round(xp * PercentFor(skillId, group, requiredLevel) / 100.0));
    }
}
