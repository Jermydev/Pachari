using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Ten forged shields, one within every ten levels, each blocking more often than the one before; and those that are won.</summary>
    public class ShieldTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private ItemDefinition Item(string id) => database.FindItem(id);
        private ItemDefinition[] All => database.AllItems.Where(i => i is { IsShield: true }).ToArray();

        private GameSession Knight(int level, string shield = null)
        {
            var session = RaidSimulation.Crafted(database, level);
            session.Equipment.Unequip("defence", EquipmentSlot.Tool, session.Inventory);
            if (shield != null) Assert.IsTrue(session.Equipment.Restore("defence", EquipmentSlot.Tool, shield, database, 99), shield);
            return session;
        }

        [Test]
        public void TheItemsHaveTheNumbersOfTheTable()
        {
            foreach (var forged in Shields.All)
                Assert.AreEqual((forged.Level, forged.Armour, forged.Block), (Item(forged.Id).RequiredSkillLevel, Item(forged.Id).CombatGuard, ClassDefence.BlockOf(Item(forged.Id))), forged.Id + ": run Pachari/Shields From The Table");
            foreach (var (id, armour) in Shields.ArmourOfRare) Assert.AreEqual(armour, Item(id).CombatGuard, id);
            CollectionAssert.AreEquivalent(Shields.All.Select(s => s.Id).Concat(Shields.ArmourOfRare.Keys), All.Select(i => i.Id), "every shield is in the table");
        }

        /// <summary>The knight is the slowest because nobody stops as much. So no shield makes him faster, and no card says that one does.</summary>
        [Test]
        public void NoShieldPromisesThatItIsFaster()
        {
            var shields = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset").AllItems.Where(i => i != null && i.IsShield).ToList();
            Assert.Greater(shields.Count, 20);
            foreach (var shield in shields) Assert.AreEqual(0, shield.ActionSpeedBonusPercent, shield.Id);
        }

        [Test]
        public void EachForgedShieldIsBetterAndNoneComesWithNewArmour()
        {
            var metal = database.AllItems.Where(i => i != null && i.ArmourStyle == "melee").Select(i => i.RequiredSkillLevel).ToHashSet();
            for (int i = 0; i < Shields.All.Length; i++)
            {
                var shield = Shields.All[i];
                CollectionAssert.DoesNotContain(metal, shield.Level, shield.Id);
                Assert.IsNotNull(database.Get("smithing").Actions.SingleOrDefault(a => a?.Item?.Id == shield.Id), "forged: " + shield.Id);
                Assert.AreEqual(i, shield.Level / 10, "one within every ten levels: " + shield.Id);
                if (i == 0) continue;
                Assert.Greater(shield.Block, Shields.All[i - 1].Block, shield.Id);
                Assert.Greater(shield.Armour, Shields.All[i - 1].Armour, shield.Id);
            }
        }

        [Test]
        public void ARareShieldBlocksLikeTheBestForgedOneOfItsLevelAndHoldsMore()
        {
            foreach (var (id, block) in new[] { ("mine_door_shield", 12), ("tidemother_shield", 15), ("nightmaw_shield", 19), ("mirejaw_shield", 13), ("rootwall", 15), ("elite_rootwall", 15), ("galeshriek_shield", 16), ("cinderhorn_shield", 17), ("wyrmshield", 20), ("elite_wyrmshield", 20), ("duskwyrm_shield", 20) })
            {
                Assert.AreEqual(block, ClassDefence.BlockOf(Item(id)), id);
                Assert.Greater(Item(id).CombatGuard, Shields.All.Last(s => s.Level <= Item(id).RequiredSkillLevel).Armour, id);
            }
        }

        [Test]
        public void ABetterShieldAlwaysHelpsAlsoInTheGuardStance()
        {
            foreach (var stance in new[] { Stance.Attack, Stance.Guard })
            {
                int before = 0;
                foreach (var shield in Shields.All)
                {
                    var combat = Knight(99, shield.Id).Combat;
                    combat.SetStance("melee", stance);
                    Assert.AreEqual(Knight(99).Combat.BlockChanceFor("melee") + shield.Block + (stance == Stance.Guard ? ClassDefence.StanceBlock : 0), combat.BlockChanceFor("melee"), $"{shield.Id}, {stance}: nothing is cut off");
                    Assert.Greater(combat.BlockChanceFor("melee"), before);
                    before = combat.BlockChanceFor("melee");
                }
                Assert.AreEqual(stance == Stance.Guard ? 76 : 66, before);
            }
        }

        /// <summary>A move of a boss is announced, and that helps. But one in ten gets through, whatever shield and stance.</summary>
        [Test]
        public void AnAnnouncedMoveIsNeverStoppedForSure()
        {
            var coming = BossMoves.Of("mirejaw").First(m => !m.IsOfStrong);
            foreach (var stance in new[] { Stance.Attack, Stance.Guard })
            {
                int before = 0;
                foreach (var shield in Shields.All)
                {
                    var combat = Knight(99, shield.Id).Combat;
                    combat.SetStance("melee", stance);
                    int usual = combat.BlockChanceFor("melee"), warned = combat.AvoidChance("melee", coming);
                    Assert.AreEqual(usual, combat.AvoidChance("melee", null), "a normal blow is as it was");
                    Assert.AreEqual(System.Math.Min(usual + BossMoves.WarnedBlock, 90), warned, $"{shield.Id}, {stance}");
                    Assert.Greater(warned, usual, "the warning always helps");
                    if (before < 90) Assert.Greater(warned, before, "and so does a better shield below that"); else Assert.AreEqual(90, warned);
                    before = warned;
                }
                Assert.AreEqual(stance == Stance.Guard ? 90 : 86, before);
            }
        }

        /// <summary>Which level a shield asks for is said by name: the class, not the skill Defense.</summary>
        [Test]
        public void TheCardNamesTheLevelAShieldAsksFor()
        {
            foreach (var shield in All)
            {
                Assert.AreEqual("Knight", shield.WearStyleName, shield.Id);
                if (shield.RequiredSkillLevel > 1) StringAssert.Contains($"Needs Knight level {shield.RequiredSkillLevel}.", ItemCatalog.Describe(shield, database), shield.Id);
            }
            StringAssert.Contains("Needs Knight level", ItemCatalog.Describe(Item("steel_helmet"), database), "armour asks for the same level");
        }

        [Test]
        public void WhoWearsTheBulwarkShieldTooEarlyKeepsItOn()
        {
            var session = Knight(5, "defence_tool_kit");
            var enemy = database.CombatAreas[0].Enemies[0];
            for (int start = 0; start < 2; start++)
            {
                Assert.AreEqual("defence_tool_kit", session.Equipment.GetItemId("defence", EquipmentSlot.Tool));
                Assert.AreEqual(12 + Knight(5).Combat.BlockChanceFor("melee"), session.Combat.BlockChanceFor("melee"), "and it works");
                Assert.IsTrue(session.Combat.StartAreaCombat(database.CombatAreas[0], enemy, "melee"), session.Combat.LastMessage);
                session.Combat.Stop();
                session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            }
            Assert.IsTrue(session.Combat.TryUnequipItem("defence", EquipmentSlot.Tool));
            Assert.AreEqual(1, session.Inventory.Count("defence_tool_kit"), "never lost");
            Assert.IsFalse(session.Combat.TryEquipItem("defence", EquipmentSlot.Tool, Item("defence_tool_kit")), "not again below Knight 16");
            session.Skills.SetXp("melee", XpTable.XpForLevel(16));
            Assert.IsTrue(session.Combat.TryEquipItem("defence", EquipmentSlot.Tool, Item("defence_tool_kit")), session.Combat.LastMessage);
        }

        [Test]
        public void WhoWoreItBeforeItsLevelRoseMayPutItOnAgainForGood()
        {
            GameSession Load(GameSession from, bool fromBefore)
            {
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(from.ToSaveData(DateTime.UtcNow)));
                if (fromBefore) (data.craftLevelsKnown, data.keptRecipes) = (false, null);
                return GameSession.FromSave(0, data, database);
            }
            bool PutOn(GameSession who, string id, string owner = "defence") => who.Combat.TryEquipItem(owner, EquipmentSlot.Tool, Item(id));
            const string bulwark = "defence_tool_kit";

            var session = Load(Knight(10, bulwark), true);
            session.Inventory.Add("copper_greatsword", 1);
            session.Inventory.Add("steel_shield", 1);
            Assert.IsTrue(PutOn(session, "copper_greatsword", "melee"), session.Combat.LastMessage);
            Assert.IsNull(Item(session.Equipment.GetItemId("defence", EquipmentSlot.Tool)), "both hands are taken");
            session.Inventory.Add("copper_sword", 1);
            Assert.IsTrue(PutOn(session, "copper_sword", "melee"), session.Combat.LastMessage);
            Assert.AreEqual(bulwark, session.Equipment.GetItemId("defence", EquipmentSlot.Tool), "it comes back with the sword");
            Assert.IsTrue(session.Combat.TryUnequipItem("defence", EquipmentSlot.Tool));
            for (int start = 0; start < 2; start++)
            {
                session = Load(session, false);
                Assert.IsTrue(PutOn(session, bulwark), $"start {start}: {session.Combat.LastMessage}");
                Assert.IsTrue(session.Combat.TryUnequipItem("defence", EquipmentSlot.Tool));
            }
            Assert.IsFalse(PutOn(session, "steel_shield"), "only the one that was worn");

            // In the bank only: nobody wore it.
            var never = Knight(10, "copper_shield");
            never.Inventory.Add(bulwark, 1);
            never = Load(never, true);
            Assert.IsFalse(PutOn(never, bulwark), "never worn");
            Assert.IsFalse(never.Skills.MayGoOnWearing("copper_shield"), "that one is worn at its level");
            // And who is high enough needs no exception.
            Assert.IsFalse(Load(Knight(20, bulwark), true).Skills.MayGoOnWearing(bulwark));
        }

        [Test]
        public void TheCardAndTheComparisonNameTheBlockOfTheShield()
        {
            StringAssert.Contains("+20% block", ItemCatalog.Stats(Item("worldheart_shield")));
            StringAssert.Contains("+11% block", ItemCatalog.Stats(Item("copper_shield")));
            Assert.AreEqual("+1 defense, +1% block, +1% XP", EquipmentCompare.Difference(GearStats.Of(Item("silver_shield")), GearStats.Of(Item("obsidian_shield"))));
        }

        [Test]
        public void TheBestShieldOfTheBankIsTheOneThatStopsMost()
        {
            var session = Knight(99, "worldheart_shield");
            foreach (string id in new[] { "copper_shield", "aetherite_shield", "cinderhorn_shield", "worldheart_greatsword" }) session.Inventory.Add(id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, Item("worldheart_greatsword")), session.Combat.LastMessage);
            Assert.IsNull(Item(session.Equipment.GetItemId("defence", EquipmentSlot.Tool)));
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, Item("worldheart_sword")), session.Combat.LastMessage);
            Assert.AreEqual("worldheart_shield", session.Equipment.GetItemId("defence", EquipmentSlot.Tool));
            Assert.Greater(GearPath.Worth(Item("duskwyrm_shield")), GearPath.Worth(Item("worldheart_shield")));
            Assert.Greater(GearPath.Worth(Item("bloodstone_shield")), GearPath.Worth(Item("mirejaw_shield")), "block counts, not only armour");
        }
    }
}
