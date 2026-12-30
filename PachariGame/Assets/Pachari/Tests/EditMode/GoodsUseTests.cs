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
            if (BrewCatalog.Of(item.Id) is { } brew) uses.Add($"Drunk: {brew.Does}");
            if (item.IsChest) uses.Add("Opened");
            foreach (var action in database.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a != null && a.Ingredients.Any(i => i.Accepts(item))))
                uses.Add($"Recipe: {action.DisplayName} ({action.Skill.DisplayName} {action.RequiredLevel})");
            foreach (var crop in database.Skills.SelectMany(s => s.Crops).Where(c => c != null && c.SeedItem == item)) uses.Add($"Planted: {crop.DisplayName}");
            foreach (var (quest, _) in QuestJournal.QuestsThatWant(item.Id)) uses.Add($"Quest: {quest.Title}");
            return uses;
        }

        [Test]
        public void NothingFromLevelSeventyUpCanOnlyBeSold()
        {
            var idle = Levels().Where(l => l.Value.level >= Late).Select(l => database.FindItem(l.Key)).Where(i => UsesOf(i).Count == 0).Select(i => i.Id).ToList();
            // The tentacle was always a catch to sell. It counts here since the deep Open Sea opens at 72 instead of 68. As soon as it has a use this fails, and it comes off.
            CollectionAssert.AreEqual(new[] { "kraken_tentacle" }, idle, "give the others a use in the town, an upgrade, a raid or a recipe: " + string.Join(", ", idle));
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
                Assert.GreaterOrEqual(asked.Select(a => a.place).Distinct().Count(), skill.Id == "runecarving" ? 1 : 2, text); // runes are used up in every fight of a Mage anyway
            }
        }

        [Test]
        public void TheTownTheUpgradesAndTheRaidsAskForNothingAboveTheirLevel()
        {
            var levels = Levels();
            int LevelOf(string item) => levels.TryGetValue(item, out var known) ? known.level : 1; // loot
            foreach (var building in TownCatalog.Buildings)
                for (int level = 4; level <= TownCatalog.MaxLevel; level++)
                {
                    var goods = TownNeeds.For(building.Id, level).Where(n => !n.IsGold).ToList();
                    foreach (var need in goods) Assert.LessOrEqual(LevelOf(need.ItemId), level == 4 ? 81 : 95, $"{building.Id} {level}: {need.ItemId}");
                    Assert.GreaterOrEqual(goods.Max(n => LevelOf(n.ItemId)), level == 4 ? 70 : 80, $"{building.Id} {level}");
                }
            foreach (var upgrade in ToolUpgrades.All(database).Where(u => u.Materials.Count > 0))
                foreach (var cost in upgrade.Materials)
                    Assert.LessOrEqual(LevelOf(cost.ItemId), upgrade.RequiredLevel + (levels.TryGetValue(cost.ItemId, out var made) && made.skill != upgrade.SkillId ? 1 : 0), $"{upgrade.Id}: {cost.ItemId}"); // a bow opens one level after its staff
            foreach (var boss in RaidCatalog.Bosses)
                foreach (var supply in boss.Supplies) Assert.LessOrEqual(LevelOf(supply.ItemId), boss.Level + 2, $"{boss.Id}: {supply.ItemId}"); // the arrows of a wood open two levels after its staff
        }

        /// <summary>The work in it, from nothing and without gear (a crop, a fish or a piece of loot counts as ten seconds).</summary>
        [Test]
        public void TheGoodsOfAnUpgradeAreHoursOfWorkAndNotDays()
        {
            var effort = new ItemEffort(database);
            double Hours(string item, long count) => effort.SecondsFor(item) * count / 3600;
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
            TownConditionTests.Opened(session);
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
            var needs = TownNeeds.For("blacksmith", 5);
            Assert.AreEqual((1_000_000L, needs[1].Count, needs[2].Count / 2, 40L), (loaded.Town.Given("blacksmith", 0), loaded.Town.Given("blacksmith", 1), loaded.Town.Given("blacksmith", 2), loaded.Town.Given("blacksmith", 3)));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("counts in full")));

            // Written and read again nothing changes, and nothing is said again.
            var again = Load(loaded.ToSaveData(DateTime.UtcNow));
            Assert.AreEqual((1_000_000L, needs[1].Count, needs[2].Count / 2, 40L), (again.Town.Given("blacksmith", 0), again.Town.Given("blacksmith", 1), again.Town.Given("blacksmith", 2), again.Town.Given("blacksmith", 3)));
            Assert.AreEqual(0, again.LoadNotes.Count(n => n.Contains("counts in full")));
        }

        [Test]
        public void WhoHadGivenEveryGoodOnlyPaysTheGoldThatWasMissing()
        {
            foreach (var building in TownCatalog.Buildings)
                foreach (int level in new[] { 2, 3, 4, 5 })
                {
                    var before = TownNeeds.GoodsBefore(building.Id, level);
                    var gifts = before.Select((count, i) => (i + 1, (long)count)).ToArray();
                    var loaded = Load(OldTown(building.Id, level - 1, gifts));
                    var needs = loaded.Town.NextNeeds(building.Id);
                    for (int i = 1; i < needs.Count; i++) Assert.AreEqual(0, loaded.Town.Remaining(building.Id, i), $"{building.Id} {level}: {needs[i].ItemId}");
                    Assert.AreEqual(needs[0].Count, loaded.Town.Remaining(building.Id, 0));
                    loaded.AddTestGold(needs[0].Count);
                    TownConditionTests.Opened(loaded, wholeStory: true, hall: building.Id == TownConditions.Hall ? level - 1 : level);
                    loaded.DonateToTown(building.Id, 0, long.MaxValue);
                    Assert.AreEqual(level, loaded.Town.GetLevel(building.Id));
                }
        }

        [Test]
        public void ABuildingWithoutGiftsStaysEmptyAndEarlyLevelsKeepTheirPart()
        {
            var empty = Load(OldTown("apothecary", 4, (0, 5000)));
            for (int i = 1; i < 4; i++) Assert.AreEqual(0, empty.Town.Given("apothecary", i));
            Assert.AreEqual(0, empty.LoadNotes.Count(n => n.Contains("counts in full")), "gold is still gold");
            // Level 3 asked for 60 steel and 120 silver bars.
            var early = Load(OldTown("blacksmith", 2, (1, 30), (2, 120)));
            var now = TownNeeds.For("blacksmith", 3);
            Assert.AreEqual((now[1].Count / 2, now[2].Count), (early.Town.Given("blacksmith", 1), early.Town.Given("blacksmith", 2)));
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
            TownConditionTests.Opened(session);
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

        // ---- Crafted work sets ----

        /// <summary>A whole crafted set in the bank beats the best loose finds of its rarity, though no single piece of it does.</summary>
        [Test]
        public void PutOnAllBetterGearPicksTheWholeCraftedSet()
        {
            foreach (var set in SkillSets.All.Where(s => s.IsCrafted))
            {
                var skill = database.Get(set.SkillId);
                var pieces = database.AllItems.Where(i => i.GearSetId == set.Id).ToList();
                var session = NewSession();
                session.Skills.SetXp(skill.Id, XpTable.XpForLevel(50));
                foreach (var item in database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill.Id && !i.IsBait && i.ToolTier == 0 && i.GearRarity == GearRarity.Uncommon))
                    session.Inventory.Add(item.Id, 1);

                foreach (var swap in BetterGear.For(session, database, skill)) StringAssert.Contains("6 of 6", swap.Set, swap.New.Id);

                // One piece after the other, as the "Put it on" button does it: the advice never turns around.
                int steps = 0;
                while (SkillGear.Better(session, database, skill).FirstOrDefault() is { item: { } next } swap)
                {
                    Assert.Less(steps++, 10, set.Name + ": the advice goes in circles");
                    Assert.IsTrue(session.Equipment.TryEquip(skill.Id, swap.slot, next, session.Inventory, 50), next.Id);
                }
                Assert.AreEqual(pieces.Count, set.CountWorn(session.Equipment, database), set.Name);
                Assert.IsEmpty(BetterGear.For(session, database, skill), set.Name);
            }
        }

        /// <summary>
        /// "Put it on" puts on one piece, and then the box names the next one. A set that lost a piece to a better tool and got it back for its
        /// bonus went on like that without end. Now the advice only comes to an end at the outfit that was the best one from the start.
        /// </summary>
        [Test]
        public void OnePieceAtATimeLeadsToTheBestOutfit()
        {
            void PutOn(GameSession session, SkillDefinition skill, string at)
            {
                var best = SkillGear.BestOutfit(session, database, skill);
                int steps = 0;
                while (SkillGear.Better(session, database, skill).FirstOrDefault() is { item: { } next } swap)
                {
                    Assert.Less(steps++, SkillGear.Slots.Length, $"{at}: the advice goes in circles, now with {next.DisplayName}");
                    Assert.IsTrue(session.Equipment.TryEquip(skill.Id, swap.slot, next, session.Inventory, 99), $"{at}: {next.Id}");
                }
                CollectionAssert.AreEqual(best.Select(p => p?.Id), SkillGear.Slots.Select(s => database.FindItem(session.Equipment.GetItemId(skill.Id, s))?.Id), at);
            }

            var alchemy = NewSession();
            alchemy.Skills.SetXp("alchemy", XpTable.XpForLevel(50));
            foreach (string id in new[] { "bubbling_flask_stirrer", "bubbling_flask_coat", "bubbling_flask_shoes", "pointed_scholar_hat", "leggings_of_shifting_mist" })
            {
                alchemy.Inventory.Add(id, 1);
                Assert.IsTrue(alchemy.Equipment.TryEquip("alchemy", database.FindItem(id).EquipmentSlot, database.FindItem(id), alchemy.Inventory, 50), id);
            }
            foreach (string id in new[] { "chipped_mortar", "bubbling_flask_goggles", "bottled_lightning" }) alchemy.Inventory.Add(id, 1);
            PutOn(alchemy, database.Get("alchemy"), "three pieces of a set");

            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                var gear = database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill.Id && !i.IsBait).ToList();
                for (int seed = 0; seed < 60; seed++)
                {
                    var dice = new Random(seed);
                    var session = NewSession();
                    session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
                    for (int i = 0; i < 30; i++) session.Inventory.Add(gear[dice.Next(gear.Count)].Id, 1);
                    PutOn(session, skill, $"{skill.Id}, bank {seed}");
                }
            }
        }

        [Test]
        public void ASetNeverTakesARarerPieceOff()
        {
            var skill = database.Get("smithing");
            var session = NewSession();
            session.Inventory.Add("salamander_gauntlets", 1);
            Assert.IsTrue(session.Equipment.TryEquip(skill.Id, EquipmentSlot.Accessory, database.FindItem("salamander_gauntlets"), session.Inventory, 1));
            foreach (var piece in database.AllItems.Where(i => i.GearSetId == "smithing.crafted")) session.Inventory.Add(piece.Id, 1);
            Assert.IsFalse(BetterGear.For(session, database, skill).Any(s => s.Slot == EquipmentSlot.Accessory));
        }

        // ---- Arrows ----

        /// <summary>The arrows of an hour of shooting are about five minutes of work, from the tree and the ore on: every archer needs them.</summary>
        [Test]
        public void AnHourOfShootingIsAboutFiveMinutesOfFletching()
        {
            var seconds = BalanceTests.SecondsPerItem(database);
            const double shotsAnHour = 1266; // measured at level 30
            foreach (var ammo in database.AllItems.Where(i => i.IsAmmo && !i.IsRune && i.Id != "sunflare_arrows"))
            {
                double minutes = shotsAnHour * seconds[ammo.Id] / 60;
                TestContext.WriteLine($"{ammo.Id}: {minutes:0.0} minutes");
                Assert.That(minutes, Is.InRange(2.5, 8.5), ammo.Id);
            }
        }

        [Test]
        public void AQuiverSaysThatEveryShotTakesOneAndWhatABowDoesWithoutAny()
        {
            StringAssert.Contains("every shot takes one", AmmoWords.Effect(database.FindItem("yew_arrows")));
            StringAssert.Contains("Normal damage", AmmoWords.Effect(database.FindItem("wood_arrow")));
            StringAssert.Contains("Makeshift Arrows do half the damage", GameSession.CreateNew(-1, "Archer", DateTime.UtcNow, database).Combat.NoAmmoText("ranged"));
            StringAssert.Contains("% damage", Pachari.UI.GearLook.Difference(null, database.FindItem("yew_arrows")));
        }
    }
}
