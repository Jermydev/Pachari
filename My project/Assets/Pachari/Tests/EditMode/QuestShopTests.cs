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
            wood.EditorInit("logs", "Logs", 30);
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
            Assert.AreEqual(5, session.Runner.Tick(5));
            Assert.AreEqual(5, session.Quests.GetProgress(questId).progress);
            Assert.IsTrue(session.Quests.TryClaim(questId));
            Assert.IsFalse(session.Quests.TryClaim(questId), "Rewards cannot be claimed twice");
            Assert.AreEqual(45, session.Gold);

            var restored = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.IsTrue(restored.Quests.GetProgress(questId).claimed);
            Assert.AreEqual(45, restored.Gold);
        }

        [Test]
        public void ShopSellsPerSkillStarterGearAndRequiresLevelTenToEquip()
        {
            var session = GameSession.CreateNew(0, "Shop test", DateTime.UtcNow, database);
            Assert.IsTrue(session.Inventory.Add(wood.Id, 2));
            Assert.IsTrue(session.SellItem(wood.Id, 2, database));
            Assert.AreEqual(60, session.Gold);

            var offer = ShopCatalog.GetOffers(database).Single(o => o.Item.Id == hatchet.Id);
            Assert.AreEqual(42, offer.GoldCost);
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
