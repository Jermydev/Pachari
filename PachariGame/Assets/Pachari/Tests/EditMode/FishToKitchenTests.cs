using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>From the water to the kitchen: the spot for a fish, the rod for it, bait, and what the cook is told.</summary>
    public class FishToKitchenTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Cook", new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private SkillAction Action(string id) => database.FindAction(id);
        private IEnumerable<SkillAction> Spots => database.Get("fishing").Actions.Where(a => a != null && a.CatchesFromTool);

        private void Hold(string rod)
        {
            session.Inventory.Add(rod, 1);
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem(rod), session.Inventory, 99), rod);
        }

        // ---- Where to fish ----

        [Test]
        public void FineFishLeadsToASpotThatCanBeFishedNow([Values(true, false)] bool inHand)
        {
            Level("fishing", 50); Level("cooking", 42);
            if (inHand) Hold("maple_rod"); else session.Inventory.Add("maple_rod", 1);
            var (need, place) = MainScreenController.NextMissing(session, database, Action("cooking.fillet_fine"));
            Assert.AreEqual((2, true), (need.fishTier, place.Open));
            var spot = Action(place.Link.Id);
            Assert.AreEqual(SearchGroup.Recipes, place.Link.Group, "the very spot opens");
            Assert.LessOrEqual(spot.RequiredToolTier, database.FindItem("maple_rod").ToolTier, $"{spot.DisplayName}: with the rod the player has");
            Assert.IsTrue(spot.CatchTableFor(database.FindItem("maple_rod").ToolTier).Any(c => need.Accepts(c.item)), $"{spot.DisplayName} gives fine fish");
            Assert.AreEqual($"You need fine fish first: {place.Text}.", MainScreenController.MissingText(need, place, false));
            StringAssert.StartsWith("You need more fine fish first: ", MainScreenController.MissingText(need, place, true));
        }

        [Test]
        public void AFishOnlyDeepWaterHasNamesTheRodAsLongAsItIsMissing()
        {
            Level("fishing", 50);
            Hold("maple_rod");
            var place = ItemPlaces.Find(session, database, "raw_cod");
            Assert.IsTrue(Action(place.Link.Id).IsDeepSpot);
            StringAssert.EndsWith(", with a Briar Rod", place.Text);
            Hold("briar_rod");
            StringAssert.DoesNotContain("with a", ItemPlaces.Find(session, database, "raw_cod").Text);
            Level("fishing", 1);
            Assert.IsFalse(ItemPlaces.Find(session, database, "raw_cod").Open);
        }

        [Test]
        public void EveryFishIsFoundWhereTheRodInTheHandCatchesIt()
        {
            foreach (var rod in database.EquipmentFor("fishing").Where(i => i.IsFishingRod && !i.Id.EndsWith("_kit")).ToList())
            {
                Level("fishing", rod.RequiredSkillLevel);
                Hold(rod.Id);
                foreach (var fish in Spots.Where(s => s.IsUnlocked(session.Skills) && s.RequiredToolTier <= rod.ToolTier).SelectMany(s => s.CatchTableFor(rod.ToolTier)).Where(c => !c.junk && !c.rare).Select(c => c.item).Distinct())
                {
                    var spot = Action(ItemPlaces.Find(session, database, fish.Id).Link.Id);
                    Assert.IsTrue(spot.RequiredToolTier <= rod.ToolTier && spot.CatchTableFor(rod.ToolTier).Any(c => c.item == fish), $"{fish.Id} with {rod.Id}: {spot.DisplayName}");
                }
            }
        }

        /// <summary>A better rod leaves small fish alone, but never one that somebody asks for: a recipe, a quest, a building or a raid.</summary>
        [Test]
        public void EveryFishSomebodyAsksForBitesWithTheBestRodToo()
        {
            var asked = new Dictionary<string, string>();
            foreach (var recipe in database.Skills.SelectMany(s => s.Actions).Where(a => a != null))
                foreach (var need in recipe.Ingredients.Where(i => i.item != null && !i.IsAnyFish)) asked[need.item.Id] = recipe.DisplayName;
            foreach (var quest in session.Quests.Definitions)
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) asked[part.TargetId] = quest.Title;
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    foreach (var need in TownNeeds.For(building.Id, level).Where(n => !n.IsGold)) asked[need.ItemId] = $"{building.Name} {level}";
            foreach (var supply in RaidCatalog.Bosses.SelectMany(b => b.Supplies)) asked[supply.ItemId] = "a raid";
            foreach (var cost in ToolUpgrades.All(database).SelectMany(u => u.Materials)) asked[cost.ItemId] = "an upgrade";

            var fish = Spots.SelectMany(s => s.RodTables).SelectMany(t => t.catches).Where(c => !c.junk && !c.rare).Select(c => c.item.Id).ToHashSet();
            Assert.IsTrue(asked.ContainsKey("raw_salmon") && asked.ContainsKey("raw_pike") && fish.Count > 60);
            var missing = new List<string>();
            foreach (var rod in database.EquipmentFor("fishing").Where(i => i.IsFishingRod && !i.Id.EndsWith("_kit")))
                foreach (string id in fish.Where(asked.ContainsKey))
                {
                    int first = Spots.SelectMany(s => s.RodTables).Where(t => t.catches.Any(c => c.item.Id == id)).Min(t => t.rodTier);
                    if (rod.ToolTier < first) continue;
                    double share = Spots.Where(s => s.RequiredToolTier <= rod.ToolTier).Max(s => { var table = s.CatchTableFor(rod.ToolTier); return table.Where(c => c.item.Id == id).Sum(c => c.weight) / table.Sum(c => c.weight); });
                    if (share < .08) missing.Add($"{id} ({asked[id]}) with the {rod.DisplayName}: {share:P1}");
                }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }

        // ---- What the recipe pages say ----

        [Test]
        public void AMaterialOfALaterLevelLeadsToItsSkill()
        {
            var first = database.Get("weaving").Actions.Where(a => a != null).OrderBy(a => a.RequiredLevel).First();
            var (need, place) = MainScreenController.NextMissing(session, database, first);
            Assert.AreEqual((false, SearchGroup.Skills, "herbalism"), (place.Open, place.Link.Group, place.Link.Id));
            Assert.AreEqual($"You need more {need.item.DisplayName} first: {place.Text}.", MainScreenController.MissingText(need, place, false));
            Level("herbalism", 10);
            Assert.IsTrue(MainScreenController.NextMissing(session, database, first).place.Open, "then the button gets it");
        }

        [Test]
        public void EnoughFineFishIsPlainEnglish()
        {
            Level("cooking", 42);
            session.Inventory.Add("raw_sardine", 100);
            StringAssert.StartsWith("Enough fine fish for ", WillLast.Line(session.Runner, Action("cooking.fillet_fine")));
        }

        [Test]
        public void AFilletSaysWhatItIsFor()
        {
            Assert.AreEqual("Used in: Herbed Fillet Parcel", ItemRoutes.UsedInLine(database, database.FindItem("common_fillet")));
            Assert.AreEqual("", ItemRoutes.UsedInLine(database, database.FindItem("herbed_fillet_parcel")));
            StringAssert.Contains(" more", ItemRoutes.UsedInLine(database, database.FindItem("copper_bar")));
        }

        // ---- Rods, chum and bait ----

        [Test]
        public void TheSecondRodCanBeMadeWhenItIsDue()
        {
            var rod = database.FindItem("willow_rod");
            foreach (var part in database.Get("woodworking").Actions.Single(a => a?.Item == rod).Ingredients)
                Assert.LessOrEqual(database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item == part.item).Min(a => a.RequiredLevel), rod.RequiredSkillLevel, part.item.Id);
        }

        [Test]
        public void ChumNeedsOnlyFishThatCanBeCaughtByItsLevel()
        {
            foreach (var chum in database.Get("cooking").Actions.Where(a => a != null && a.Id.StartsWith("cooking.chum.")))
            {
                int tier = database.EquipmentFor("fishing").Where(i => i.IsFishingRod && i.RequiredSkillLevel <= chum.RequiredLevel).Max(i => i.ToolTier);
                var caught = Spots.Where(s => s.RequiredLevel <= chum.RequiredLevel && s.RequiredToolTier <= tier)
                    .SelectMany(s => Enumerable.Range(s.RequiredToolTier, tier - s.RequiredToolTier + 1).SelectMany(s.CatchTableFor)).Select(c => c.item).ToHashSet();
                foreach (var fish in chum.Ingredients) Assert.IsTrue(caught.Contains(fish.item), $"{chum.DisplayName} (level {chum.RequiredLevel}): {fish.item.DisplayName}");
            }
        }

        [Test]
        public void EachBaitIsAStepUpInItsOwnWaters()
        {
            var baits = database.EquipmentFor("fishing").Where(i => i.IsBait).OrderBy(i => i.RequiredSkillLevel).ToList();
            Assert.AreEqual(6, baits.Count);
            var rods = database.EquipmentFor("fishing").Where(i => i.IsFishingRod && !i.Id.EndsWith("_kit")).ToList();
            var chum = database.FindItem("chum_bait");
            Assert.AreEqual((25, 0, 0, 0), (chum.BaitBitePercent, chum.BaitBigFishPercent, chum.BaitRarePercent, chum.BaitJunkPercent));
            for (int i = 1; i < baits.Count; i++)
            {
                int from = baits[i].RequiredSkillLevel, to = i + 1 < baits.Count ? baits[i + 1].RequiredSkillLevel : 100;
                var held = rods.Where(r => r.RequiredSkillLevel >= from && r.RequiredSkillLevel < to).ToList();
                Assert.IsNotEmpty(held);
                foreach (var rod in held)
                    foreach (var spot in Spots.Where(s => s.RequiredToolTier == rod.ToolTier))
                    {
                        var (xp, gold) = AnHour(spot, rod, baits[i]);
                        var (xpBefore, goldBefore) = AnHour(spot, rod, baits[i - 1]);
                        Assert.That(xp / xpBefore, Is.InRange(1.02, i == 1 ? 1.4 : 1.12), $"XP, {baits[i].Id} at {spot.DisplayName}");
                        Assert.That(gold / goldBefore, Is.InRange(1.02, i == 1 ? 1.5 : 1.15), $"gold, {baits[i].Id} at {spot.DisplayName}");
                    }
            }
        }

        // Without other bonuses.
        private static (double xp, double gold) AnHour(SkillAction spot, ItemDefinition rod, ItemDefinition bait)
        {
            var table = spot.CatchTableFor(rod.ToolTier);
            double casts = 3600 / CatchOdds.BiteSeconds(rod, bait, spot.Duration), worth = 0;
            for (int i = 0; i < table.Count; i++) worth += CatchOdds.Percent(table, i, bait) / 100 * table[i].item.BaseValue;
            return (casts * CatchOdds.ExpectedXp(table, bait), casts * worth);
        }

        // ---- A full bank ----

        [Test]
        public void WhatWaitsForASlotIsNamedUntilItComes()
        {
            Assert.AreEqual("", WaitingGoods.Text(session, database));
            var filler = database.AllItems.Where(i => !i.IsEquipment && i.Id != "duskwyrm_shard").Select(i => i.Id).ToList();
            foreach (string id in filler) if (!session.Inventory.IsFull) session.Inventory.Add(id, 1);
            Assert.IsTrue(session.Inventory.IsFull);
            var shard = RaidCatalog.Bosses.Select(b => database.FindItem(b.ShardId)).First(i => i != null && session.Inventory.Count(i.Id) == 0);
            session.Combat.RestoreLoot(shard, 2);
            Assert.AreEqual($"Waiting for a free bank slot: 2 × {shard.DisplayName}", WaitingGoods.Text(session, database));
            var piece = database.AllItems.First(i => i.GearRarity == GearRarity.Legendary);
            session.GiveFoundGear(piece);
            Assert.AreEqual($"Waiting for a free bank slot: {piece.DisplayName}, 2 × {shard.DisplayName}", WaitingGoods.Text(session, database), "the best first");
            Assert.AreEqual($"Waiting for a free bank slot: 2 × {shard.DisplayName}", WaitingGoods.Text(session, database, i => i == shard), "a raid speaks of its own reward");
            foreach (var other in database.AllItems.Where(i => i.GearRarity == GearRarity.Rare).Take(3)) session.GiveFoundGear(other);
            StringAssert.EndsWith(" and 2 more", WaitingGoods.Text(session, database));
            foreach (string id in filler) session.Inventory.Set(id, 0);
            session.Trade.Deliver();
            session.Combat.Tick(1);
            Assert.AreEqual(1, session.Inventory.Count(piece.Id));
            StringAssert.DoesNotContain(piece.DisplayName, WaitingGoods.Text(session, database));
        }
    }
}
