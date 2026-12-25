using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using Random = UnityEngine.Random;

namespace Pachari.Tests
{
    /// <summary>What the cards and the fight page promise is what happens. These players were told that all is well, and fell (the balance simulation of December 2026).</summary>
    public class HonestWarningTests
    {
        private SkillDatabase database;

        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession Fighter(string style, int level, int defence, string weapon, string armour, string potion, long potions = 1000000, string arrows = null, long arrowCount = 0, string book = null)
        {
            var session = GameSession.CreateNew(0, "Honest", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (string old in session.Inventory.Slots.ToList()) session.Inventory.Set(old, 0);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(id == "defence" ? defence : id == style ? level : 1));
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            OpenAll(session);
            void Wear(string skill, EquipmentSlot slot, string id) => Assert.IsTrue(session.Equipment.Restore(skill, slot, id, database, 99), id);
            Wear(style, EquipmentSlot.Tool, weapon);
            var parts = armour.Split(' ');
            var slots = new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
            for (int i = 0; i < 4; i++) Wear(style, slots[i], parts[i]);
            if (book != null) Wear("magic", EquipmentSlot.Book, book);
            if (arrows != null) { Wear("ranged", EquipmentSlot.Ammo, arrows); session.Inventory.Set(arrows, arrowCount); }
            if (potion != null) { session.Inventory.Set(potion, potions); Wear("combat", EquipmentSlot.Potion, potion); }
            return session;
        }

        private void OpenAll(GameSession session)
        {
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
        }

        private DungeonDefinition Dungeon(string id) => database.Dungeons.First(d => d.Id == id);

