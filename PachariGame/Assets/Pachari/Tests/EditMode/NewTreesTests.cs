using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The six trees of December 2026, the town parts of their wood and the jewelry of the three small gems, which wait behind <see cref="NewTrees"/>.</summary>
    public class NewTreesTests
    {
        private static readonly (string tree, int level, int xp, int gold)[] Trees =
            { ("alder", 5, 6, 2), ("linden", 15, 9, 4), ("cherry", 40, 16, 16), ("walnut", 50, 75, 26), ("silverleaf", 72, 740, 46), ("whisperwood", 85, 2600, 78) };
        private static readonly (string part, string tree, string building, int level)[] Parts =
        {
            ("alder_barrel", "alder", "bakery", 2), ("linden_awning", "linden", "market", 2), ("cherry_chair", "cherry", "inn", 3),
            ("walnut_shelf", "walnut", "library", 3), ("silverleaf_tent", "silverleaf", "market", 4), ("whisperwood_bench", "whisperwood", "chapel", 5),
        };
        private static readonly string[] Gems = { "jade", "amethyst", "topaz" };
        private static IEnumerable<string> NewItems =>
            Trees.Select(t => t.tree + "_logs").Concat(Parts.Select(p => p.part)).Concat(Gems.SelectMany(g => new[] { g + "_ring", g + "_necklace" }));

        private SkillDatabase db;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewTrees.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            NewTrees.IsOn = true;
        }

        [TearDown] public void TearDown() => NewTrees.IsOn = before;

        private T Off<T>(Func<T> ask)
        {
            NewTrees.IsOn = false;
            try { return ask(); }
            finally { NewTrees.IsOn = true; }
        }

        // ---- The switch ----

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewTrees.IsOn = false;
            var known = db.AllItems.Select(i => i.Id).ToHashSet();
            var made = db.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a != null).ToList();
            foreach (string id in NewItems)
            {
                Assert.IsFalse(known.Contains(id), id);
                Assert.IsNull(db.FindItem(id), id);
                Assert.IsNull(db.FindSourceAction(id), id);
                Assert.IsFalse(made.Any(a => a.Item?.Id == id || a.Ingredients.Any(i => i.item?.Id == id)), id);
                Assert.IsEmpty(GoodsUses.Of(id, db), id);
            }
            Assert.AreEqual(11, db.Get("woodcutting").Actions.Count);
            Assert.IsNull(db.FindAction("woodcutting.alder"));
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = NewItems.Where(id => db.FindItem(id).Icon == null)
                .Concat(Trees.Where(t => Resources.Load<Texture2D>("Pachari/Frontier/woodcutting_" + t.tree) == null).Select(t => "the tree " + t.tree)).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewTrees.InThisVersion) Assert.IsEmpty(missing);
        }

        [Test]
        public void EverythingIsKnownOnceTheSwitchIsOnAndForgottenAgain()
        {
            foreach (string id in NewItems) Assert.IsNotNull(db.FindItem(id), id);
            foreach (string id in NewItems) Assert.IsNotNull(db.FindSourceAction(id), id);
            Assert.IsNull(Off(() => db.FindItem("alder_logs")));
            Assert.IsNotNull(db.FindItem("alder_logs"));
            CollectionAssert.AllItemsAreUnique(db.Skills.SelectMany(s => s.Actions).Where(a => a != null).Select(a => a.Id));
            foreach (string id in NewItems) Assert.IsFalse(RetiredItems.Contains(id), $"{id} would be sold when an old save is opened");
        }

        // ---- The trees ----

        [Test]
        public void SeventeenTreesInTheirOrderAndTheOldOnesAsTheyWere()
        {
            var now = db.Get("woodcutting").Actions.ToList();
            Assert.AreEqual(17, now.Count);
            CollectionAssert.IsOrdered(now.Select(a => a.RequiredLevel));
            CollectionAssert.AllItemsAreUnique(now.Select(a => a.RequiredLevel));
            for (int i = 1; i < now.Count; i++) Assert.Greater(now[i].Xp, now[i - 1].Xp, now[i].Id);
            foreach (var (tree, level, xp, gold) in Trees)
            {
                var action = db.FindAction("woodcutting." + tree);
                Assert.AreEqual((level, xp, 3f, gold), (action.RequiredLevel, (int)action.Xp, (float)action.Duration, action.Item.BaseValue), tree);
                Assert.AreEqual(GearFinds.WorkFindFor("woodcutting", level).Id, action.ChanceDrops.Last().item.Id, tree);
            }
            var old = Off(() => db.Get("woodcutting").Actions.Select(a => (a.Id, a.RequiredLevel, a.Xp, a.Item.BaseValue)).ToList());
            CollectionAssert.AreEqual(old, now.Where(a => Trees.All(t => "woodcutting." + t.tree != a.Id)).Select(a => (a.Id, a.RequiredLevel, a.Xp, a.Item.BaseValue)));
        }

        /// <summary>What a chop is worth with everything that falls beside it: a higher tree never pays less than half a tree below it.</summary>
        [Test]
        public void AHigherTreePaysMoreGold()
        {
            double Worth(SkillAction a) => a.Item.BaseValue + a.ChanceDrops.Where(d => GearFinds.WorkFindOf(d.item.Id) == null).Sum(d => d.item.BaseValue * d.chancePercent / 100.0 * (d.Minimum + d.Maximum) / 2);
            var trees = db.Get("woodcutting").Actions.ToList();
            for (int i = 1; i < trees.Count; i++)
            {
                TestContext.WriteLine($"{trees[i].RequiredLevel} {trees[i].Id}: {Worth(trees[i]):0.0}");
                Assert.Greater(Worth(trees[i]), Worth(trees[i - 1]), trees[i].Id);
            }
        }

        [Test]
        public void TheWayTo99IsThirtyDaysAndNoBandIsRushed()
        {
            double[] Days()
            {
                var trees = db.Get("woodcutting").Actions.ToList();
                var days = new double[100];
                for (int level = 1; level < 99; level++)
                    days[level + 1] = days[level] + (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level))
                        / trees.Where(a => a.RequiredLevel <= level).Max(a => a.Xp / (double)a.Duration) / 86400;
                return days;
            }
            var now = Days();
            var old = Off(Days);
            TestContext.WriteLine($"{old[99]:0.00} days before, {now[99]:0.00} now");
            Assert.That(now[99], Is.EqualTo(30).Within(.5));
            foreach (var (from, to, target) in new[] { (1, 40, 1.25), (40, 60, 3.75), (60, 80, 8.75), (80, 99, 16.9) })
                Assert.That(now[to] - now[from], Is.EqualTo(target).Within(target * .12), $"{from} to {to}");
        }

        // ---- What is made of them ----

        [Test]
        public void TheCraftsTakeAsLongAsBefore([Values("woodworking", "smithing", "weaving", "leatherworking")] string skill)
        {
            double Days() => BalanceTests.DaysTo99(db, skill, b => b.Mastery = false);
            double now = Days(), old = Off(Days);
            TestContext.WriteLine($"{skill}: {old:0.00} days before, {now:0.00} now");
            Assert.That(now, Is.EqualTo(old).Within(old * .01));
        }

        [Test]
        public void EveryTreeHasAPartThatTheTownAsksFor()
        {
            foreach (var (part, tree, building, level) in Parts)
            {
                var recipe = db.FindSourceAction(part);
                Assert.AreEqual("woodworking", recipe.Skill.Id, part);
                Assert.IsTrue(recipe.Ingredients.Any(i => i.item.Id == tree + "_logs"), part);
                Assert.AreEqual(Trees.First(t => t.tree == tree).level, recipe.RequiredLevel, part);
                Assert.AreEqual(part, TownNeeds.For(building, level).Last().ItemId, "the new part comes last, or old gifts would count for the wrong good");
                double worth = recipe.Ingredients.Sum(i => i.item.BaseValue * (double)i.quantity);
                Assert.That(recipe.Item.BaseValue, Is.InRange(worth, worth * 1.3), part);
            }
        }

        [Test]
        public void ThePartsMakeTheTownNoHarder()
        {
            double Hours(string building, int level)
            {
                var effort = new ItemEffort(db);
                return TownNeeds.For(building, level).Where(n => !n.IsGold).Sum(n => effort.SecondsFor(n.ItemId) * n.Count) / 3600;
            }
            var far = new List<string>();
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    double now = Hours(building.Id, level), old = Off(() => Hours(building.Id, level));
                    if (Math.Abs(now - old) > .001) TestContext.WriteLine($"{building.Id} {level}: {old:0.0} hours before, {now:0.0} now");
                    if (Math.Abs(now - old) > old * .12) far.Add($"{building.Id} {level}: {old:0.00} hours before, {now:0.00} now");
                    Assert.AreEqual(Off(() => TownNeeds.GoldFor(building.Id, level)), TownNeeds.GoldFor(building.Id, level));
                }
            Assert.IsEmpty(far);
        }

        // ---- Old saves ----

        /// <summary>A save from before the parts: what was given keeps its share of the way, the part counts as given just as far, and the level can be finished.</summary>
        [Test]
        public void GiftsFromBeforeCountForThePartsToo([Values(0, 25, 50, 99)] int percent)
        {
            foreach (var (part, _, building, level) in Parts)
            {
                var data = Off(() =>
                {
                    var old = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
                    old.Town.SetLevel(building, level - 1);
                    var asked = old.Town.NextNeeds(building);
                    for (int i = 0; i < asked.Count; i++) old.Town.Give(building, i, asked[i].Count * percent / 100);
                    return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old.ToSaveData(DateTime.UtcNow)));
                });
                var town = GameSession.FromSave(0, data, db).Town;
                Assert.AreEqual(level - 1, town.GetLevel(building), building);
                var needs = town.NextNeeds(building);
                Assert.AreEqual(part, needs.Last().ItemId);
                for (int i = 0; i < needs.Count; i++)
                    Assert.That(town.Given(building, i), Is.InRange((long)(needs[i].Count * percent / 100.0 * .8) - 1, needs[i].Count), $"{building} {level}: {needs[i].ItemId ?? "gold"} at {percent}%");
                if (percent == 0) Assert.AreEqual(0, town.Given(building, needs.Count - 1));
                for (int i = 0; i < needs.Count; i++) town.Give(building, i, needs[i].Count);
                Assert.AreEqual(level, town.GetLevel(building), building);
            }
        }

        [Test]
        public void ABuildingThatStandsStaysAndNewGoodsAreSaved()
        {
            var session = GameSession.CreateNew(0, "After", DateTime.UtcNow, db);
            foreach (var building in TownCatalog.Buildings) session.Town.SetLevel(building.Id, TownCatalog.MaxLevel);
            foreach (string id in NewItems) session.Inventory.Add(id, 7);
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), db);
            foreach (var building in TownCatalog.Buildings) Assert.AreEqual(TownCatalog.MaxLevel, back.Town.GetLevel(building.Id));
            foreach (string id in NewItems) Assert.AreEqual(7, back.Inventory.Count(id), id);
        }

        // ---- The jewelry ----

        [Test]
        public void TheSmallGemsMakeJewelryForFightsBelowTheSapphire()
        {
            var ring = db.FindItem("sapphire_ring");
            var necklace = db.FindItem("sapphire_necklace");
            ItemDefinition lastRing = null, lastNecklace = null;
            foreach (string gem in Gems)
            {
                var r = db.FindItem(gem + "_ring");
                var n = db.FindItem(gem + "_necklace");
                foreach (var piece in new[] { r, n })
                {
                    var recipe = db.FindSourceAction(piece.Id);
                    Assert.AreEqual("smithing", recipe.Skill.Id);
                    Assert.AreEqual(piece.RequiredSkillLevel, recipe.RequiredLevel, piece.Id);
                    Assert.AreEqual(GearRarity.None, piece.GearRarity);
                    Assert.IsFalse(recipe.IsOneOff, piece.Id);
                    Assert.IsNotEmpty(piece.Description);
                    Assert.GreaterOrEqual(piece.BaseValue, recipe.Ingredients.Sum(i => i.item.BaseValue * i.quantity), piece.Id);
                    foreach (var skill in db.Skills.Where(s => s.Group != SkillGroup.Combat)) Assert.IsFalse(piece.Fits(skill.Id, piece.EquipmentSlot), $"{piece.Id} is no work gear, but fits {skill.Id}");
                }
                Assert.IsTrue(n.Fits("combat", necklace.EquipmentSlot), n.Id);
                foreach (string style in new[] { "melee", "ranged", "magic" })
                    Assert.IsTrue(r.Fits(style, EquipmentSlot.Ring1) && r.Fits(style, r.EquipmentSlot), $"{r.Id}, {style}");
                Assert.Less(r.BaseValue, ring.BaseValue);
                Assert.Less(n.BaseValue, necklace.BaseValue);
                Assert.Less(n.CombatPower, necklace.CombatPower);
                if (lastRing != null) Assert.Greater(r.BaseValue, lastRing.BaseValue);
                if (lastNecklace != null) Assert.IsTrue(n.BaseValue > lastNecklace.BaseValue && BetterGear.NecklaceWorth(n) > BetterGear.NecklaceWorth(lastNecklace), n.Id);
                (lastRing, lastNecklace) = (r, n);
            }
            Assert.AreEqual(new[] { (0, 0, 1), (0, 0, 2), (4, 4, 0) }, Gems.Select(g => db.FindItem(g + "_necklace"))
                .Select(n => (n.CombatPower, n.CombatGuard, (int)GearPerks.Of(n).Where(p => p.perk == GearPerk.EnemyGold).Sum(p => p.amount))).ToArray(), "power, defense and gold from enemies");
        }

        /// <summary>A necklace that only finds gold is better than none, power is better than gold, and the window names it once for all fights.</summary>
        [Test]
        public void BetterGearNamesTheNecklacesInTheBank()
        {
            var session = GameSession.CreateNew(0, "Necklaces", DateTime.UtcNow, db);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(60));
            List<GearSwap> Named() => BetterGear.ForAll(session, db).Where(s => s.Slot == EquipmentSlot.Charm).ToList();
            Assert.IsEmpty(Named());
            foreach (string gem in Gems)
            {
                session.Inventory.Add(gem + "_necklace", 1);
                var swap = Named().Single();
                Assert.AreEqual(gem + "_necklace", swap.New.Id);
                Assert.AreEqual(1, BetterGear.Wear(session, Named()));
                Assert.AreEqual(gem + "_necklace", session.Equipment.GetItemId("combat", EquipmentSlot.Charm));
                Assert.IsEmpty(Named(), "the older ones in the bank are no better");
            }
            session.Equipment.Unequip("combat", EquipmentSlot.Charm, session.Inventory);
            Assert.IsEmpty(Off(Named), "as before while the switch is off");
        }
    }
}
