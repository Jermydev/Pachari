using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Fibre plants (Herbalism) spin into twine (Leatherworking); twine strings bows, crossbows and
    /// fishing rods (Woodworking); a rod in Fishing's Tool slot decides which spots (each water's shallows and deep) it can fish and what comes up,
    /// bait shifts the odds, and chests fished up are opened in the bank.
    /// </summary>
    public class FishingRodTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly string[] Fibres = { "flax", "hemp", "silkgrass", "moonreed", "spidervine", "starsilk" };

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void HerbalismPicksSixFibrePlantsThatLeatherworkingSpinsIntoTwine()
        {
            var database = Database();
            var herbalism = database.Get("herbalism");
            var leatherworking = database.Get("leatherworking");
            Assert.AreEqual(25, herbalism.Actions.Count);
            foreach (string fibre in Fibres)
            {
                var pick = herbalism.Actions.SingleOrDefault(a => a.Item.Id == fibre);
                Assert.IsNotNull(pick, $"Herbalism gathers {fibre}");
                var spin = leatherworking.Actions.SingleOrDefault(a => a.Item != null && a.Item.Id == $"{fibre}_twine");
                Assert.IsNotNull(spin, $"Leatherworking spins {fibre} twine");
                Assert.AreEqual(pick.RequiredLevel, spin.RequiredLevel, spin.DisplayName);
                Assert.IsTrue(spin.Ingredients.Any(i => i.item == pick.Item), spin.DisplayName);
                Assert.IsNotNull(spin.Item.Icon, $"{spin.Item.DisplayName} has no icon");
            }
            foreach (string gone in new[] { "clover", "dandelion", "marigold", "mandrake", "frostleaf", "sunfire_lily" })
                Assert.IsNull(database.FindItem(gone), $"{gone} was replaced by a fibre plant");
        }

        [Test]
        public void BowsAndCrossbowsFromFlaxLevelUpNeedTwine()
        {
            var woodworking = Database().Get("woodworking");
            var strung = woodworking.Actions.Where(a => a.Category == "Bows" || a.Category == "Crossbows").ToList();
            Assert.Greater(strung.Count, 20);
            foreach (var action in strung)
            {
                bool twine = action.Ingredients.Any(i => i.item != null && i.item.Id.EndsWith("_twine"));
                Assert.AreEqual(action.RequiredLevel >= 8, twine, $"{action.DisplayName} (level {action.RequiredLevel})");
            }
        }

        private static List<ItemDefinition> Rods(SkillDatabase database) => database.EquipmentFor("fishing")
            .Where(i => i.IsFishingRod && !i.Id.EndsWith("_kit")).OrderBy(i => i.ToolTier).ToList();

        // Every fishing spot, in rod order: each water's shallows, then its deep spot.
        private static List<SkillAction> Waters(SkillDatabase database) =>
            database.Get("fishing").Actions.Where(a => a.CatchesFromTool).OrderBy(a => a.RequiredToolTier).ThenBy(a => a.IsDeepSpot).ToList();

        [Test]
        public void ThirteenRodsEachCarvedWaitLongerForBetterFish()
        {
            var database = Database();
            var rods = Rods(database);
            Assert.AreEqual(13, rods.Count);
            Assert.AreEqual("wooden_rod", rods[0].Id);
            Assert.AreEqual(1, rods[0].RequiredSkillLevel);
            for (int i = 0; i < rods.Count; i++)
            {
                var rod = rods[i];
                Assert.AreEqual(i + 1, rod.ToolTier, rod.DisplayName);
                Assert.AreEqual(0, rod.SkillXpBonusPercent + rod.ActionSpeedBonusPercent + rod.YieldBonusPercent, $"{rod.DisplayName}: unlock only");
                Assert.IsNotNull(rod.Icon, $"{rod.DisplayName} has no icon");
                var made = database.FindSourceAction(rod.Id);
                Assert.IsNotNull(made, $"{rod.DisplayName} is crafted");
                Assert.AreEqual("woodworking", made.Skill.Id);
                Assert.AreEqual(rod.ToolTier > 1, made.Ingredients.Any(x => x.item.Id.EndsWith("_twine")), made.DisplayName);
                if (i == 0) continue;
                Assert.Greater(rod.RequiredSkillLevel, rods[i - 1].RequiredSkillLevel, rod.DisplayName);
                Assert.Greater(rod.BiteSeconds, rods[i - 1].BiteSeconds, $"{rod.DisplayName} waits longer");
            }
        }

        [Test]
        public void EachRodOpensTheDeepWhereYouAreAndTheNextShallows()
        {
            var database = Database();
            var rods = Rods(database);
            var spots = Waters(database);
            var waters = spots.GroupBy(s => s.WaterName).ToList();
            Assert.AreEqual(rods.Count - 1, waters.Count, "one water per rod, the last rod for the last deep spot");
            for (int k = 0; k < waters.Count; k++)
            {
                var shallows = waters[k].Single(s => !s.IsDeepSpot);
                var deep = waters[k].Single(s => s.IsDeepSpot);
                Assert.AreEqual(k + 1, shallows.RequiredToolTier, shallows.DisplayName);
                Assert.AreEqual(k + 2, deep.RequiredToolTier, deep.DisplayName);
                foreach (var spot in new[] { shallows, deep })
                {
                    var rod = rods[spot.RequiredToolTier - 1];
                    Assert.AreEqual(rod.RequiredSkillLevel, spot.RequiredLevel, $"{spot.DisplayName} opens with the {rod.DisplayName}");
                    Assert.IsFalse(string.IsNullOrEmpty(spot.AreaDescription), spot.DisplayName);
                }
            }
            // The chain: the Wooden Rod fishes one spot; every other rod but the last opens two, the last one.
            for (int tier = 1; tier <= rods.Count; tier++)
            {
                var opened = spots.Where(s => s.RequiredToolTier == tier).ToList();
                Assert.AreEqual(tier == 1 || tier == rods.Count ? 1 : 2, opened.Count, $"tier {tier}");
                if (opened.Count == 2) Assert.AreEqual(1, opened.Count(s => s.IsDeepSpot), $"tier {tier}: a deep spot and a shallows");
            }
            Assert.AreEqual("fishing.creek", spots[0].Id, "the creek shallows keep the creek's old id");
        }

        [Test]
        public void EverySpotHasATableForItsRodAndBetterOnly()
        {
            var database = Database();
            var spots = Waters(database);
            var rods = Rods(database);
            foreach (var spot in spots)
            {
                foreach (var rod in rods)
                {
                    var table = spot.CatchTableFor(rod.ToolTier);
                    if (rod.ToolTier < spot.RequiredToolTier)
                    {
                        Assert.AreEqual(0, table.Count, $"{spot.DisplayName} / {rod.DisplayName}: too weak to fish here");
                        continue;
                    }
                    Assert.Greater(table.Count, 0, $"{spot.DisplayName} / {rod.DisplayName}");
                    Assert.AreEqual(100f, CatchOdds.Total(table, null), .5f, $"{spot.DisplayName} / {rod.DisplayName}: chances add up");
                    Assert.IsTrue(table.Any(c => c.junk), $"{spot.DisplayName} / {rod.DisplayName}: some junk");
                    Assert.IsTrue(table.Any(c => !c.junk && !c.rare), $"{spot.DisplayName} / {rod.DisplayName}: some fish");
                    Assert.IsTrue(table.All(c => c.item != null && c.item.Icon != null && c.xp > 0));
                }
            }
            // Each water has fish found nowhere else; its deep spot has less junk and more rare finds.
            float Share(IReadOnlyList<CatchEntry> table, System.Func<CatchEntry, bool> which) =>
                Enumerable.Range(0, table.Count).Where(i => which(table[i])).Sum(i => CatchOdds.Percent(table, i, null));
            foreach (var water in spots.GroupBy(s => s.WaterName))
            {
                var own = water.SelectMany(s => s.RodTables).SelectMany(t => t.catches).Where(c => !c.junk && !c.rare).Select(c => c.item).Distinct()
                    .Where(fish => spots.Where(s => s.WaterName != water.Key).All(s => s.RodTables.All(t => t.catches.All(c => c.item != fish))));
                Assert.GreaterOrEqual(own.Count(), 5, water.Key);
                var shallows = water.Single(s => !s.IsDeepSpot);
                var deep = water.Single(s => s.IsDeepSpot);
                var shallowTable = shallows.CatchTableFor(deep.RequiredToolTier);
                var deepTable = deep.CatchTableFor(deep.RequiredToolTier);
                Assert.Less(Share(deepTable, c => c.junk), Share(shallowTable, c => c.junk), $"{water.Key}: less junk in the deep");
                Assert.Greater(Share(deepTable, c => c.rare), Share(shallowTable, c => c.rare), $"{water.Key}: more finds in the deep");
            }
        }

        [Test]
        public void BetterRodsDropSmallFishLoseJunkAndFindMoreTreasure()
        {
            var database = Database();
            var creek = Waters(database)[0];
            var wooden = creek.CatchTableFor(1);
            var best = creek.CatchTableFor(13);
            float Share(IReadOnlyList<CatchEntry> table, System.Func<CatchEntry, bool> which) =>
                Enumerable.Range(0, table.Count).Where(i => which(table[i])).Sum(i => CatchOdds.Percent(table, i, null));

            var woodenFish = wooden.Where(c => !c.junk && !c.rare).ToList();
            Assert.AreEqual("raw_minnow", woodenFish.OrderByDescending(c => c.weight).First().item.Id, "the Wooden Rod mostly lands minnows");
            Assert.LessOrEqual(woodenFish.Count, 2);
            Assert.AreEqual(0, Share(wooden, c => c.rare), "no treasure on a Wooden Rod");
            Assert.IsFalse(best.Any(c => c.item.Id == "raw_minnow"), "the best rod no longer catches minnows");
            Assert.Less(Share(best, c => c.junk), Share(wooden, c => c.junk));
            Assert.Greater(Share(best, c => c.rare), 0);

            // Every spot: XP per catch never drops as the rod improves.
            foreach (var spot in Waters(database))
                for (int i = 1; i < spot.RodTables.Count; i++)
                    Assert.GreaterOrEqual(CatchOdds.ExpectedXp(spot.RodTables[i].catches, null),
                        CatchOdds.ExpectedXp(spot.RodTables[i - 1].catches, null) - .01, $"{spot.DisplayName} tier {spot.RodTables[i].rodTier}");
        }

        [Test]
        public void RunnerFishesOnlySpotsTheRodReachesAndUsesBait()
        {
            var database = Database();
            var spots = Waters(database);
            var creek = spots[0];
            var creekDeep = spots.Single(s => s.WaterName == creek.WaterName && s.IsDeepSpot);
            var millShallows = spots.Single(s => s.RequiredToolTier == 2 && !s.IsDeepSpot);
            var next = spots.First(s => s.RequiredToolTier == 3);
            var skills = new PlayerSkills();
            skills.AddXp("fishing", XpTable.XpForLevel(creekDeep.RequiredLevel));
            var inventory = new Inventory(80);
            var loadout = new EquipmentLoadout();
            var runner = new ActionRunner(skills, inventory, loadout, database) { Random = new System.Random(7) };

            Assert.IsFalse(runner.TryStart(creek), "no rod, no fishing");
            inventory.Add("wooden_rod", 1);
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("wooden_rod"), inventory, 99));
            Assert.IsTrue(runner.TryStart(creek));
            Assert.IsFalse(runner.TryStart(creekDeep), "the Wooden Rod can't reach the deep water");
            Assert.IsFalse(runner.TryStart(millShallows), "nor the next water");

            // Worm bait: one used per cast, half the junk.
            var bait = database.FindItem("worm_bait");
            inventory.Add(bait.Id, 10);
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Bait, bait, inventory, 99));
            Assert.AreEqual(bait, runner.BaitFor(creek));
            var table = runner.CatchTableFor(creek);
            int junk = Enumerable.Range(0, table.Count).First(i => table[i].junk);
            Assert.AreEqual(CatchOdds.Percent(table, junk, null) / 2f, CatchOdds.Percent(table, junk, bait), .6f);
            runner.TryStart(creek);
            int casts = runner.Tick(database.FindItem("wooden_rod").BiteSeconds * 3 + .01);
            Assert.AreEqual(3, casts);
            Assert.AreEqual(7, inventory.Count(bait.Id));
            Assert.AreEqual(3, table.Where(c => c.item != null).Sum(c => inventory.Count(c.item.Id)), "three things caught");

            // The next rod opens the creek's deep water and the next water's shallows, not the one after.
            runner.Stop();
            inventory.Add("willow_rod", 1);
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("willow_rod"), inventory, 99));
            Assert.IsTrue(runner.TryStart(creekDeep));
            Assert.IsTrue(runner.TryStart(millShallows));
            Assert.IsTrue(runner.TryStart(creek), "a better rod still fishes the shallows behind it");
            Assert.IsFalse(runner.TryStart(next), "the next spots need the next rod (and level)");

            // Swapping rods mid-cast stops fishing at once, even to a rod that could fish here.
            Assert.IsTrue(runner.TryStart(creek));
            bool swappedOut = false;
            runner.ToolSwapped += _ => swappedOut = true;
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("wooden_rod"), inventory, 99));
            Assert.AreEqual(0, runner.Tick(.01));
            Assert.IsTrue(swappedOut);
            Assert.IsNull(runner.Current, "the cast stopped when the rod changed");
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("willow_rod"), inventory, 99));

            runner.TryStart(creek);
            loadout.Unequip("fishing", EquipmentSlot.Tool, inventory);
            bool stopped = false;
            runner.ToolMissing += _ => stopped = true;
            Assert.AreEqual(0, runner.Tick(creek.Duration * 2));
            Assert.IsTrue(stopped);
            Assert.IsNull(runner.Current);
        }
        [Test]
        public void SixBaitsCookedFromWormsThatHerbalismTurnsUp()
        {
            var database = Database();
            var makes = database.Get("cooking").Actions.Where(a => a.Item != null && a.Item.IsBait).OrderBy(a => a.RequiredLevel).ToList();
            Assert.IsFalse(database.Get("fishing").Actions.Any(a => a.Item != null && a.Item.IsBait), "bait is cooked, not made on the Fishing screen");
            Assert.IsTrue(makes.All(m => m.Category == "Bait"), "bait has its own Cooking tab");
            Assert.AreEqual(6, makes.Count);
            foreach (var make in makes)
            {
                Assert.IsTrue(make.Ingredients.Any(i => i.item.Id is "earthworm" or "nightcrawler" or "glowworm"), make.DisplayName);
                Assert.IsFalse(string.IsNullOrEmpty(make.Item.BaitEffectText), make.Item.DisplayName);
            }
            Assert.IsTrue(makes.Any(m => m.Item.BaitJunkPercent < 0), "one bait cuts junk");
            Assert.IsTrue(makes.Any(m => m.Item.BaitBigFishPercent > 0), "one bait brings bigger fish");
            Assert.IsTrue(makes.Any(m => m.Item.BaitRarePercent > 0), "one bait finds more treasure");
            Assert.IsTrue(makes.Any(m => m.Item.BaitBitePercent > 0), "one bait makes fish bite sooner");
            foreach (var pick in database.Get("herbalism").Actions)
                Assert.IsTrue(pick.ChanceDrops.Any(d => d.item != null && d.item.Id.EndsWith("worm") || d.item.Id == "nightcrawler"), $"{pick.DisplayName} turns up worms");
        }

        [Test]
        public void ChestsHoldLootThatAddsUpAndOpenInTheBank()
        {
            var database = Database();
            var chests = Waters(database).SelectMany(w => w.RodTables).SelectMany(t => t.catches).Select(c => c.item)
                .Where(i => i.IsChest).Distinct().ToList();
            Assert.GreaterOrEqual(chests.Count, 4);
            foreach (var chest in chests)
            {
                Assert.AreEqual(100f, chest.ChestLoot.Sum(d => d.chancePercent), .01f, chest.DisplayName);
                Assert.IsTrue(chest.ChestLoot.All(d => d.item != null && d.minimum >= 1 && d.maximum >= d.minimum), chest.DisplayName);
                Assert.IsTrue(chest.ChestLoot.Any(d => d.item.BaseValue >= 100), $"{chest.DisplayName} can hold something valuable");
                Assert.AreSame(chest, database.FindItem(chest.Id));
            }

            var coffer = chests.OrderByDescending(c => c.ChestRolls).First();
            var bank = new Inventory(40);
            bank.Add(coffer.Id, 2);
            var found = coffer.OpenChest(bank, new System.Random(3));
            Assert.AreEqual(coffer.ChestRolls, found.Count);
            Assert.AreEqual(1, bank.Count(coffer.Id));
            foreach (var (item, count) in found) Assert.GreaterOrEqual(bank.Count(item.Id), count);
        }
    }
}