        /// <summary>The same dungeon again and again, as "run it again" does it, with the levels of the start.</summary>
        private static int Falls(GameSession session, DungeonDefinition dungeon, string style, int runs)
        {
            var luck = Random.state;
            Random.InitState(5);
            int falls = 0, defence = session.Skills.GetLevel("defence"), level = session.Skills.GetLevel(style);
            for (int run = 0; run < runs; run++)
            {
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                for (int i = 0; i < 28800 && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
                if (session.Combat.IsDead) { falls++; session.Combat.Respawn(); if (session.Combat.LastDeathItemId != null) break; } // a lost weapon ends it
                session.Skills.SetXp("defence", XpTable.XpForLevel(defence));
                session.Skills.SetXp(style, XpTable.XpForLevel(level));
            }
            Random.state = luck;
            return falls;
        }

        // The special attacks keep their charge from one run to the next. The card tried every run with empty ones and never saw the fall in the second.
        [Test]
        public void ADungeonCardKnowsWhatTheSecondRunBrings()
        {
            var mage = Fighter("magic", 15, 15, "birch_wand", "linen_cloth_hood linen_cloth_robe linen_cloth_leggings linen_cloth_shoes", "tiny_health_potion", book: "book_of_sparks");
            var mine = Dungeon("sunken_mine");
            var (text, ready) = mage.Combat.WhatToBring(mine, "magic");
            Assert.IsFalse(ready, text);
            Assert.Greater(Falls(mage, mine, "magic", 6), 0, "or this mage is no example any more");

            var archer = Fighter("ranged", 30, 24, "yew_crossbow", "pig_leather_hood pig_leather_body pig_leather_chaps pig_leather_boots", "medium_health_potion", arrows: "yew_bolts", arrowCount: 1000000);
            (text, ready) = archer.Combat.WhatToBring(Dungeon("ashen_sanctum"), "ranged");
            Assert.IsFalse(ready, text);
        }

        [Test]
        public void TheCardAsksWithTheChargeOfNow()
        {
            var mage = Fighter("magic", 15, 15, "birch_wand", "linen_cloth_hood linen_cloth_robe linen_cloth_leggings linen_cloth_shoes", "tiny_health_potion", book: "book_of_sparks");
            Falls(mage, Dungeon("sunken_mine"), "magic", 1);
            var (first, second) = mage.Combat.Special.Pair("magic", 15);
            double before = mage.Combat.Special.ChargeOf(first ?? second);
            Assert.Greater(before, 0);
            mage.Combat.WhatToBring(Dungeon("sunken_mine"), "magic");
            Assert.AreEqual(before, mage.Combat.Special.ChargeOf(first ?? second), 1e-9, "trying it out changes nothing in the real fight");
        }

        // It said "You can hold out here." and he fell after 98 seconds.
        [Test]
        public void WithoutAPotionTheFightPageSeesTheEndOfADungeonComing()
        {
            var archer = RaidSimulation.Crafted(database, 70, 0);
            OpenAll(archer);
            var crypt = Dungeon("frostbound_crypt");
            Assert.IsTrue(archer.Combat.StartDungeon(crypt, "ranged"));
            for (int picture = 0; picture < 200; picture++) _ = archer.Combat.EstimatedSecondsToFall;
            Assert.Less(archer.Combat.EstimatedSecondsToFall, 3600);
            StringAssert.DoesNotContain("You can hold out here", archer.Combat.SurvivalText);
            StringAssert.Contains("You have no potions ready.", archer.Combat.SurvivalText);
            Assert.Greater(Falls(archer, crypt, "ranged", 10), 0);
        }

        // 100 arrows last about 35 minutes. He held out with them, and fell soon after the last one.
        [Test]
        public void TheEstimateCountsThatTheArrowsRunOut()
        {
            GameSession Archer(long arrows) => Fighter("ranged", 13, 8, "elite_briarstring", "pig_leather_hood pig_leather_body pig_leather_chaps chicken_leather_boots", null, arrows: "wood_arrow", arrowCount: arrows);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "hobgoblin_brute"));
            var brute = area.Enemies.First(e => e.Id == "hobgoblin_brute");
            double Lasts(long arrows)
            {
                var session = Archer(arrows);
                Assert.IsTrue(session.Combat.StartAreaCombat(area, brute, "ranged"));
                return session.Combat.EstimatedSecondsToFall;
            }
            Assert.IsTrue(double.IsInfinity(Lasts(1000000)));
            double without = Lasts(0), few = Lasts(100);
            Assert.Less(without, 3600);
            Assert.That(few, Is.InRange(1500 + without * .9, 3600));
            Assert.Greater(Lasts(400), few * 2);
            FightSafety InTheList(long arrows) => Archer(arrows).Combat.OutlookSoon(brute, "ranged", double.PositiveInfinity).Value.word;
            Assert.AreEqual(FightSafety.Calm, InTheList(1000000));
            Assert.AreEqual(FightSafety.Dangerous, InTheList(100), "the list counts the arrows too");
        }

        /// <summary>"Your potions should last you a night here": then there are as many as the shop says a night needs, and it is a night.</summary>
        [Test]
        public void PotionsForANightLastANight()
        {
            var knight = RaidSimulation.Crafted(database, 80, 0);
            OpenAll(knight);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "void_stalker"));
            var stalker = area.Enemies.First(e => e.Id == "void_stalker");
            var potion = database.FindItem("grand_health_potion");
            Assert.IsTrue(knight.Combat.StartAreaCombat(area, stalker, "melee"));
            long night = knight.Combat.PotionsForTime(potion, 9 * 3600);
            Assert.Greater(night, 0);
            foreach (var (count, isNight) in new[] { (night + 1, true), (night * 9 / 10, false) })
            {
                knight.Inventory.Set(potion.Id, count);
                knight.Equipment.Restore("combat", EquipmentSlot.Potion, potion.Id, database, 99);
                Assert.AreEqual(isNight, knight.Combat.SurvivalText == "Your potions should last you a night here.", $"{count} of {night}: {knight.Combat.SurvivalText}, {knight.Combat.EstimatedSecondsToFall / 3600:0.0} h");
            }
        }
    }
}
