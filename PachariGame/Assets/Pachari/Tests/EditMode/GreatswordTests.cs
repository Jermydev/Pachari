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
    /// <summary>A knight's sword for both hands: no shield beside it, nothing gets lost on the way there and back, and the advice knows both ways.</summary>
    public class GreatswordTests
    {
        private static readonly string[] Metals = { "copper", "iron", "steel", "silver", "obsidian", "bloodstone", "cobalt", "starmetal", "aetherite", "worldheart" };
        private SkillDatabase database;

        [SetUp]
        public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private ItemDefinition Item(string id) => database.FindItem(id);

        /// <summary>Puts the best greatsword that is forged for this level into both hands of a fighter; false below level 10, where there is none.</summary>
        public static bool TakeUp(GameSession session, SkillDatabase database, int level)
        {
            var best = database.Get("smithing").Actions.Select(a => a.Item).Where(i => i.IsGreatsword() && i.RequiredSkillLevel <= level).OrderByDescending(i => i.RequiredSkillLevel).FirstOrDefault();
            if (best == null) return false;
            session.Inventory.Add(best.Id, 1);
            return session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, best);
        }

        private GameSession Knight(string weapon = "cobalt_sword", string shield = "cobalt_shield", int level = 75)
        {
            var session = GameSession.CreateNew(0, "Hands", DateTime.UtcNow, database);
            session.Skills.SetXp("melee", XpTable.XpForLevel(level));
            foreach (string id in new[] { "cobalt_sword", "cedar_spear", "cobalt_greatsword", "copper_greatsword", "cobalt_shield", "copper_shield", "worldheart_greatsword" }.Where(i => Item(i) != null)) session.Inventory.Add(id, 1);
            if (weapon != null) Assert.IsTrue(Wear(session, weapon), session.Combat.LastMessage);
            if (shield != null) Assert.IsTrue(Shield(session, shield), session.Combat.LastMessage);
            return session;
        }

        private bool Wear(GameSession session, string id) => session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, Item(id));
        private bool Shield(GameSession session, string id) => session.Combat.TryEquipItem("defence", EquipmentSlot.Tool, Item(id));
        private static int Written(SkillAction action) => new SerializedObject(action).FindProperty("xp").intValue;
        private static string ShieldOf(GameSession session) => session.Equipment.GetItemId("defence", EquipmentSlot.Tool);

        // ---- Where they come from ----

        [Test]
        public void EveryMetalButStoneHasOneThatIsTwiceTheSword()
        {
            var smithing = database.Get("smithing");
            var forged = smithing.Actions.Where(a => a.Item.IsGreatsword()).ToList();
            CollectionAssert.AreEquivalent(Metals.Select(m => m + "_greatsword"), forged.Select(a => a.Item.Id));
            foreach (string metal in Metals)
            {
                SkillAction great = database.FindAction($"smithing.{metal}_greatsword"), sword = database.FindAction($"smithing.{metal}_sword");
                Assert.AreEqual((sword.Item.RequiredSkillLevel, sword.Item.CombatPower), (great.Item.RequiredSkillLevel, great.Item.CombatPower), metal);
                Assert.That(great.RequiredLevel - sword.RequiredLevel, Is.InRange(1, 7), $"{metal}: a level of its own, not long after the sword");
                Assert.AreEqual(metal == "worldheart" ? "Nightfall Greatsword" : sword.Item.DisplayName.Replace("Sword", "Greatsword"), great.Item.DisplayName);
                CollectionAssert.AreEqual(sword.Ingredients.Select(i => (i.item, i.quantity * 2)), great.Ingredients.Select(i => (i.item, i.quantity)));
                Assert.AreEqual((sword.Duration * 2, Written(sword) * 2), (great.Duration, Written(great)), $"{metal}: twice the work for twice the XP, before the level it opens at counts");
                Assert.AreEqual(sword.Item.BaseValue * 2, great.Item.BaseValue);
                Assert.IsNotNull(great.Item.Icon, metal);
                Assert.IsTrue(great.Item.IsTwoHanded());
            }
            Assert.IsNull(Item("stone_greatsword"), "the first evening stays as it was");
        }

        [Test]
        public void TheyAreASetOfTheirOwnSoNoFinishedSetOpensAgain()
        {
            var sets = ItemSetCatalog.Build(database);
            CollectionAssert.AreEquivalent(Metals.Select(m => m + "_greatsword"), sets.Single(s => s.Id == "smithing.Greatswords").Pieces);
            foreach (var set in sets.Where(s => s.Kind == SetKind.Items && s.Id != "smithing.Greatswords")) Assert.IsFalse(set.Pieces.Any(p => Metals.Any(m => p == m + "_greatsword")), set.Id);
        }

        // ---- The hands ----

        [Test]
        public void AGreatswordPutsTheShieldAwayAndTheWayBackIsOneClick()
        {
            var session = Knight();
            Assert.IsTrue(Wear(session, "cobalt_greatsword"));
            Assert.IsNull(ShieldOf(session));
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"));
            StringAssert.Contains("both hands", session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.BothHandsTaken("melee"));
            Assert.IsFalse(Shield(session, "cobalt_shield"));
            StringAssert.Contains("A greatsword needs both hands. Put on a sword first", session.Combat.LastMessage);
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"));

            Assert.IsTrue(Wear(session, "copper_greatsword"), "from one to the other");
            Assert.IsNull(ShieldOf(session));
            Assert.IsTrue(Wear(session, "cobalt_sword"));
            Assert.AreEqual("cobalt_shield", ShieldOf(session), "the better of the two in the bank comes along");
            Assert.AreEqual(0, session.Inventory.Count("cobalt_shield"));
            StringAssert.Contains("Cobalt Shield", session.Combat.LastMessage);
        }

        [Test]
        public void ASpearNeedsBothHandsToo()
        {
            foreach (var item in database.AllItems.Where(i => i != null && i.EquipmentSkillId == "melee" && CombatManager.IsLongWeapon(i, "melee"))) Assert.IsTrue(item.IsSpear() && item.IsTwoHanded() && !item.IsGreatsword(), item.Id);
            var session = Knight();
            Assert.IsTrue(Wear(session, "cedar_spear"));
            Assert.IsNull(ShieldOf(session));
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"));
            Assert.IsFalse(Shield(session, "cobalt_shield"));
            StringAssert.Contains("A spear needs both hands. Put on a sword first", session.Combat.LastMessage);
            Assert.IsTrue(Wear(session, "cobalt_greatsword"));
            Assert.IsTrue(Wear(session, "cedar_spear"), "from one to the other");
            Assert.IsNull(ShieldOf(session));
            Assert.IsTrue(Wear(session, "cobalt_sword"));
            Assert.AreEqual("cobalt_shield", ShieldOf(session), "the way back is one click");
        }

        [Test]
        public void ASaveWithASpearAndAShieldGetsTheShieldBackAlsoInAFullBank()
        {
            var session = Knight("cedar_spear", null);
            session.Inventory.Set("cobalt_shield", 0);
            foreach (var item in database.AllItems.Where(i => i != null && session.Inventory.Count(i.Id) == 0 && i.Id != "cobalt_shield"))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Equipment.Restore("defence", EquipmentSlot.Tool, "cobalt_shield", database, 75));
            string note = session.Combat.TidyHands().Single();
            Assert.AreEqual("A spear needs both hands, so your Cobalt Shield is in your bank now.", note);
            Assert.IsNull(ShieldOf(session));
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"));
            Assert.IsEmpty(session.Combat.TidyHands(), "said once");
        }

        [Test]
        public void OneAboveYourLevelLeavesTheShieldInYourHand()
        {
            var session = Knight();
            Assert.IsFalse(Wear(session, "worldheart_greatsword"));
            Assert.AreEqual(("cobalt_sword", "cobalt_shield"), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)));
        }

        [Test]
        public void AFullBankKeepsTheShieldOnAndSaysWhy()
        {
            var session = Knight();
            foreach (var item in database.AllItems.Where(i => i != null && session.Inventory.Count(i.Id) == 0 && i.Id != "cobalt_shield" && i.Id != "cobalt_sword"))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            Assert.AreEqual(session.Inventory.Capacity, session.Inventory.UsedSlots);
            Assert.IsFalse(Wear(session, "cobalt_greatsword"));
            StringAssert.Contains("no room for your Cobalt Shield", session.Combat.LastMessage);
            Assert.AreEqual(("cobalt_sword", "cobalt_shield"), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)));
        }

        [Test]
        public void AShieldBesideOneCountsForNothingInAFightOrARaidKit()
        {
            var session = Knight();
            Assert.IsTrue(Wear(session, "cobalt_greatsword"));
            int block = session.Combat.BlockChanceFor("melee"), guard = session.Combat.EquippedGuardFor("melee");
            var kit = RaidKit.Of(session.Skills, session.Equipment);
            kit.worn.Add($"defence/{(int)EquipmentSlot.Tool}/cobalt_shield");
            var cheat = kit.Build(database);
            Assert.AreEqual((block, guard), (cheat.BlockChanceFor("melee"), cheat.EquippedGuardFor("melee")));
        }

        // ---- Saves and sets ----

        [Test]
        public void ASaveWithARaidGreatswordAndAShieldGetsTheShieldBackInTheBankOnce([Values("cinderhorn_greatsword", "duskwyrm_greatsword")] string sword)
        {
            var data = Knight(level: 99).ToSaveData(DateTime.UtcNow);
            int at = data.equipment.FindIndex(e => e.itemId == "cobalt_sword");
            data.equipment[at] = new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Tool, itemId = sword };
            data.gearSets = new List<GearSetEntry> { new() { name = "Raid", style = "melee", pieces = new List<EquipmentEntry> {
                new() { skillId = "melee", slot = EquipmentSlot.Tool, itemId = sword }, new() { skillId = "defence", slot = EquipmentSlot.Tool, itemId = "cobalt_shield" } } } };
            var loaded = GameSession.FromSave(0, data, database);
            Assert.AreEqual(sword, loaded.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.IsNull(ShieldOf(loaded));
            Assert.AreEqual(1, loaded.Inventory.Count("cobalt_shield"));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("greatsword needs both hands") && n.Contains("Cobalt Shield")));
            Assert.IsNull(loaded.GearSets.All[0].ItemIn("defence", EquipmentSlot.Tool), "the set keeps its sword and lets the shield go");
            var again = GameSession.FromSave(0, loaded.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(1, again.Inventory.Count("cobalt_shield"));
            Assert.IsFalse(again.LoadNotes.Any(n => n.Contains("greatsword")), "said once");
        }

        [Test]
        public void SavedSetsGoFromOneWayToTheOther()
        {
            var session = Knight();
            var safe = session.GearSets.SaveNew("melee", "Safe");
            Assert.IsTrue(Wear(session, "cobalt_greatsword"));
            var hard = session.GearSets.SaveNew("melee", "Hard");
            Assert.IsTrue(session.GearSets.Wear(safe).Complete);
            Assert.AreEqual("You now wear Safe.", session.Combat.LastMessage, "not that the shield is in the bank");
            Assert.AreEqual(("cobalt_sword", "cobalt_shield"), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)));
            Assert.IsTrue(session.GearSets.Wear(hard).Complete);
            Assert.AreEqual(("cobalt_greatsword", (string)null), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)));
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"));
        }

        private void FillTheBank(GameSession session)
        {
            foreach (var item in database.AllItems.Where(i => i != null && session.Inventory.Count(i.Id) == 0 && !session.Equipment.Wears(i.Id)))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Inventory.IsFull);
        }

        /// <summary>The weapon would find room, the shield would not: so both stay as they are, and it says why.</summary>
        [Test]
        public void ASetWithASpearOrGreatswordNeverLeavesTheShieldOnBesideItInAFullBank([Values("cedar_spear", "cobalt_greatsword")] string weapon)
        {
            var session = Knight();
            var safe = session.GearSets.SaveNew("melee", "Safe");
            Assert.IsTrue(Wear(session, weapon));
            var hard = session.GearSets.SaveNew("melee", "Hard");
            Assert.IsTrue(session.GearSets.Wear(safe).Complete);
            FillTheBank(session);
            var report = session.GearSets.Wear(hard);
            Assert.AreEqual(("cobalt_sword", "cobalt_shield"), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)), report.Text);
            Assert.AreEqual(1, session.Inventory.Count(weapon));
            Assert.AreEqual($"You wear Hard, but not all of it. A {(weapon == "cedar_spear" ? "spear" : "greatsword")} needs both hands, and your bank has no room for your Cobalt Shield.", report.Text);
            session.Inventory.TryRemove(session.Inventory.Slots.Last(id => id != weapon), 1);
            Assert.IsTrue(session.GearSets.Wear(hard).Complete, "with one free slot it goes on");
            Assert.AreEqual((weapon, (string)null, 1L), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session), session.Inventory.Count("cobalt_shield")));
        }

        [Test]
        public void ASetWhoseSwordIsGoneLeavesTheShieldInTheBankBesideASpear()
        {
            var session = Knight();
            var safe = session.GearSets.SaveNew("melee", "Safe");
            Assert.IsTrue(Wear(session, "cedar_spear"));
            session.Inventory.Set("cobalt_sword", 0); // sold
            var report = session.GearSets.Wear(safe);
            Assert.AreEqual(("cedar_spear", (string)null), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)), report.Text);
            Assert.AreEqual(1, session.Inventory.Count("cobalt_shield"), "it is where the player can see it");
            Assert.AreEqual("You wear Safe, but not all of it. You have no Cobalt Sword. A spear needs both hands. Put on a sword first.", report.Text);
            Assert.IsEmpty(session.Combat.TidyHands(), "nothing to put right at the next start");
        }

        // ---- The advice ----

        [Test]
        public void TheAdviceStaysWithTheWayThatWasChosen()
        {
            var session = Knight(shield: null);
            session.Skills.SetXp("smithing", XpTable.XpForLevel(99));
            string Weapon() => GearPath.For(session, database, "melee").First().Next?.Id;
            Assert.IsFalse(Item(Weapon()).IsTwoHanded(), "beside a sword the next sword");
            bool NamesAShield() => BetterGear.ForAll(session, database).Any(s => s.New.IsShield);
            session.Skills.SetXp("defence", XpTable.XpForLevel(10));
            Assert.IsTrue(NamesAShield());
            Assert.IsTrue(Wear(session, "copper_greatsword"));
            Assert.AreEqual("cobalt_greatsword", Weapon(), "it lies in the bank");
            Assert.IsFalse(NamesAShield(), "no hand is free for one");
            BetterGear.Wear(session, BetterGear.ForAll(session, database));
            Assert.AreEqual(("cobalt_greatsword", (string)null), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), ShieldOf(session)));
        }

        // ---- The fight ----

        [Test]
        public void BlowsAreSlowerAndHarderAndLessIsBlocked()
        {
            GameSession shield = Knight(), great = Knight();
            Assert.IsTrue(Wear(great, "cobalt_greatsword"));
            var foe = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Level >= 70);
            Assert.AreEqual(ClassBalance.GreatswordInterval, great.Combat.RaidHitSeconds("melee") / shield.Combat.RaidHitSeconds("melee"), .01);
            Assert.AreEqual(ClassBalance.GreatswordDamage, great.Combat.RaidHit(foe, "melee") / (double)shield.Combat.RaidHit(foe, "melee"), .03);
            Assert.Less(great.Combat.BlockChanceFor("melee"), shield.Combat.BlockChanceFor("melee"));
            Assert.Greater(great.Combat.IncomingDamageFrom(foe, "melee"), shield.Combat.IncomingDamageFrom(foe, "melee"));
        }

        /// <summary>The weakest potion that is called safe keeps a knight with a greatsword on his feet, also with little Defence and older armour.</summary>
        [Test]
        public void WhatIsCalledSafeIsSafeWithoutAShieldToo()
        {
            var kinds = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToArray();
            foreach (var (level, gear) in new[] { (22, 20), (40, 25), (60, 45), (75, 60), (90, 70), (98, 75) })
            {
                var session = RaidSimulation.Crafted(database, gear, 0);
                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
                Assert.IsTrue(TakeUp(session, database, gear));
                foreach (var e in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[e.Id] = 1000;
                foreach (var d in database.Dungeons) session.Combat.Note(d.Id);
                session.Combat.Note("summit_map");
                var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && Math.Max(x.a.RequiredLevel, x.e.Level) <= level).OrderByDescending(x => x.e.Level).First();
                var kind = kinds.First(k => session.Combat.IsStrongEnough(k, enemy, "melee"));
                session.Inventory.Set(kind.Id, 1_000_000);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, kind, session.Inventory));
                UnityEngine.Random.InitState(level);
                Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
                for (int second = 0; second < 8 * 3600 && session.Combat.IsActive; second += 2)
                {
                    session.Combat.Tick(2);
                    if (second % 1000 == 0) foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
                }
                Assert.IsFalse(session.Combat.IsDead, $"level {level}, {kind.Id} at {enemy.Id}");
            }
        }
    }
}
