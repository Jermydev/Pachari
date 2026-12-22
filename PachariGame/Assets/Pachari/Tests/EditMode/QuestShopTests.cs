using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pachari.Tests
{
    public class QuestShopTests
    {
        private SkillDatabase database;
        private SkillDefinition woodcutting;
        private SkillAction chop;
        private ItemDefinition wood, hatchet;

        [SetUp]
        public void SetUp()
        {
            wood = ScriptableObject.CreateInstance<ItemDefinition>();
            wood.EditorInit("pine_logs", "Logs", 30);
            hatchet = ScriptableObject.CreateInstance<ItemDefinition>();
            hatchet.EditorInitEquipment("woodcutting_tool_kit", "Sap Hatchet", 14, "woodcutting", EquipmentSlot.Tool, 4, 3, 0);
            woodcutting = ScriptableObject.CreateInstance<SkillDefinition>();
            woodcutting.EditorInit("woodcutting", "Woodcutting", SkillGroup.Gathering, "");
            woodcutting.EditorSetEquipment(new[] { hatchet });
            chop = ScriptableObject.CreateInstance<SkillAction>();
            chop.EditorInit("woodcutting.logs", "Chop logs", woodcutting, 1, 1f, 1, wood);
            woodcutting.EditorSetActions(new[] { chop });
            database = ScriptableObject.CreateInstance<SkillDatabase>();
            database.EditorSetSkills(new[] { woodcutting });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in new Object[] { database, chop, woodcutting, hatchet, wood })
                Object.DestroyImmediate(asset);
        }

        [Test]
        public void StarterQuestTracksActionsPaysOnceAndPersists()
        {
            var session = GameSession.CreateNew(0, "Quest test", DateTime.UtcNow, database);
            const string questId = "quest.woodcutting.first-chips";
            Assert.IsTrue(session.Quests.TryAccept(questId));
            Assert.IsFalse(session.Quests.TryAccept(questId), "An accepted quest cannot be accepted twice");
            Assert.IsTrue(session.Runner.TryStart(chop));
            Assert.AreEqual(20, session.Runner.Tick(20));
            Assert.IsTrue(session.Quests.HandOver(questId));
            Assert.AreEqual(20, session.Quests.GetProgress(questId).progress);
            Assert.IsTrue(session.Quests.GetActiveOrAvailable().Any(q => q.Id == questId),
                "A reward-ready quest stays in Active until its reward is claimed");
            Assert.IsTrue(session.Quests.GetReadyToClaim().Any(q => q.Id == questId));
            Assert.IsFalse(session.Quests.GetCompleted().Any(q => q.Id == questId),
                "Completed is reserved for quests whose rewards have been claimed");
            Assert.IsTrue(session.Quests.TryClaim(questId));
            Assert.IsFalse(session.Quests.GetActiveOrAvailable().Any(q => q.Id == questId));
            Assert.IsTrue(session.Quests.GetCompleted().Any(q => q.Id == questId));
            Assert.IsFalse(session.Quests.TryClaim(questId), "Rewards cannot be claimed twice");
            Assert.AreEqual(220, session.Gold, "gold, not more of the logs the quest asked for");
            Assert.AreEqual(0, session.Inventory.Count(wood.Id), "The logs went into the fence");

            var restored = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.IsTrue(restored.Quests.GetProgress(questId).claimed);
            Assert.AreEqual(220, restored.Gold);
        }

        [Test]
        public void QuestChainUnlocksInOrderAndActTwoWaitsForFinaleClaim()
        {
            var session = GameSession.CreateNew(0, "Quest chain test", DateTime.UtcNow, database);
            const string first = "quest.woodcutting.first-chips";
            const string second = "quest.mining.first-vein";
            const string actTwo = "quest.act2.deep-veins";

            Assert.IsTrue(session.Quests.TryAccept(first));
            Assert.IsFalse(session.Quests.TryAccept(second), "The next chain step stays sealed until its prerequisite is claimed");
            Assert.IsFalse(session.Quests.TryAccept(actTwo), "Act 2 stays sealed while Act 1 is in progress");

            Assert.IsTrue(session.Runner.TryStart(chop));
            Assert.AreEqual(20, session.Runner.Tick(20));
            Assert.IsTrue(session.Quests.HandOver(first));
            Assert.IsTrue(session.Quests.GetReadyToClaim().Any(q => q.Id == first));
            Assert.IsTrue(session.Quests.GetActiveOrAvailable().Any(q => q.Id == first));
            Assert.IsFalse(session.Quests.GetCompleted().Any(q => q.Id == first));
            Assert.IsTrue(session.Quests.TryClaim(first));
            Assert.IsTrue(session.Quests.GetCompleted().Any(q => q.Id == first));
            Assert.IsTrue(session.Quests.GetActiveOrAvailable().Any(q => q.Id == second));
            Assert.IsTrue(session.Quests.GetProgress(second).accepted, "it began by itself");
            Assert.AreEqual(1, session.Quests.CurrentActNumber);
        }

        [Test]
        public void PreviouslyClaimedQuestStaysInCompletedAfterItsGoalChanges()
        {
            var session = GameSession.CreateNew(0, "Legacy quest test", DateTime.UtcNow, database);
            var legacyEntry = new QuestProgressEntry
            {
                id = "quest.woodcutting.first-chips",
                progress = 5,
                accepted = true,
                claimed = true
            };
            session.Quests.Restore(new[] { legacyEntry });

            Assert.IsTrue(session.Quests.GetCompleted().Any(q => q.Id == legacyEntry.id),
                "A claimed reward is the completion record even when a newer version raised the target");
            Assert.IsFalse(session.Quests.GetActiveOrAvailable().Any(q => q.Id == legacyEntry.id));
        }

        [Test]
        public void ShopSellsPerSkillStarterGearAndRequiresLevelTenToEquip()
        {
            var session = GameSession.CreateNew(0, "Shop test", DateTime.UtcNow, database);
            Assert.IsTrue(session.Inventory.Add(wood.Id, 2));
            Assert.IsTrue(session.SellItem(wood.Id, 2, database));
            Assert.AreEqual(60, session.Gold);

            var offer = ShopCatalog.GetOffers(database).Single(o => o.Item.Id == hatchet.Id);
            Assert.AreEqual(2_000, offer.GoldCost);
            Assert.IsFalse(session.BuyShopOffer(hatchet.Id, 1, database), "60 gold are not enough");
            session.AddTestGold(1_958);
            Assert.IsTrue(session.BuyShopOffer(hatchet.Id, 1, database));
            Assert.AreEqual(18, session.Gold);
            Assert.AreEqual(1, session.Inventory.Count(hatchet.Id));
            Assert.IsFalse(session.Equipment.TryEquip("woodcutting", EquipmentSlot.Tool, hatchet, session.Inventory),
                "Callers that omit a skill level still use the safe level-one default");
            Assert.IsFalse(session.Equipment.TryEquip("woodcutting", EquipmentSlot.Tool, hatchet, session.Inventory, 9));
            Assert.AreEqual(1, session.Inventory.Count(hatchet.Id), "A failed equip does not consume the item");

            session.Skills.SetXp("woodcutting", XpTable.XpForLevel(10));
            Assert.IsTrue(session.Equipment.TryEquip("woodcutting", EquipmentSlot.Tool, hatchet, session.Inventory,
                session.Skills.GetLevel("woodcutting")));
            Assert.AreEqual(hatchet.Id, session.Equipment.GetItemId("woodcutting", EquipmentSlot.Tool));
            Assert.IsFalse(session.BuyShopOffer(hatchet.Id, 1, database), "Equipped starter gear cannot be bought twice");
        }

        [Test]
        public void OldSaveReturnsNewlyLockedStarterGearToTheBank()
        {
            var oldSave = new SaveData
            {
                profileName = "Old save",
                createdUtcTicks = DateTime.UtcNow.Ticks,
                equipment = { new EquipmentEntry { skillId = "woodcutting", slot = EquipmentSlot.Tool, itemId = hatchet.Id } }
            };
            var session = GameSession.FromSave(0, oldSave, database);
            Assert.IsNull(session.Equipment.GetItemId("woodcutting", EquipmentSlot.Tool));
            Assert.AreEqual(1, session.Inventory.Count(hatchet.Id));
        }
    }
}
