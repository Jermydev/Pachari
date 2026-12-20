using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>
    /// A player who trains one skill without a break, sells everything it gives, and buys each of that skill's upgrades
    /// the moment the level and the gold are there. Mastery counts too, since it comes with the levels. Gear, meals, town,
    /// companions, bank space and the upgrades that ask for a total level are left out, as are the few monster materials.
    /// </summary>
    public sealed class UpgradeBuyer
    {
        public sealed class Work { public double Xp, OwnSeconds, MaterialSeconds, Gold; }

        private readonly SkillDatabase database;
        private readonly SkillDefinition skill;
        private readonly Func<int, IEnumerable<Work>> workAt;
        private readonly bool paidByOthers, buys;
        private readonly List<ToolUpgrade> left;
        private readonly Dictionary<UpgradeKind, int> have = new();
        public double Gold, Spent, Earned;
        /// <summary>Mastery comes with the levels; switched off for the plain climb, with no bonus of any kind.</summary>
        public bool Mastery = true;
        /// <summary>Worn from the first level on, in percent: for GearTests, which asks how much the best gear shortens the way.</summary>
        public int GearXp, GearSpeed, GearYield, GearDouble, GearSave, GearAgain, GearInsight;

        public UpgradeBuyer(SkillDatabase database, string skillId, Func<int, IEnumerable<Work>> workAt, bool buys = true, bool paidByOthers = false, Func<ToolUpgrade, bool> only = null)
        {
            this.database = database; this.workAt = workAt; this.paidByOthers = paidByOthers; this.buys = buys;
            skill = database.Get(skillId);
            left = ToolUpgrades.ForSkill(database, skillId).Where(u => !u.IsBankSpace && (only == null || only(u))).ToList();
        }

        private int Has(UpgradeKind kind) => have.TryGetValue(kind, out int n) ? n : 0;

        /// <summary>Hours to reach each level from 1 (index = level).</summary>
        public double[] HoursToLevels()
        {
            var hours = new double[100];
            double now = 0;
            for (int level = 1; level < 99; level++)
            {
                double xpLeft = XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level);
                var mastery = SkillMasteryCatalog.ForSkill(database, skill.Id).Where(m => Mastery && m.RequiredLevel <= level).ToList();
                while (xpLeft > 1e-3) // never to exactly 0: rounding could go on for ever
                {
                    BuyWhatItCan(level);
                    double xpBonus = 1 + (mastery.Sum(m => m.XpBonusPercent) + Has(UpgradeKind.Xp) + GearXp) / 100.0;
                    double speed = 1 - (mastery.Sum(m => m.SpeedBonusPercent) + Has(UpgradeKind.Speed) + GearSpeed) / 100.0;
                    double more = 1 + (mastery.Sum(m => m.YieldBonusPercent) + Has(UpgradeKind.Yield) + Has(UpgradeKind.Double) + GearYield + GearDouble) / 100.0;
                    double Seconds(Work w) => (w.OwnSeconds * speed + w.MaterialSeconds * (100 - Math.Min(50, Has(UpgradeKind.Save) + GearSave)) / 100.0) / (1 + GearAgain / 100.0);
                    var best = workAt(level).OrderByDescending(w => w.Xp / Seconds(w)).First();
                    double xpPerHour = best.Xp * xpBonus * (1 + GearInsight / 100.0) / Seconds(best) * 3600, goldPerHour = best.Gold * more / Seconds(best) * 3600;
                    double step = xpLeft / xpPerHour;
                    // Stop earlier when the next upgrade can be paid.
                    var next = buys && !paidByOthers ? left.Where(u => u.RequiredLevel <= level).OrderBy(u => u.GoldCost).FirstOrDefault() : null;
                    if (next != null && goldPerHour > 0) step = Math.Min(step, Math.Max(1e-6, (next.GoldCost - Gold) / goldPerHour + 1e-6));
                    now += step; xpLeft -= step * xpPerHour; Gold += step * goldPerHour; Earned += step * goldPerHour;
                }
                hours[level + 1] = now;
            }
            return hours;
        }

        private void BuyWhatItCan(int level)
        {
            if (!buys) return;
            foreach (var upgrade in left.Where(u => u.RequiredLevel <= level).OrderBy(u => u.GoldCost).ToList())
            {
                if (!paidByOthers && Gold < upgrade.GoldCost) break;
                if (!paidByOthers) Gold -= upgrade.GoldCost;
                Spent += upgrade.GoldCost;
                foreach (var (kind, amount) in upgrade.Effects) have[kind] = Has(kind) + amount;
                left.Remove(upgrade);
            }
        }

        // ---- What each kind of skill can do at a level ----

        public static IEnumerable<Work> Gathering(SkillDefinition skill, int level)
        {
            foreach (var action in skill.Actions)
            {
                if (action == null || action.RequiredLevel > level || (action.Item != null && action.Item.IsBait)) continue;
                if (!action.CatchesFromTool) { yield return new Work { Xp = action.Xp, OwnSeconds = action.Duration, Gold = ValueOf(action) }; continue; }
                // Fishing waters count with the best rod the player can hold there (no bait).
                foreach (var rod in skill.EquipmentItems.Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit")
                                                                   && i.RequiredSkillLevel <= level && i.ToolTier >= action.RequiredToolTier))
                {
                    var table = action.CatchTableFor(rod.ToolTier);
                    double total = table.Sum(c => c.weight);
                    yield return new Work { Xp = CatchOdds.ExpectedXp(table, null), OwnSeconds = rod.BiteSeconds, Gold = table.Sum(c => c.weight / total * (c.item?.BaseValue ?? 0)) };
                }
            }
        }

        public static double ValueOf(SkillAction a) =>
            (a.Item?.BaseValue ?? 0) * a.Quantity + a.Byproducts.Where(b => b.item != null).Sum(b => (double)b.item.BaseValue * b.quantity)
            + a.ChanceDrops.Where(d => d.item != null).Sum(d => d.chancePercent / 100.0 * (d.Minimum + d.Maximum) / 2 * d.item.BaseValue);
    }
}
