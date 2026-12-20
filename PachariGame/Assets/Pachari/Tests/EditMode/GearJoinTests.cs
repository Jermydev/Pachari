using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Special gear in the helpers: which piece is called better, and where every piece says it comes from.</summary>
    public class GearJoinTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Gear", DateTime.UtcNow, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
        }

        private void Wear(string skillId, ItemDefinition item)
        {
            session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip(skillId, item.EquipmentSlot, item, session.Inventory, 99), item.Id);
        }

        [Test]
        public void APieceThatWouldBreakABetterSetIsNotCalledBetter()
        {
            int kept = 0;
            foreach (var set in SkillSets.All.Where(s => !s.IsLegendary))
            {
                SetUp();
                var skill = database.Get(set.SkillId);
                var pieces = database.AllItems.Where(i => i.GearSetId == set.Id).OrderBy(i => i.Id).Take(SkillSet.FirstStep).ToList();
                foreach (var piece in pieces) Wear(skill.Id, piece);
                Assert.AreEqual(SkillSet.FirstStep, set.CountWorn(session.Equipment, database), set.Name);
                foreach (var worn in pieces)
                    foreach (var other in database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill.Id && i.GearSetId != set.Id && i.EquipmentSlot == worn.EquipmentSlot && i.GearRarity >= worn.GearRarity && i.ToolTier >= worn.ToolTier))
                    {
                        session.Inventory.Set(other.Id, 1);
                        bool called = SkillGear.Better(session, database, skill).Any(b => b.item == other);
                        double change = SkillGear.Change(session, database, skill.Id, worn.EquipmentSlot, other);
                        Assert.AreEqual(change > .001, called, $"{other.DisplayName} instead of {worn.DisplayName}: {change:0.00}");
                        if (!called && SkillGear.Worth(other) > SkillGear.Worth(worn)) kept++;
                        session.Inventory.Set(other.Id, 0);
                    }
            }
            Assert.Greater(kept, 0, "there are pieces that are only worse because of the set");
        }

        [Test]
        public void TheThirdPieceOfASetCountsWithItsBonus()
        {
            var set = SkillSets.All.First(s => !s.IsLegendary);
            var pieces = database.AllItems.Where(i => i.GearSetId == set.Id).OrderBy(i => i.Id).ToList();
            Wear(set.SkillId, pieces[0]);
            double before = SkillGear.Change(session, database, set.SkillId, pieces[2].EquipmentSlot, pieces[2]);
            Wear(set.SkillId, pieces[1]);
            Assert.Greater(SkillGear.Change(session, database, set.SkillId, pieces[2].EquipmentSlot, pieces[2]), before + 1);
        }

        [Test]
        public void TackleIsFoundForFishingOnly()
        {
            var tackle = database.AllItems.First(i => i.IsEquipment && i.EquipmentSlot == EquipmentSlot.Tackle && i.GearRarity == GearRarity.Uncommon);
            session.Inventory.Set(tackle.Id, 1);
            Assert.IsTrue(SkillGear.Better(session, database, database.Get("fishing")).Any(b => b.slot == EquipmentSlot.Tackle && b.item == tackle));
            Assert.IsFalse(SkillGear.Better(session, database, database.Get("mining")).Any());
        }

        [Test]
        public void TheWelcomeWindowTakesTheRareFindsAndLeavesTheLegendaryOnes()
        {
            var rare = database.AllItems.First(i => i.GearRarity == GearRarity.Rare);
            var legendary = database.AllItems.First(i => i.GearRarity == GearRarity.Legendary);
            for (int i = 0; i < 40; i++) session.GiveFoundGear(rare);
            session.GiveFoundGear(legendary);
            Assert.AreEqual(GameSession.MostUnseen + 1, session.UnseenFinds.Count, "a legendary piece always gets in");
            session.RareFindsWereShown();
            CollectionAssert.AreEqual(new[] { legendary.Id }, session.UnseenFinds);
        }

        [Test]
        public void EveryEffectOfSkillGearHasAWorth()
        {
            foreach (var item in database.AllItems.Where(i => i.IsEquipment && i.GearRarity != GearRarity.None && i.EquipmentSkillId != GearFinds.Fighters))
                foreach (var part in GearPerks.Of(item)) Assert.Greater(SkillGear.Weight(part.perk), 0, $"{item.Id}: {part.perk}");
        }

        [Test]
        public void EveryFoundPieceShowsEveryPlaceOnceWithAWayThere()
        {
            foreach (var item in database.AllItems.Where(GearFinds.IsFound))
            {
                var places = GearFinds.PlacesOf(item, database);
                var routes = ItemRoutes.Sources(session, database, item);
                Assert.AreEqual(places.Count, routes.Count, item.Id);
                CollectionAssert.AllItemsAreUnique(routes.Select(r => r.Text), item.Id);
                foreach (var route in routes)
                {
                    Assert.IsTrue(route.Link != null || route.Item != null || route.Text.Contains("merchant"), $"{item.Id}: {route.Text}");
                    Assert.Less(route.Note.Length, 60, $"{item.Id}: {route.Text}: no long texts in the list");
                }
            }
            foreach (var find in GearFinds.WorkFinds)
            {
                Assert.AreEqual(1, ItemRoutes.Sources(session, database, database.FindItem(find.Id)).Count(r => r.Note.StartsWith("1%")), find.Id);
                Assert.AreEqual(4, ItemRoutes.GearInside(database, database.FindItem(find.Id)).Count, find.Id);
            }
        }
    }
}
