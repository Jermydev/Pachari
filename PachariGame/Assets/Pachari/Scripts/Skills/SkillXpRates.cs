using Pachari.Items;

namespace Pachari.Skills
{
    /// <summary>Which item trains a skill fastest at a level, before any gear, food or event bonus.</summary>
    public static class SkillXpRates
    {
        /// <summary>What making or gathering one of something pays, and how long it takes.</summary>
        public readonly struct Item
        {
            public readonly double Xp;
            public readonly float Seconds;

            public Item(double xp, float seconds)
            {
                Xp = xp;
                Seconds = seconds;
            }

            public bool IsNone => Xp <= 0 || Seconds <= 0;
            public double XpPerSecond => IsNone ? 0 : Xp / Seconds;
        }

        /// <summary>
        /// The item that gives the most XP for the time among the normal ones (no relics or other one-offs) a player of this level has
        /// unlocked. A fishing cast counts as one item, with the average catch of the best rod for
        /// the level. None for farming, whose crops grow on their own.
        /// </summary>
        public static Item BestItem(SkillDefinition skill, int level)
        {
            Item best = default;
            if (skill == null) return best;
            foreach (var action in skill.Actions)
            {
                if (action == null || action.RequiredLevel > level || action.IsOneOff) continue;
                if (!action.CatchesFromTool)
                {
                    best = Better(best, new Item(action.Xp, action.Duration));
                    continue;
                }
                foreach (var rod in skill.EquipmentItems)
                {
                    if (rod == null || !rod.IsFishingRod || rod.RequiredSkillLevel > level || rod.ToolTier < action.RequiredToolTier) continue;
                    best = Better(best, new Item(CatchOdds.ExpectedXp(action.CatchTableFor(rod.ToolTier), null),
                        CatchOdds.BiteSeconds(rod, null, action.Duration)));
                }
            }
            return best;
        }

        private static Item Better(Item a, Item b) => b.XpPerSecond > a.XpPerSecond ? b : a;
    }
}
