using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;

namespace Pachari.UI
{
    /// <summary>The numbers on a piece of gear that a player compares when choosing what to wear.</summary>
    public readonly struct GearStats
    {
        public readonly int Power, Guard, XpPercent, SpeedPercent, YieldPercent, Block, Evasion, Barrier;

        public GearStats(int power, int guard, int xpPercent, int speedPercent, int yieldPercent, int block = 0, int evasion = 0, int barrier = 0)
        {
            Power = power; Guard = guard; XpPercent = xpPercent; SpeedPercent = speedPercent; YieldPercent = yieldPercent;
            Block = block; Evasion = evasion; Barrier = barrier;
        }

        /// <param name="inFights">What it is worth in a fight: a ring for any skill gives its XP and its items only at work.</param>
        public static GearStats Of(ItemDefinition item, bool inFights = false) => item == null ? default
            : new GearStats(item.CombatPower, item.CombatGuard, inFights ? 0 : item.SkillXpBonusPercent, item.ActionSpeedBonusPercent, inFights ? 0 : GearPerks.YieldShown(item),
                ClassDefence.BlockOf(item), ClassDefence.EvasionOf(item), ClassDefence.BarrierOf(item));
    }

    /// <summary>
    /// What changes if a candidate replaces the gear worn now. Only stats that differ are listed,
    /// each with a sign, so "+4 power, -1 defence" reads at a glance.
    /// </summary>
    public static class EquipmentCompare
    {
        /// <summary>Signed differences, or "No change" when the two are the same. Wearing nothing counts as all zeros.</summary>
        public static string Difference(GearStats worn, GearStats candidate)
        {
            var parts = new List<string>();
            Add(parts, candidate.Power - worn.Power, " power");
            Add(parts, candidate.Guard - worn.Guard, " defense");
            Add(parts, candidate.Block - worn.Block, "% block");
            Add(parts, candidate.Evasion - worn.Evasion, "% evasion");
            Add(parts, candidate.Barrier - worn.Barrier, "% barrier");
            Add(parts, candidate.XpPercent - worn.XpPercent, "% XP");
            Add(parts, candidate.SpeedPercent - worn.SpeedPercent, "% speed");
            Add(parts, candidate.YieldPercent - worn.YieldPercent, "% items");
            return parts.Count == 0 ? "No change" : string.Join(", ", parts);
        }

        /// <summary>True when the candidate is better in at least one stat and worse in none.</summary>
        public static bool IsUpgrade(GearStats worn, GearStats candidate)
        {
            int[] d =
            {
                candidate.Power - worn.Power, candidate.Guard - worn.Guard, candidate.XpPercent - worn.XpPercent,
                candidate.SpeedPercent - worn.SpeedPercent, candidate.YieldPercent - worn.YieldPercent,
                candidate.Block - worn.Block, candidate.Evasion - worn.Evasion, candidate.Barrier - worn.Barrier,
            };
            bool better = false;
            foreach (int value in d) { if (value < 0) return false; if (value > 0) better = true; }
            return better;
        }

        private static void Add(List<string> parts, int delta, string unit)
        {
            if (delta != 0) parts.Add($"{(delta > 0 ? "+" : "-")}{System.Math.Abs(delta)}{unit}");
        }

        /// <summary>The plain message for an empty picker: what is missing and where to get it.</summary>
        public static string EmptyText(string slotName, bool isPotion, string craftSkill)
        {
            if (isPotion)
                return "You have no health potions. Buy some in the Shop, under Health potions, or brew them with Alchemy. Put one here, and you drink it whenever your health gets low.";
            string make = string.IsNullOrEmpty(craftSkill) ? "Craft something" : $"Craft something with {craftSkill}";
            return $"Nothing in your bank fits here yet. {make} or look in the Shop, and it will show up here.";
        }
    }
}
