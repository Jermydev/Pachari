using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>What is made and gathered from level 70 on has a use at that level: in recipes, the town, the tool upgrades and the raids.</summary>
    public class GoodsUseTests
    {
        private const int Late = 70;
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession NewSession() => GameSession.CreateNew(0, "Goods", DateTime.UtcNow, database).WithoutPetLuck();
        private GameSession Load(SaveData data) => GameSession.FromSave(0, data, database);

        /// <summary>The lowest level at which each thing can be made, gathered, caught or grown.</summary>
        private Dictionary<string, (int level, string skill)> Levels()
        {
            var levels = new Dictionary<string, (int, string)>();
            void Note(ItemDefinition item, int level, string skill)
            {
                if (item != null && (!levels.TryGetValue(item.Id, out var known) || level < known.Item1)) levels[item.Id] = (level, skill);
            }
            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    if (!action.CatchesFromTool) Note(action.Item, action.RequiredLevel, skill.Id);
                    foreach (var part in action.Byproducts) Note(part.item, action.RequiredLevel, skill.Id);
                    foreach (var drop in action.ChanceDrops) Note(drop.item, action.RequiredLevel, skill.Id);
                    foreach (var fish in action.RodTables.SelectMany(t => t.catches)) Note(fish.item, action.RequiredLevel, skill.Id);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) { Note(crop.ProduceItem, crop.RequiredLevel, skill.Id); Note(crop.SeedItem, crop.RequiredLevel, skill.Id); }
            }
            return levels;
        }

        /// <summary>What an item is good for beside being sold.</summary>
        private List<string> UsesOf(ItemDefinition item)
        {
            var uses = GoodsUses.Of(item.Id, database).Select(u => $"{u.place}: {u.detail}").ToList();
            if (item.IsEquipment || item.IsForAnySkill) uses.Add($"Worn: {item.EquipmentSkillId} {item.RequiredSkillLevel}");
            if (item.HealingAmount > 0) uses.Add("Heals");
            if (item.HasSkillBuff) uses.Add($"Eaten: {item.SkillBuffSkillId}");
            if (item.IsChest) uses.Add("Opened");
            foreach (var action in database.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a != null && a.Ingredients.Any(i => i.Accepts(item))))
                uses.Add($"Recipe: {action.DisplayName} ({action.Skill.DisplayName} {action.RequiredLevel})");
            foreach (var crop in database.Skills.SelectMany(s => s.Crops).Where(c => c != null && c.SeedItem == item)) uses.Add($"Planted: {crop.DisplayName}");
            foreach (var quest in NewSession().Quests.Definitions.Where(q => q.TargetItemId == item.Id)) uses.Add($"Quest: {quest.Title}");
            return uses;
        }

        [Test]
        public void NothingFromLevelSeventyUpCanOnlyBeSold()
        {
            var idle = Levels().Where(l => l.Value.level >= Late).Select(l => database.FindItem(l.Key)).Where(i => UsesOf(i).Count == 0).Select(i => i.Id).ToList();
            Assert.IsEmpty(idle, "give these a use in the town, an upgrade, a raid or a recipe: " + string.Join(", ", idle));
        }

        [Test]
        public void EveryCraftIsAskedForItsLateGoodsInAtLeastThreePlaces()
        {
            var levels = Levels();
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting))
            {
                var asked = levels.Where(l => l.Value.skill == skill.Id && l.Value.level >= Late)
                    .SelectMany(l => GoodsUses.Of(l.Key, database).Select(u => (item: l.Key, u.place, u.detail))).ToList();
                string text = $"{skill.Id}: " + string.Join("; ", asked.Select(a => $"{a.item} for {a.detail}"));
                Assert.GreaterOrEqual(asked.Count, 3, text);
                Assert.GreaterOrEqual(asked.Select(a => a.item).Distinct().Count(), 2, text);
                Assert.GreaterOrEqual(asked.Select(a => a.place).Distinct().Count(), 2, text);
            }
        }

        [Test]
        public void TheTownTheUpgradesAndTheRaidsAskForNothingAboveTheirLevel()
        {
            var levels = Levels();
            int LevelOf(string item) => levels.TryGetValue(item, out var known) ? known.level : 1; // loot
            var most = new[] { 0, 20, 35, 60, 80, 95 };
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    var goods = TownNeeds.For(building.Id, level).Where(n => !n.IsGold).ToList();
                    foreach (var need in goods) Assert.LessOrEqual(LevelOf(need.ItemId), most[level], $"{building.Id} {level}: {need.ItemId}");
                    if (level >= 4) Assert.GreaterOrEqual(goods.Max(n => LevelOf(n.ItemId)), level == 4 ? 70 : 80, $"{building.Id} {level}");
                }
            foreach (var upgrade in ToolUpgrades.All(database).Where(u => u.Materials.Count > 0))
                foreach (var cost in upgrade.Materials)
                    Assert.LessOrEqual(LevelOf(cost.ItemId), upgrade.RequiredLevel, $"{upgrade.Id}: {cost.ItemId}");
            foreach (var boss in RaidCatalog.Bosses)
                foreach (var supply in boss.Supplies) Assert.LessOrEqual(LevelOf(supply.ItemId), boss.Level, $"{boss.Id}: {supply.ItemId}");
        }

        /// <summary>The work in it, from nothing and without gear; loot and crops are not counted.</summary>
        [Test]
        public void TheLateGoodsAreHoursOfWorkAndNotDays()
        {
            var seconds = BalanceTests.SecondsPerItem(database);
            double Hours(string item, long count) => seconds.TryGetValue(item, out double each) ? each * count / 3600 : 0;
            foreach (var building in TownCatalog.Buildings)
                foreach (var (level, least, most) in new[] { (4, 1.2, 7.0), (5, 2.5, 12.0) })
                {
                    double hours = TownNeeds.For(building.Id, level).Where(n => !n.IsGold).Sum(n => Hours(n.ItemId, n.Count));
                    TestContext.WriteLine($"{building.Id} {level}: {hours:0.0} hours");
                    Assert.That(hours, Is.InRange(least, most), $"{building.Id} {level}");
                }
            foreach (var upgrade in ToolUpgrades.All(database).Where(u => u.Materials.Count > 2))
            {
                double hours = Hours(upgrade.Materials[2].ItemId, upgrade.Materials[2].Count);
                TestContext.WriteLine($"{upgrade.Id}: {upgrade.Materials[2].ItemId} {hours:0.0} hours");
                Assert.That(hours, Is.InRange(.15, 2), upgrade.Id);
            }
        }

        [Test]
        public void TheItemWindowSaysWhoAsksForIt()
        {
            var session = NewSession();
            foreach (string id in Levels().Where(l => l.Value.level >= Late).Select(l => l.Key))
            {
                var item = database.FindItem(id);
                var lines = ItemRoutes.Uses(session, database, item);
                var used = ItemCatalog.GetVisualProvenance(item, database).Single(g => g.Title == "Used in").Entries;
                foreach (var (place, detail) in GoodsUses.Of(id, database))
                {
                    Assert.IsTrue(used.Any(e => e.Name == place && e.Details.Contains(detail)), $"{id}: {detail} in the hover card");
                    Assert.IsTrue(place == GoodsUses.Town ? lines.Any(l => l.Text.StartsWith("Build the ")) : place == GoodsUses.Tools ? lines.Any(l => l.Text.StartsWith("Upgrade: "))
                        : lines.Any(l => l.Text.StartsWith("Supplies for ")), $"{id}: {detail} in the item window");
                }
            }
            // Also what a later level of a building asks for, but not as something to do now.
            var bar = database.FindItem("worldheart_bar");
            Assert.IsFalse(ItemRoutes.Uses(session, database, bar).Single(r => r.Text == "Build the Blacksmith").Open);
            session.Town.SetLevel("blacksmith", 4);
            Assert.IsTrue(ItemRoutes.Uses(session, database, bar).Single(r => r.Text == "Build the Blacksmith").Open);
            session.Town.SetLevel("blacksmith", 5);
            Assert.IsFalse(ItemRoutes.Uses(session, database, bar).Any(r => r.Text == "Build the Blacksmith"));
        }

        // ---- Old saves ----

        private SaveData OldTown(string building, int level, params (int need, long amount)[] gifts)
        {
            var session = NewSession();
            session.Town.SetLevel(building, level);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.townDonations = gifts.Select(g => new TownDonationEntry { building = building, need = g.need, amount = g.amount }).ToList();
            return data;
        }

        [Test]
        public void WhatWasGivenForTheOldGoodsCountsInFull()
        {
            // The blacksmith's level 5 asked for 1,500 cobalt bars, 1,500 bloodstone bars and 100 void essence.
            var loaded = Load(OldTown("blacksmith", 4, (0, 1_000_000), (1, 1500), (2, 750), (3, 40)));
            Assert.AreEqual(4, loaded.Town.GetLevel("blacksmith"));
            Assert.AreEqual((1_000_000L, 1500L, 500L, 40L), (loaded.Town.Given("blacksmith", 0), loaded.Town.Given("blacksmith", 1), loaded.Town.Given("blacksmith", 2), loaded.Town.Given("blacksmith", 3)));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("counts in full")));

            // Written and read again nothing changes, and nothing is said again.
            var again = Load(loaded.ToSaveData(DateTime.UtcNow));
            Assert.AreEqual((1_000_000L, 1500L, 500L, 40L), (again.Town.Given("blacksmith", 0), again.Town.Given("blacksmith", 1), again.Town.Given("blacksmith", 2), again.Town.Given("blacksmith", 3)));
            Assert.AreEqual(0, again.LoadNotes.Count(n => n.Contains("counts in full")));
        }

        [Test]
        public void WhoHadGivenEveryGoodOnlyPaysTheGoldThatWasMissing()
        {
            foreach (var building in TownCatalog.Buildings)
                foreach (int level in new[] { 4, 5 })
                {
                    var before = TownNeeds.GoodsBefore(building.Id, level);
                    var gifts = before.Select((count, i) => (i + 1, (long)count)).ToArray();
                    var loaded = Load(OldTown(building.Id, level - 1, gifts));
                    var needs = loaded.Town.NextNeeds(building.Id);
                    for (int i = 1; i < needs.Count; i++) Assert.AreEqual(0, loaded.Town.Remaining(building.Id, i), $"{building.Id} {level}: {needs[i].ItemId}");
                    Assert.AreEqual(needs[0].Count, loaded.Town.Remaining(building.Id, 0));
                    loaded.AddTestGold(needs[0].Count);
                    loaded.DonateToTown(building.Id, 0, long.MaxValue);
                    Assert.AreEqual(level, loaded.Town.GetLevel(building.Id));
                }
        }

        [Test]
        public void ABuildingWithoutGiftsStaysEmptyAndEarlyLevelsAreAsTheyWere()
        {
            var empty = Load(OldTown("apothecary", 4, (0, 5000)));
            for (int i = 1; i < 4; i++) Assert.AreEqual(0, empty.Town.Given("apothecary", i));
            Assert.AreEqual(0, empty.LoadNotes.Count(n => n.Contains("counts in full")), "gold is still gold");
            var early = Load(OldTown("blacksmith", 2, (1, 33), (2, 44)));
            Assert.AreEqual((33L, 44L), (early.Town.Given("blacksmith", 1), early.Town.Given("blacksmith", 2)));
        }

        [Test]
        public void SuppliesOfAnOldCampCountForWhatTheBossesAskForNow()
        {
            var data = NewSession().ToSaveData(DateTime.UtcNow);
            var boss = RaidCatalog.Find("nightmaw");
            data.raidStock = new List<RaidStockLine>
            {
                new() { boss = "nightmaw", item = "cooked_swordfish", count = 100 }, new() { boss = "nightmaw", item = "elderwood_logs", count = 1 },
                new() { boss = "nightmaw", item = "aetherite_bar", count = 65 }, new() { boss = "nightmaw", item = "wheat", count = 9 },
                new() { boss = "moonkraken", item = "wheat", count = 9 }, null,
            };
            data.raidGifts = new List<RaidGiftLine> { new() { boss = "nightmaw", item = "cooked_swordfish", name = "Mia", count = 50 } };
            data.raidInUse = new RaidSuppliesInUse { fight = 7, stock = new() { new() { boss = "nightmaw", item = "elderwood_logs", count = 300 } } };
            var raids = Load(data).ToSaveData(DateTime.UtcNow);
            int Stock(string item) => raids.raidStock.Where(l => l.boss == "nightmaw" && l.item == item).Sum(l => l.count);
            Assert.AreEqual(boss.Supplies[1].PerPlayer * 2, Stock("phoenix_supper"));
            Assert.AreEqual(boss.Supplies[3].PerPlayer * 2 + 1, Stock("starsilk_cloth"), "the camp's one log and what was in a raid that was cut short");
            Assert.AreEqual(65, Stock("aetherite_bar"));
            Assert.AreEqual(3, raids.raidStock.Count, "nothing else");
            Assert.AreEqual(("phoenix_supper", boss.Supplies[1].PerPlayer), (raids.raidGifts.Single().item, raids.raidGifts.Single().count));
        }

        // ---- Gear is never given away by mistake ----

        [Test]
        public void TheLastPieceOfASavedGearSetStays()
        {
            var session = NewSession();
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
            session.Inventory.Add("ironwood_bow", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, database.FindItem("ironwood_bow")), session.Combat.LastMessage);
            Assert.IsNotNull(session.GearSets.SaveNew("ranged"));
            session.Town.SetLevel("watchtower", 3);
            session.Inventory.Add("ironwood_bow", 5);
            Assert.AreEqual(5, session.CountToGive("ironwood_bow"), "one is worn, so all in the bank are free");
            session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
            Assert.AreEqual(5, session.CountToGive("ironwood_bow"));
            Assert.AreEqual(5, session.DonateToTown("watchtower", 1, long.MaxValue));
            Assert.AreEqual(1, session.Inventory.Count("ironwood_bow"));
            Assert.AreEqual(0, session.DonateToTown("watchtower", 1, long.MaxValue));
            session.Inventory.Marks.SetLocked("moose_leather_body", true);
            session.Inventory.Add("moose_leather_body", 3);
            Assert.AreEqual(0, session.DonateToTown("watchtower", 2, long.MaxValue), "locked");
        }

        // ---- Arrows ----

        /// <summary>The arrows of an hour of shooting are about a quarter of an hour of work, from the tree and the ore on.</summary>
        [Test]
        public void AnHourOfShootingIsAboutAQuarterOfAnHourOfFletching()
        {
            var seconds = BalanceTests.SecondsPerItem(database);
            const double shotsAnHour = 1266; // measured at level 30
            foreach (var ammo in database.AllItems.Where(i => i.IsAmmo && i.Id != "sunflare_arrows"))
            {
                double minutes = shotsAnHour / CombatManager.ShotsPerAmmo * seconds[ammo.Id] / 60;
                TestContext.WriteLine($"{ammo.Id}: {minutes:0.0} minutes");
                Assert.That(minutes, Is.InRange(5, 17), ammo.Id);
            }
        }

        [Test]
        public void AQuiverSaysHowLongItLastsAndThatTheBowNeedsNone()
        {
            StringAssert.Contains($"{CombatManager.ShotsPerAmmo} shots", Pachari.UI.CombatPanel.AmmoText(database.FindItem("yew_arrows")));
            StringAssert.Contains("without arrows", Pachari.UI.CombatPanel.NoAmmoText);
        }
    }
}
