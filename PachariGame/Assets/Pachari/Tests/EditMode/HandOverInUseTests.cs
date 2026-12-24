using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>One click never gives away the potions, arrows or bait that the player is using, and automatic selling keeps no more than the quests need.</summary>
    public class HandOverInUseTests
    {
        private const string Healers = "quest.act3.crater-camp", Potion = "medium_health_potion", Curry = "goat_supper";
        private const string Bows = "quest.act2.watch-bows", Arrows = "birch_arrows";

        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Healer", new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(45));
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);
        private QuestPart Part(string id, string target) => Quest(id).Parts.Single(p => p.TargetId == target);

        private void ComeTo(string id)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < Quest(id).Stop).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            Quests.TakeNext();
        }

        private void PutInSlot(string owner, EquipmentSlot slot, string itemId) =>
            Assert.IsTrue(session.Equipment.TryEquip(owner, slot, database.FindItem(itemId), session.Inventory, 99), itemId);

        // ---- One click ----

        [Test]
        public void HandOverLeavesThePotionsOfTheSlotAndGivesTheRest()
        {
            ComeTo(Healers);
            session.Inventory.Add(Potion, 70);
            session.Inventory.Add(Curry, 20);
            PutInSlot("combat", EquipmentSlot.Potion, Potion);
            Assert.IsTrue(Quests.HandOver(Healers));
            Assert.AreEqual((70L, 0L), (session.Inventory.Count(Potion), session.Inventory.Count(Curry)));
            Assert.IsFalse(Quests.HandOver(Healers), "only the potions of the slot are left");
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            Assert.IsTrue(Quests.HandOver(Healers), "out of the slot they are goods like any other");
            Assert.AreEqual(40, session.Inventory.Count(Potion), "the quest needs 30");
        }

        [Test]
        public void AYesGivesThePotionsOfTheSlotAndNoMoreThanWasAsked()
        {
            ComeTo(Healers);
            session.Inventory.Add(Potion, 20);
            session.Inventory.Add(Curry, 20);
            PutInSlot("combat", EquipmentSlot.Potion, Potion);
            var (quest, part) = (Quest(Healers), Part(Healers, Potion));
            Assert.AreEqual((0, 20), (Quests.CanGive(quest, part), Quests.CanGiveInUse(quest, part)));
            session.Inventory.Add(Potion, 100); // brewed while the question stood there
            Assert.IsTrue(Quests.HandOverInUse(Healers, part.Key, 20));
            Assert.AreEqual((100L, 20L), (session.Inventory.Count(Potion), session.Inventory.Count(Curry)), "only what the question named");
            Assert.AreEqual(20, Quests.DoneOf(quest, part));
            Assert.IsTrue(Quests.HandOverInUse(Healers, part.Key, 50));
            Assert.AreEqual((90L, true), (session.Inventory.Count(Potion), session.Equipment.Wears(Potion)), "the quest needs 30");
            Assert.IsFalse(Quests.HandOverInUse(Healers, part.Key, 50));
        }

        [Test]
        public void TheNextStepLeadsToTheBoardWhenOnlyTheSlotHasWhatIsMissing()
        {
            ComeTo(Bows);
            session.Inventory.Add(Arrows, 320);
            session.Inventory.Add("birch_bow", 10);
            session.Inventory.Add("hazel_rod", 6);
            session.Inventory.Add("turkey_leather", 150);
            PutInSlot("ranged", EquipmentSlot.Ammo, Arrows);
            Assert.IsTrue(Quests.HandOver(Bows));
            Assert.IsFalse(Quests.HasGoodsFor(Quest(Bows)), "no number on the Quests button for what is in use");
            StringAssert.Contains("in your slot", NextSteps.Goal(session, database, Quest(Bows))?.text);
            StringAssert.StartsWith("These are the arrows", session.InUseQuestion(Arrows, 300));
        }

        [Test]
        public void HandOverLeavesTheArrowsOfTheSlot()
        {
            ComeTo(Bows);
            session.Inventory.Add(Arrows, 320);
            PutInSlot("ranged", EquipmentSlot.Ammo, Arrows);
            Assert.IsFalse(Quests.HandOver(Bows));
            Assert.AreEqual(320, session.Inventory.Count(Arrows));
        }

        [Test]
        public void AnUpgradeTakesThePotionsOrArrowsOfTheSlotOnlyAfterAYes()
        {
            int tried = 0;
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            session.AddTestGold(1000000000);
            foreach (var upgrade in ToolUpgrades.All(database))
            {
                var cost = upgrade.Materials.FirstOrDefault(c => database.FindItem(c.ItemId) is { } item && (item.IsAmmo || item.HealingAmount > 0));
                if (cost.ItemId == null) continue;
                for (var before = ToolUpgrades.Find(database, upgrade.PreviousId); before != null; before = ToolUpgrades.Find(database, before.PreviousId)) session.Tools.Grant(before, database);
                foreach (var material in upgrade.Materials) session.Inventory.Set(material.ItemId, material.Count + 5);
                Assert.IsTrue(GoldUses.CanBuy(session, upgrade), upgrade.Id);
                Assert.AreEqual(ShopRank.Now, ShopOrder.RankOf(session, upgrade));
                bool ammo = database.FindItem(cost.ItemId).IsAmmo;
                PutInSlot(ammo ? "ranged" : "combat", ammo ? EquipmentSlot.Ammo : EquipmentSlot.Potion, cost.ItemId);
                Assert.IsFalse(GoldUses.CanBuy(session, upgrade), upgrade.Id + ": no green dot for what is in use");
                Assert.AreNotEqual(ShopRank.Now, ShopOrder.RankOf(session, upgrade));
                Assert.IsEmpty(session.MissingFor(upgrade), "but the button is there");
                Assert.IsFalse(session.BuyToolUpgrade(upgrade.Id));
                Assert.AreEqual(cost.Count + 5, session.Inventory.Count(cost.ItemId));
                Assert.IsTrue(session.BuyToolUpgrade(upgrade.Id, alsoInUse: true));
                Assert.AreEqual(5, session.Inventory.Count(cost.ItemId));
                tried++;
            }
            Assert.Greater(tried, 0);
        }

        [Test]
        public void RaidSuppliesTakeThePotionsOfTheSlotOnlyAfterAYes()
        {
            var boss = RaidCatalog.Bosses[0];
            string id = boss.Supplies.First(s => database.FindItem(s.ItemId).HealingAmount > 0 && s.ItemId.EndsWith("_potion")).ItemId;
            session.Inventory.Set(id, 40);
            PutInSlot("combat", EquipmentSlot.Potion, id);
            Assert.IsFalse(session.Raids.Give(boss, id, 30));
            Assert.AreEqual(40, session.Inventory.Count(id));
            Assert.IsTrue(session.Raids.Give(boss, id, 30, alsoInUse: true));
            Assert.AreEqual(10, session.Inventory.Count(id));
        }

        [Test]
        public void ABuildingIsNotMarkedAsPayableWithThePotionsOfTheSlot()
        {
            var (building, _) = TownWants("tiny_health_potion");
            foreach (var need in session.Town.NextNeeds(building)) if (need.IsGold) session.AddTestGold(need.Count); else session.Inventory.Set(need.ItemId, need.Count);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory); // the starter potions are in it
            TownConditionTests.Opened(session);
            Assert.IsTrue(session.CanPayBuilding(building));
            PutInSlot("combat", EquipmentSlot.Potion, "tiny_health_potion");
            Assert.IsFalse(session.CanPayBuilding(building));
        }

        [Test]
        public void ATownGiftLeavesThePotionsOfTheSlot()
        {
            var (building, need) = TownWants("tiny_health_potion");
            TownConditionTests.Opened(session);
            session.Inventory.Set("tiny_health_potion", 25);
            PutInSlot("combat", EquipmentSlot.Potion, "tiny_health_potion");
            Assert.AreEqual(0, session.DonateToTown(building, need, long.MaxValue));
            Assert.AreEqual(25, session.Inventory.Count("tiny_health_potion"));

            Assert.AreEqual("These are the potions you fight with.\nGive 20 of 25?", session.InUseQuestion("tiny_health_potion", 20));
            Assert.AreEqual("5 stay in your slot.", session.InUseRest("tiny_health_potion", 20));
            Assert.AreEqual(20, session.DonateToTown(building, need, 20, alsoInUse: true), "after a yes");
            session.Inventory.Marks.SetLocked("tiny_health_potion", true);
            Assert.AreEqual(0, session.DonateToTown(building, need, 20, alsoInUse: true), "locked is locked");
        }

        private (string building, int need) TownWants(string itemId)
        {
            foreach (var building in TownCatalog.Buildings)
            {
                var needs = session.Town.NextNeeds(building.Id);
                for (int i = 0; i < needs.Count; i++) if (needs[i].ItemId == itemId) return (building.Id, i);
            }
            throw new AssertionException("no building asks for " + itemId);
        }

        // ---- Automatic selling ----

        [Test]
        public void AutomaticSellingKeepsOnlyWhatTheOpenQuestsStillNeed()
        {
            ComeTo(Healers);
            session.Inventory.Marks.SetAutoSell(Curry, true);
            session.Inventory.Add(Curry, 12);
            Assert.AreEqual(12, session.Inventory.Count(Curry), "20 are needed");
            Assert.IsFalse(session.ShouldSellOnArrival(Curry));
            session.Inventory.Add(Curry, 8);
            Assert.IsTrue(session.ShouldSellOnArrival(Curry), "enough lies there");
            session.Inventory.Add(Curry, 5);
            Assert.AreEqual(20, session.Inventory.Count(Curry));
        }

        [Test]
        public void OfABigArrivalOnlyTheMissingOnesAreKept()
        {
            ComeTo(Healers);
            session.Inventory.Marks.SetAutoSell(Curry, true);
            session.Inventory.Add(Curry, 5);
            long gold = session.Gold;
            Assert.IsTrue(session.Inventory.Add(Curry, 100));
            Assert.AreEqual(20, session.Inventory.Count(Curry), "a night's work comes in one piece");
            Assert.AreEqual(gold + session.SellPrice(85, database.FindItem(Curry).BaseValue), session.Gold);
        }

        [Test]
        public void AQuestFromAnEarlierActKeepsNothingBack()
        {
            // An older save: the acts up to the healers' are done but the healers' quest, which came later and holds nothing up.
            var next = Quests.Definitions.First(q => q.ActNumber == Quest(Healers).ActNumber + 1);
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < next.Stop && q.Id != Healers)
                .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), next.Stop);
            Quests.TryAccept(Healers);
            Assert.IsTrue(Quests.IsLeftBehind(Quest(Healers)) && Quests.Wants(Curry), "it still runs");
            session.Inventory.Marks.SetAutoSell(Curry, true);
            Assert.IsTrue(session.ShouldSellOnArrival(Curry));
        }
    }
}
