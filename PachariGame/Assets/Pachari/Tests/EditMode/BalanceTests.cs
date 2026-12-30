using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Checks the real data against the pacing targets for a player who always runs the best unlocked action and has no
    /// bonus at all: about 30 days from level 1 to 99 in a gathering skill (bonuses then shorten that for real), split 1-40 ~1.25 days, 40-60 ~3.75 days, 60-80 ~8.75 days and 80-99 ~16.9 days.
    /// </summary>
    public class BalanceTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";

        private const double Tolerance = 0.12;

        private static readonly (int from, int to, double days)[] Bands =
        {
            (1, 40, 1.25),
            (40, 60, 3.75),
            (60, 80, 8.75),
            (80, 99, 16.9),
        };

        private static readonly string[] GatheringSkills = { "mining", "woodcutting", "fishing", "herbalism", "hunting" };

        /// <summary>
        /// The fastest XP per second at a level. Fishing waters count with the best rod the player can
        /// hold there (no bait); bait recipes are crafting, not gathering, and are left out.
        /// </summary>
        private static double BestRate(SkillDefinition skill, int level)
        {
            double best = 0;
            foreach (var action in skill.Actions)
            {
                if (action == null || action.RequiredLevel > level || (action.Item != null && action.Item.IsBait)) continue;
                if (!action.CatchesFromTool) { best = System.Math.Max(best, action.Xp / (double)action.Duration); continue; }
                foreach (var rod in skill.EquipmentItems.Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit")
                                                                   && i.RequiredSkillLevel <= level && i.ToolTier >= action.RequiredToolTier))
                    best = System.Math.Max(best, CatchOdds.ExpectedXp(action.CatchTableFor(rod.ToolTier), null) / rod.BiteSeconds);
            }
            return best;
        }

        /// <summary>Hours to reach each level for a player who buys the upgrades (or who never does).</summary>
        private static double[] GatheringHours(SkillDatabase database, string skillId, bool buys = true, System.Action<UpgradeBuyer> dress = null)
        {
            var buyer = new UpgradeBuyer(database, skillId, level => UpgradeBuyer.Gathering(database.Get(skillId), level), buys);
            dress?.Invoke(buyer);
            return buyer.HoursToLevels();
        }

        /// <summary>The days to level 99 with this gear on from the first level. Materials take as long as without gear.</summary>
        internal static double DaysTo99(SkillDatabase database, string skillId, System.Action<UpgradeBuyer> dress) =>
            (GatheringSkills.Contains(skillId) ? GatheringHours(database, skillId, true, dress) : CraftingHours(database, skillId, true, dress))[99] / 24;

        /// <summary>No upgrades, no mastery, no gear: the climb without a single bonus.</summary>
        private static readonly System.Action<UpgradeBuyer> Plain = buyer => buyer.Mastery = false;

        [Test] public void WithoutAnyBonusEachBandAndTheWholeClimbTo99TakeTheTargetTime() => Cases.Run(this);
        private void WithoutAnyBonusEachBandAndTheWholeClimbTo99TakeTheTargetTime([ValueSource(nameof(GatheringSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            var skill = database.Get(skillId);
            Assert.IsNotNull(skill, skillId);

            var hours = GatheringHours(database, skillId, false, Plain);
            foreach (var (from, to, days) in Bands)
            {
                double actualDays = (hours[to] - hours[from]) / 24;
                Assert.That(actualDays, Is.EqualTo(days).Within(days * Tolerance),
                    $"{skill.DisplayName} {from}-{to}: {actualDays:0.00} days, target {days} days");
            }
            // The whole climb is held tighter than each band: 30 days, within 5%.
            double total = hours[99] / 24;
            Assert.That(total, Is.EqualTo(30).Within(30 * 0.05), $"{skill.DisplayName}: {total:0.00} days to 99");
        }

        /// <summary>Bonuses are never balanced away: upgrades and mastery, XP gear and a skill surge each shorten the climb for real.</summary>
        [Test] public void EveryBonusShortensTheClimb() => Cases.Run(this);
        private void EveryBonusShortensTheClimb([ValueSource(nameof(GatheringSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            double Days(bool buys, System.Action<UpgradeBuyer> with) => GatheringHours(database, skillId, buys, with)[99] / 24;
            double plain = Days(false, Plain), mastery = Days(false, null), bought = Days(true, null);
            Assert.Less(mastery, plain * .97, "mastery");
            Assert.Less(bought, mastery * .9, "upgrades");
            Assert.That(bought / plain, Is.InRange(.6, .8), $"{skillId}: {plain:0.0} days plain, {bought:0.0} with upgrades and mastery");
            Assert.That(Days(false, b => { b.Mastery = false; b.GearXp = 25; }), Is.EqualTo(plain / 1.25).Within(.05), "25% more XP is a quarter more XP, all the way");
            foreach (var action in database.Get(skillId).Actions)
                Assert.AreEqual(100, SkillPace.PercentFor(skillId, SkillGroup.Gathering, action.RequiredLevel), "no hidden cut");
        }

        [Test]
        public void FirstLevelUpComesQuickly()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            double seconds = GatheringHours(database, "mining")[2] * 3600;
            Assert.Less(seconds, 180, $"level 2 takes {seconds:0}s");
        }

        /// <summary>The first levels come a third sooner, and the way to 99 is as long as it was.</summary>
        [Test] public void TheFirstTwentyLevelsAreQuickAndTheClimbAsLongAsBefore() => Cases.Run(this);
        private void TheFirstTwentyLevelsAreQuickAndTheClimbAsLongAsBefore([ValueSource(nameof(GatheringSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var before = XpTable.PlainCurve();
            double old20 = 0, now20 = 0, old99 = 0, now99 = 0;
            for (int level = 1; level < XpTable.MaxLevel; level++)
            {
                double rate = BestRate(database.Get(skillId), level) * 3600;
                double then = (before[level + 1] - before[level]) / rate, now = (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / rate;
                if (level < 20) { old20 += then; now20 += now; }
                old99 += then; now99 += now;
            }
            Assert.That(now20 / old20, Is.InRange(.6, .72), $"{skillId}: level 20 after {now20:0.0} hours, it was {old20:0.0}");
            Assert.That(now99 / old99, Is.EqualTo(1).Within(.002), $"{skillId}: {now99 / 24:0.00} days to 99, it was {old99 / 24:0.00}");
        }

        [Test]
        public void EachTierGivesMoreXpPerSecond()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            foreach (var skillId in GatheringSkills.Where(id => id != "fishing"))
            {
                var rates = database.Get(skillId).Actions.OrderBy(a => a.RequiredLevel)
                    .Select(a => a.Xp / (double)a.Duration).ToArray();
                for (int i = 1; i < rates.Length; i++)
                    Assert.Greater(rates[i], rates[i - 1], $"{skillId} tier {i + 1}");
            }

            // Fishing: every better rod and every new water raises the best rate the day it unlocks. A deep spot comes later than its rod, for its fish and treasure.
            var fishing = database.Get("fishing");
            var unlocks = fishing.EquipmentItems.Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit")).Select(i => i.RequiredSkillLevel)
                .Concat(fishing.Actions.Where(a => a != null && a.CatchesFromTool && !a.IsDeepSpot).Select(a => a.RequiredLevel))
                .Where(level => level > 1).Distinct();
            foreach (int level in unlocks)
                Assert.Greater(BestRate(fishing, level), BestRate(fishing, level - 1), $"fishing level {level}");
        }

        // ---- Crafting skills: counted with the time to gather everything the recipes use ----

        private static readonly string[] CraftingSkills = { "alchemy", "cooking", "leatherworking", "smithing", "weaving", "woodworking", "runecarving" };

        /// <summary>Seconds to get one unit of an ingredient: for "any fish" the cheapest fish of its tier.</summary>
        internal static double IngredientSeconds(SkillDatabase database, System.Collections.Generic.Dictionary<string, double> cost, RecipeIngredient input)
        {
            if (input.fishTier <= 0) return cost.TryGetValue(input.item.Id, out var each) ? each : double.PositiveInfinity;
            double best = double.PositiveInfinity;
            foreach (var fish in database.FishOfTier(input.fishTier))
                if (cost.TryGetValue(fish.Id, out var c)) best = System.Math.Min(best, c);
            return best;
        }

        /// <summary>Seconds of work for one of each item from nothing: the cheapest way to make or gather it, ingredients included. Items that need combat or crops are left out (infinite).</summary>
        internal static System.Collections.Generic.Dictionary<string, double> SecondsPerItem(SkillDatabase database)
        {
            var actions = database.Skills.SelectMany(s => s.Actions).Where(a => a != null).ToList();
            var cost = new System.Collections.Generic.Dictionary<string, double>();
            for (int pass = 0; pass < 12; pass++)
                foreach (var a in actions)
                {
                    double seconds = a.Duration;
                    foreach (var input in a.Ingredients)
                        if (input.item != null) seconds += input.quantity * IngredientSeconds(database, cost, input);
                    if (double.IsInfinity(seconds)) continue;
                    void Put(ItemDefinition item, double perCompletion)
                    {
                        if (item == null || perCompletion <= 0) return;
                        double each = seconds / perCompletion;
                        if (!cost.TryGetValue(item.Id, out var old) || each < old) cost[item.Id] = each;
                    }
                    Put(a.Item, a.Quantity);
                    foreach (var b in a.Byproducts) Put(b.item, b.quantity);
                    foreach (var d in a.ChanceDrops) Put(d.item, d.chancePercent / 100.0 * (d.Minimum + d.Maximum) / 2);
                    foreach (var table in a.RodTables)
                    {
                        double total = table.catches.Sum(x => x.weight);
                        foreach (var x in table.catches) Put(x.item, x.weight / total);
                    }
                }
            return cost;
        }

        /// <summary>The fastest XP per hour at every level 1-98 when always doing the best unlocked recipe, ingredients' gathering time counted.</summary>
        private static double[] CraftingRates(SkillDatabase database, SkillDefinition skill)
        {
            var cost = SecondsPerItem(database);
            var rates = new double[99];
            for (int level = 1; level < 99; level++)
                foreach (var a in skill.Actions.Where(a => a != null && a.RequiredLevel <= level && a.Category != "Relics"))
                {
                    double seconds = a.Duration;
                    foreach (var input in a.Ingredients)
                        seconds += input.quantity * IngredientSeconds(database, cost, input);
                    rates[level] = System.Math.Max(rates[level], a.Xp * 3600 / seconds);
                }
            return rates;
        }

        /// <summary>What a crafting skill can do at a level: each recipe with the time its ingredients take.</summary>
        internal static double[] CraftingHours(SkillDatabase database, string skillId, bool buys = true, System.Action<UpgradeBuyer> dress = null, System.Func<SkillAction, bool> only = null)
        {
            var cost = SecondsPerItem(database);
            var works = database.Get(skillId).Actions.Where(a => a != null && a.Category != "Relics" && (only == null || only(a))).Select(a => (a.RequiredLevel, work: new UpgradeBuyer.Work
            {
                Xp = a.Xp, OwnSeconds = a.Duration, Gold = UpgradeBuyer.ValueOf(a),
                MaterialSeconds = a.Ingredients.Sum(i => i.quantity * IngredientSeconds(database, cost, i)),
            })).Where(w => !double.IsInfinity(w.work.MaterialSeconds)).ToList();
            var buyer = new UpgradeBuyer(database, skillId, level => works.Where(w => w.RequiredLevel <= level).Select(w => w.work), buys);
            dress?.Invoke(buyer);
            return buyer.HoursToLevels();
        }

        [Test] public void WithoutAnyBonusEachCraftingSkillTakesAboutSixtyDaysToReach99CountingGathering() => Cases.Run(this);
        private void WithoutAnyBonusEachCraftingSkillTakesAboutSixtyDaysToReach99CountingGathering([ValueSource(nameof(CraftingSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            double days = CraftingHours(database, skillId, false, Plain)[99] / 24;
            Assert.That(days, Is.EqualTo(60).Within(3), $"{skillId}: {days:0.0} days to 99 including gathering the ingredients");
        }

        [Test] public void CraftingClimbIsSmooth() => Cases.Run(this);
        private void CraftingClimbIsSmooth([ValueSource(nameof(CraftingSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var rates = CraftingRates(database, database.Get(skillId));
            for (int level = 2; level < 99; level++)
                Assert.GreaterOrEqual(rates[level], rates[level - 1], $"{skillId}: best XP per hour drops at level {level}");
            // Above 30 (where the XP curve starts) the best rate never sits still for long: +20% every 15 levels.
            for (int level = 31; level + 15 < 99; level++)
                Assert.GreaterOrEqual(rates[level + 15], rates[level] * 1.2, $"{skillId}: level {level} to {level + 15} barely improves");
            // The first 40 levels take a couple of days: not an afternoon, not a week.
            double days40 = CraftingHours(database, skillId, false, Plain)[40] / 24;
            Assert.That(days40, Is.InRange(1.3, 3.7), $"{skillId}: {days40:0.0} days to level 40");
        }
    }
}
