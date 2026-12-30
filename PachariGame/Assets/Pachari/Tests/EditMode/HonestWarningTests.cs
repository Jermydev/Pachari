using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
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
            if (style == "magic") RaidSimulation.GiveRunes(session, database, level);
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
                Assert.IsTrue(session.EnterOnce(dungeon, style), session.Combat.LastMessage);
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

        // It said that all is well, and he fell after 98 seconds.
        [Test]
        public void WithoutAPotionTheFightPageSeesTheEndOfADungeonComing()
        {
            var archer = RaidSimulation.Crafted(database, 70, 0);
            OpenAll(archer);
            var crypt = Dungeon("frostbound_crypt");
            Assert.IsTrue(archer.Combat.StartDungeon(crypt, "ranged"));
            for (int picture = 0; picture < 200; picture++) _ = archer.Combat.EstimatedSecondsToFall;
            Assert.Less(archer.Combat.EstimatedSecondsToFall, 3600);
            Assert.AreEqual(archer.Combat.EstimatedSecondsToFall < 300, archer.Combat.SurvivalText.StartsWith(CombatManager.TooStrongDungeonText), archer.Combat.SurvivalText);
            StringAssert.StartsWith("Potions: none", Supply.Lines(archer.Combat.SuppliesNow));
            Assert.Greater(Falls(archer, crypt, "ranged", 10), 0);
        }

        // 1,000 arrows last about 35 minutes. He held out with them, and fell soon after the last one.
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
            double without = Lasts(0), few = Lasts(500);
            Assert.Less(without, 3600);
            Assert.That(few, Is.InRange(1500 + without * .9, 3600));
            Assert.Greater(Lasts(2000), few * 2);
            FightSafety InTheList(long arrows) => Archer(arrows).Combat.OutlookSoon(brute, "ranged", double.PositiveInfinity).Value.word;
            Assert.AreEqual(FightSafety.Calm, InTheList(1000000));
            Assert.AreEqual(FightSafety.Dangerous, InTheList(500), "the list counts the arrows too");
        }

        // The words of the fight, those of the card, and the color of the card.
        private static readonly (string, string, FightSafety) Holds = ("", "", FightSafety.Calm);

        // Fighters without a potion where blows and healing are nearly worth the same.
        private GameSession Close(string style, int level, int defence, string weapon, string set, string parts, string charm, double share, string shield = null, string book = null)
        {
            var session = Fighter(style, level, defence, weapon, string.Join(" ", parts.Split(' ').Select(part => set + part)), null, book: book);
            Assert.IsTrue(session.Equipment.Restore("combat", EquipmentSlot.Charm, charm, database, 99), charm);
            if (shield != null) Assert.IsTrue(session.Equipment.Restore("defence", EquipmentSlot.Tool, shield, database, 99), shield);
            if (share < 1) session.Combat.RestoreHealth(new SaveData { healthLost = 1 - share, healthUtcTicks = DateTime.UtcNow.Ticks });
            return session;
        }
        private const string Plate = "helmet chestplate leggings boots", Cloth = "hood robe leggings shoes";
        private GameSession KnightAtTheRift() => Close("melee", 99, 66, "worldheart_sword", "worldheart_", Plate, "diamond_necklace", 1, shield: "worldheart_shield");

        private (string page, string list, FightSafety word) Told(GameSession session, string enemyId, string style)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemyId));
            var enemy = area.Enemies.First(e => e.Id == enemyId);
            var (word, list, _) = session.Combat.OutlookSoon(enemy, style, double.PositiveInfinity).Value;
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
            return (session.Combat.SurvivalText, list, word);
        }

        // He lost so little on average that it called the fight safe, and fell within the hour as often as not.
        [Test]
        public void AFightThatIsCloseIsNotCalledHeld()
        {
            var (page, list, word) = Told(KnightAtTheRift(), "rift_eye", "melee");
            Assert.AreNotEqual(FightSafety.Calm, word);
            Assert.AreEqual(page, list, "the list says the same");
            var luck = Random.state;
            Random.InitState(5);
            int falls = 0;
            for (int i = 0; i < 6; i++)
            {
                var knight = KnightAtTheRift();
                Told(knight, "rift_eye", "melee");
                for (int tick = 0; tick < 4 * 3600 * 2 && knight.Combat.IsActive; tick++) knight.Combat.Tick(.25f);
                if (knight.Combat.IsDead) falls++;
            }
            Random.state = luck;
            Assert.Greater(falls, 1, "or he is no example any more");
        }

        // With full health this mage holds out for good. With a tenth of it she always fell, but only after 28 enemies. Enemies that dodge have less health:
        // against them she holds out with a tenth as well, and falls with a little less.
        [Test]
        public void TheHealthOfNowCountsForMoreThanTheFirstFights()
        {
            GameSession Mage(double share) => Close("magic", 60, 57, "redwood_wand", "frostlace_cloth_", Cloth, "sapphire_necklace", share);
            Assert.AreEqual(Holds, Told(Mage(1), "tide_guard", "magic"));
            Assert.AreEqual((CombatManager.HurtText, CombatManager.HurtText, FightSafety.Dangerous), Told(Mage(EnemiesDodge.IsOn ? .07 : .1), "tide_guard", "magic"));
        }

        [Test]
        public void WhoReallyHoldsOutIsNotWarned()
        {
            foreach (double share in new[] { 1, .5, .25 })
                Assert.AreEqual(Holds, Told(Close("magic", 70, 70, "cedar_wand", "stormweave_cloth_", Cloth, "emerald_necklace", share, book: "stormcaller_codex"), "basalt_gargoyle", "magic"), $"{share:P0}");
        }

        /// <summary>With as many potions as the shop says a night needs, the time that is shown is one of eight hours, and with fewer it is less.</summary>
        [Test]
        public void PotionsForANightLastANight()
        {
            var knight = RaidSimulation.Crafted(database, 78, 0);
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
                var lasts = knight.Combat.SuppliesNow[0];
                Assert.AreEqual((isNight, isNight), (lasts.Seconds >= 8 * 3600, knight.Combat.EstimatedSecondsToFall >= 9 * 3600), $"{count} of {night}: {lasts.Line}, {knight.Combat.EstimatedSecondsToFall / 3600:0.0} h");
            }
        }
    }
}
