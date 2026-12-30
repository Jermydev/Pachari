using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// Each enemy is fought to its end with what was in the hands when it came. A weapon, a shield, points or an element that is chosen meanwhile waits for the next enemy, on every
    /// way that puts gear on.
    /// </summary>
    public class OneWeaponTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private SkillDatabase database;

        [SetUp]
        public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New()
        {
            var session = RaidSimulation.Crafted(database, 60);
            foreach (var enemy in database.CombatAreas.SelectMany(x => x.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            return session;
        }

        // Another piece for this hand, one of it in the bank.
        private ItemDefinition Other(GameSession session, string owner, Func<ItemDefinition, bool> suits = null, EquipmentSlot slot = EquipmentSlot.Tool)
        {
            var item = database.AllItems.First(i => i != null && i.Fits(owner, slot) && i.EquipmentSkillId == owner && i.RequiredSkillLevel <= 60 && (owner == "defence" || slot != EquipmentSlot.Tool || i.CombatPower > 0)
                && (suits?.Invoke(i) ?? true) && session.Combat.GetEquippedItemId(owner, slot) != i.Id);
            session.Inventory.Set(item.Id, 1);
            return item;
        }

        private static string Held(GameSession session, string owner) => session.Combat.GetEquippedItemId(owner, EquipmentSlot.Tool);

        private void Start(GameSession session, string style, string enemyId = null)
        {
            var area = enemyId == null ? database.CombatAreas.First() : database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemyId));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemyId == null ? area.Enemies.First() : area.Enemies.First(e => e.Id == enemyId), style), session.Combat.LastMessage);
        }

        // To the moment in which the next enemy stands there; nobody has struck it yet.
        private static void NextEnemy(GameSession session, Action whileWaiting = null)
        {
            var combat = session.Combat;
            for (int i = 0; i < 200000 && !combat.IsEnemyDefeated; i++) combat.Tick(.05f);
            Assert.IsTrue(combat.IsActive && combat.IsEnemyDefeated, combat.LastMessage);
            whileWaiting?.Invoke();
            for (int i = 0; i < 1000 && combat.IsEnemyDefeated; i++) combat.Tick(.05f);
            Assert.AreEqual((true, combat.EnemyMaximumHealth), (combat.IsActive, combat.EnemyHealth), "nobody has struck it yet");
        }

        [Test] public void TheNextEnemyMeetsTheOtherWeapon() => Cases.Run(this);
        private void TheNextEnemyMeetsTheOtherWeapon([ValueSource(nameof(Styles))] string style)
        {
            var session = New();
            var combat = session.Combat;
            string before = Held(session, style);
            var one = Other(session, style, i => !i.IsTwoHanded() || style != "melee");
            foreach (var weapon in new[] { one, Other(session, style, i => i != one && (i.IsTwoHanded() || style != "melee")) })
            {
                combat.Stop();
                combat.FillHealth();
                before = Held(session, style);
                Start(session, style);
                combat.Tick(.05f);
                Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Tool, weapon), combat.LastMessage);
                StringAssert.StartsWith($"{weapon.DisplayName} from the next enemy on.", combat.LastMessage);
                Assert.AreEqual((before, weapon, 1L), (Held(session, style), combat.NextWeapon(style), session.Inventory.Count(weapon.Id)), "it waits in the bank");
                NextEnemy(session, () => Assert.AreEqual(before, Held(session, style), "not while nobody is there"));
                Assert.AreEqual((weapon.Id, (ItemDefinition)null, 0L, 1L), (Held(session, style), combat.NextWeapon(style), session.Inventory.Count(weapon.Id), session.Inventory.Count(before)));
                StringAssert.Contains(weapon.DisplayName, combat.LastMessage);
                NextEnemy(session);
                Assert.AreEqual(weapon.Id, Held(session, style), "and it stays");
            }
        }

        [Test]
        public void EverythingElseChangesAtOnce()
        {
            foreach (string style in Styles)
            {
                var session = New();
                var combat = session.Combat;
                Start(session, style);
                var helmet = Other(session, style, null, EquipmentSlot.Helmet);
                Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Helmet, helmet), combat.LastMessage);
                Assert.AreEqual(helmet.Id, combat.GetEquippedItemId(style, EquipmentSlot.Helmet));
                var potion = database.HealingItems.First(i => i.Id != combat.GetEquippedItemId("combat", EquipmentSlot.Potion));
                session.Inventory.Set(potion.Id, 5);
                Assert.IsTrue(combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), combat.LastMessage);
                string another = style == "ranged" ? "melee" : "ranged";
                var spare = Other(session, another);
                Assert.IsTrue(combat.TryEquipItem(another, EquipmentSlot.Tool, spare), combat.LastMessage);
                Assert.AreEqual(spare.Id, Held(session, another), "the class that does not fight");
                Assert.IsFalse(combat.TryUnequipItem(style, EquipmentSlot.Tool), "nobody stands there with empty hands");
                Assert.IsTrue(combat.IsActive, "the fight went on");
            }
        }

        [Test]
        public void ShieldAndTwoHandedWeaponGoByTheHandsOfTheNextEnemy()
        {
            var session = New();
            var combat = session.Combat;
            string sword = Held(session, "melee"), shield = Held(session, "defence");
            Assert.IsNotNull(shield);
            var maul = Other(session, "melee", i => i.IsMaul());
            var other = Other(session, "defence", i => i.IsShield);
            Start(session, "melee");
            Assert.IsTrue(combat.TryEquipItem("defence", EquipmentSlot.Tool, other), combat.LastMessage);
            Assert.AreEqual(($"{other.DisplayName} from the next enemy on.", other, shield), (combat.LastMessage, combat.NextWeapon("defence"), Held(session, "defence")));
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, maul), combat.LastMessage);
            Assert.AreEqual($"{maul.DisplayName} from the next enemy on. It needs both hands, so your {database.FindItem(shield).DisplayName} goes to the bank.", combat.LastMessage);
            Assert.AreEqual((maul, (ItemDefinition)null), (combat.NextWeapon("melee"), combat.NextWeapon("defence")), "no hand is left for the other shield");
            foreach (var any in new[] { other, database.FindItem(shield) })
            {
                Assert.IsFalse(combat.TryEquipItem("defence", EquipmentSlot.Tool, any));
                Assert.AreEqual(CombatManager.HandsFull(maul), combat.LastMessage);
            }
            NextEnemy(session);
            Assert.AreEqual((maul.Id, (string)null, 1L), (Held(session, "melee"), Held(session, "defence"), session.Inventory.Count(shield)));
            // And back: the best shield comes along, or the one that is chosen.
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, database.FindItem(sword)), combat.LastMessage);
            StringAssert.EndsWith(" with it.", combat.LastMessage);
            Assert.IsTrue(combat.TryEquipItem("defence", EquipmentSlot.Tool, other), combat.LastMessage);
            NextEnemy(session);
            Assert.AreEqual((sword, other.Id), (Held(session, "melee"), Held(session, "defence")));
        }

        [Test] public void ChoosingThePresentOneTakesTheOtherBack() => Cases.Run(this);
        private void ChoosingThePresentOneTakesTheOtherBack([Values("melee", "ranged", "magic", "defence")] string owner)
        {
            var session = New();
            var combat = session.Combat;
            var held = database.FindItem(Held(session, owner));
            var other = Other(session, owner, i => owner == "defence" ? i.IsShield : !i.IsTwoHanded() || owner != "melee");
            Start(session, owner == "defence" ? "melee" : owner);
            Assert.IsTrue(combat.TryEquipItem(owner, EquipmentSlot.Tool, other), combat.LastMessage);
            Assert.IsTrue(combat.TryEquipItem(owner, EquipmentSlot.Tool, held), combat.LastMessage);
            Assert.AreEqual(($"You keep your {held.DisplayName}.", (ItemDefinition)null), (combat.LastMessage, combat.NextWeapon(owner)));
            NextEnemy(session);
            Assert.AreEqual((held.Id, 1L), (Held(session, owner), session.Inventory.Count(other.Id)));
        }

        [Test]
        public void AFullBankKeepsTheOldWeaponAndSaysSo()
        {
            var session = New();
            var combat = session.Combat;
            var held = database.FindItem(Held(session, "melee"));
            var other = Other(session, "melee", i => !i.IsTwoHanded());
            session.Inventory.Set(other.Id, 2); // one stays behind, so the old one needs a slot of its own
            void Fill() { for (int i = 0; !session.Inventory.IsFull; i++) session.Inventory.Set("filler_" + i, 1); }
            Start(session, "melee");
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, other), combat.LastMessage);
            foreach (var enemy in database.CombatAreas.First().Enemies) foreach (var drop in enemy.Drops) session.Inventory.Set(drop.Item.Id, 5);
            Fill();
            NextEnemy(session);
            Assert.AreEqual((held.Id, 2L, (ItemDefinition)null), (Held(session, "melee"), session.Inventory.Count(other.Id), combat.NextWeapon("melee")));
            StringAssert.StartsWith($"Your bank is full, so you keep your {held.DisplayName} on.", combat.LastMessage);
            // And it is asked at the click already.
            Assert.IsFalse(combat.TryEquipItem("melee", EquipmentSlot.Tool, other));
            Assert.AreEqual(($"Your bank is full, so you keep your {held.DisplayName} on.", (ItemDefinition)null), (combat.LastMessage, combat.NextWeapon("melee")));
        }

        [Test]
        public void WhatLeavesTheBankDoesNotWaitAnyMore()
        {
            var session = New();
            var combat = session.Combat;
            string held = Held(session, "ranged");
            var other = Other(session, "ranged");
            session.Inventory.Set(other.Id, 2);
            Start(session, "ranged");
            Assert.IsTrue(combat.TryEquipItem("ranged", EquipmentSlot.Tool, other), combat.LastMessage);
            session.Inventory.TryRemove(other.Id, 1);
            Assert.AreEqual(other, combat.NextWeapon("ranged"), "one is still there");
            session.Inventory.TryRemove(other.Id, 1);
            Assert.IsNull(combat.NextWeapon("ranged"));
            StringAssert.Contains("no longer in your bank", combat.LastMessage);
            session.Inventory.Set(other.Id, 1);
            NextEnemy(session);
            Assert.AreEqual((held, 1L), (Held(session, "ranged"), session.Inventory.Count(other.Id)));
        }

        [Test]
        public void RunningAwayPutsItOnAndTheNextFightBeginsFromItsStart()
        {
            var session = New();
            var combat = session.Combat;
            var weapon = Other(session, "melee", i => !i.IsTwoHanded());
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Level is > 20 and <= 45 && !e.IsBoss).OrderByDescending(e => e.MaximumHealth).First();
            Start(session, "melee", enemy.Id);
            for (int i = 0; i < 200 && combat.EnemyHealth == enemy.MaximumHealth; i++) combat.Tick(.5f);
            Assert.That(combat.EnemyHealth, Is.InRange(1, enemy.MaximumHealth - 1));
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, weapon));
            combat.Stop();
            Assert.AreEqual((weapon.Id, (ItemDefinition)null), (Held(session, "melee"), combat.NextWeapon("melee")));
            StringAssert.StartsWith("You ran away", combat.LastMessage);
            Assert.IsTrue(combat.FightAgain(), combat.LastMessage);
            Assert.AreEqual((true, enemy.MaximumHealth), (combat.IsActive, combat.EnemyHealth));

            // Straight into another fight is the end of this one as well.
            var bow = Other(session, "melee", i => !i.IsTwoHanded() && i != weapon);
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, bow));
            Start(session, "melee");
            Assert.AreEqual((bow.Id, combat.EnemyMaximumHealth), (Held(session, "melee"), combat.EnemyHealth));

            // A dungeon is one run: it begins at its first wave.
            var dungeon = database.Dungeons.First(d => d.RecommendedLevel <= 40 && d.Waves.Count > 1);
            combat.Stop();
            Assert.IsTrue(combat.StartDungeon(dungeon, "melee"), combat.LastMessage);
            for (int i = 0; i < 4000 && combat.DungeonWave < 2; i++) combat.Tick(.5f);
            combat.Stop();
            Assert.IsTrue(combat.FightAgain(), combat.LastMessage);
            Assert.AreEqual((true, 1), (combat.IsActive, combat.DungeonWave));
        }

        [Test]
        public void InADungeonTheNextEnemyOfTheRunMeetsItAlsoTheBossAndTheNextRun()
        {
            var session = New();
            var combat = session.Combat;
            var dungeon = database.Dungeons.Where(d => d.RecommendedLevel <= 40 && d.Waves.Count > 1).OrderBy(d => d.RecommendedLevel).First();
            Assert.IsTrue(combat.StartDungeon(dungeon, "ranged"), combat.LastMessage);
            var bows = new[] { database.FindItem(Held(session, "ranged")), Other(session, "ranged") };
            int enemies = dungeon.Waves.Sum(w => w.Count);
            for (int i = 0; i < enemies + 1; i++)
            {
                var (now, next) = (bows[i % 2], bows[(i + 1) % 2]);
                Assert.AreEqual(now.Id, Held(session, "ranged"), $"enemy {i + 1}");
                Assert.IsTrue(combat.TryEquipItem("ranged", EquipmentSlot.Tool, next), combat.LastMessage);
                Assert.AreEqual(now.Id, Held(session, "ranged"), $"enemy {i + 1}");
                NextEnemy(session);
            }
            Assert.AreEqual((1L, 1), (combat.DefeatedCount(dungeon.Id) - 1, combat.DungeonWave), "the first run is over, and the next one goes on");
        }

        [Test]
        public void TheTowerWaitsForTheNextFloorAndTheEndOfTheClimb()
        {
            var session = New();
            session.Tower.UseStyle("melee");
            Start(session, "melee"); // the own fight waits below
            Assert.IsTrue(session.Tower.Enter());
            var first = Styles.ToDictionary(s => s, s => Held(session, s));
            var free = Other(session, "melee", i => !i.IsTwoHanded());
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, free), session.Combat.LastMessage);
            Assert.AreEqual(free.Id, first["melee"] = Held(session, "melee"), "in the rest it is free");
            while (session.Tower.RestLeft > 0) session.Tower.Tick(.25f);
            var other = Styles.ToDictionary(s => s, s => Other(session, s, i => s != "melee" || !i.IsTwoHanded()));
            foreach (string style in Styles)
            {
                Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, other[style]), session.Combat.LastMessage);
                Assert.AreEqual($"{other[style].DisplayName} from the next enemy on.", session.Combat.LastMessage);
                Assert.AreEqual(first[style], Held(session, style));
            }
            Assert.IsFalse(session.Tower.UseStyle("ranged"), "not the class");
            for (int i = 0; i < 40000 && session.Tower.Floor.Number == 1; i++) session.Tower.Tick(.25f);
            Assert.AreEqual(2, session.Tower.Floor.Number);
            foreach (string style in Styles) Assert.AreEqual((other[style].Id, (ItemDefinition)null), (Held(session, style), session.Combat.NextWeapon(style)));
            while (session.Tower.RestLeft > 0) session.Tower.Tick(.25f);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem(first["magic"])), session.Combat.LastMessage);
            session.Tower.Leave();
            Assert.AreEqual(first["magic"], Held(session, "magic"));
        }

        [Test] public void TheTimeAwayIsAsPlayedAndTheSaveKeepsWhatWaits() => Cases.Run(this);
        private void TheTimeAwayIsAsPlayedAndTheSaveKeepsWhatWaits([ValueSource(nameof(Styles))] string style)
        {
            var type = style == "magic" ? CombatDamageType.Ice : CombatDamageType.Blunt;
            GameSession Chosen(out ItemDefinition weapon)
            {
                var session = New();
                weapon = Other(session, style, i => !i.IsTwoHanded() || style != "melee");
                Start(session, style);
                session.Combat.Tick(.05f);
                Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, weapon), session.Combat.LastMessage);
                if (style != "melee") Assert.IsTrue(session.Combat.ChooseType(type), session.Combat.LastMessage);
                return session;
            }
            var away = Chosen(out var chosen);
            string before = Held(away, style);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(away.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            Assert.IsTrue(back.Combat.IsActive);
            Assert.AreEqual((before, chosen), (Held(back, style), back.Combat.NextWeapon(style)), "saved, and still waiting");
            if (style != "melee") Assert.AreEqual(type, back.Combat.NextType(style));
            foreach (var session in new[] { away, back })
            {
                Assert.AreEqual(CombatAwayStop.StillFighting, session.Combat.SimulateAway(600).Stop);
                Assert.AreEqual((chosen.Id, (ItemDefinition)null), (Held(session, style), session.Combat.NextWeapon(style)));
                if (style != "melee") Assert.AreEqual((type, (CombatDamageType?)null), (style == "magic" ? session.Combat.Element : session.Combat.ArrowPoints, session.Combat.NextType(style)));
            }
            var none = new SaveData();
            Assert.AreEqual((0, "", ""), (none.nextWeapons.Count, none.nextArrowPoints, none.nextElement));

            // Many wins, live and away: the same but for the luck.
            double Wins(bool isAway)
            {
                UnityEngine.Random.InitState(5);
                var session = Chosen(out _);
                int wins = 0;
                session.Combat.EnemyDefeated += _ => wins++;
                if (isAway) session.Combat.SimulateAway(1800); else for (int i = 0; i < 18000; i++) session.Combat.Tick(.1f);
                return wins;
            }
            double live = Wins(false);
            Assert.AreEqual(live, Wins(true), live * .05);
        }

        [Test]
        public void ASavedChoiceForNoFightIsPutOnAndOneThatIsGoneIsForgotten()
        {
            var session = New();
            var other = Other(session, "magic");
            Start(session, "magic");
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, other), session.Combat.LastMessage);
            SaveData Data() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var ended = Data();
            ended.fightEnemyId = "gone";
            var back = GameSession.FromSave(0, ended, database);
            Assert.AreEqual((false, other.Id), (back.Combat.IsActive, Held(back, "magic")));
            var sold = Data();
            sold.nextWeapons = new List<string> { "", "", "no_such_staff", "x", "y" };
            sold.nextElement = "Nonsense";
            back = GameSession.FromSave(0, sold, database);
            Assert.AreEqual((true, (ItemDefinition)null, (CombatDamageType?)null), (back.Combat.IsActive, back.Combat.NextWeapon("magic"), back.Combat.NextType("magic")));
        }

        /// <summary>From the click on every forecast is about the gear that waits, and it says the same once that is on.</summary>
        [Test] public void TheForecastIsAboutWhatWaits() => Cases.Run(this);
        private void TheForecastIsAboutWhatWaits([ValueSource(nameof(Styles))] string style, [Values(false, true)] bool inDungeon)
        {
            var session = New();
            var combat = session.Combat;
            var weak = database.AllItems.Where(i => i != null && i.Fits(style, EquipmentSlot.Tool) && i.EquipmentSkillId == style && i.CombatPower > 0 && i.IsTwoHanded() == database.FindItem(Held(session, style)).IsTwoHanded() && !i.IsCrossbow)
                .OrderBy(i => i.CombatPower).First();
            session.Inventory.Set(weak.Id, 1);
            var dungeon = database.Dungeons.Where(d => d.RecommendedLevel <= 50).OrderBy(d => d.RecommendedLevel).Last();
            if (inDungeon) Assert.IsTrue(combat.StartDungeon(dungeon, style), combat.LastMessage); else Start(session, style, "ash_harpy");
            (double wins, double xp, double seconds, bool weak, string line, double potions) Read() => (combat.WinsAtThisPace, combat.EstimatedXpPerHour(style), Math.Min(1e6, combat.EstimatedSecondsToFall), combat.PotionTooWeak,
                combat.SurvivalText, combat.SuppliesFor(inDungeon ? null : combat.CurrentEnemy, inDungeon ? dungeon : null, style)[0].Seconds is var potions && potions > 1e6 ? 1e6 : potions);
            combat.Patience = double.PositiveInfinity;
            var strong = Read();
            int hit = combat.PlayerDamage();
            Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Tool, weak), combat.LastMessage);
            var waits = Read();
            Assert.Less(waits.wins, strong.wins * .9);
            Assert.AreEqual(hit, combat.PlayerDamage(), "the fight itself goes on as before");
            var foe = combat.CurrentEnemy;
            combat.Stop();
            combat.FillHealth();
            if (inDungeon) Assert.IsTrue(combat.StartDungeon(dungeon, style), combat.LastMessage); else Start(session, style, foe.Id);
            Assert.AreEqual(weak.Id, Held(session, style));
            Assert.AreEqual(waits, Read());
            Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Tool, database.AllItems.First(i => i.Id == combat.GetEquippedItemId(style, EquipmentSlot.Tool))));
        }

        /// <summary>To and fro brings nothing: the same enemy after the same time, with the same blows.</summary>
        [Test] public void ClickingToAndFroChangesNothing() => Cases.Run(this);
        private void ClickingToAndFroChangesNothing([ValueSource(nameof(Styles))] string style)
        {
            (long xp, long defence, long gold, int health, int enemy, long taken, long potions, int wins) Fight(bool clicks)
            {
                var session = New();
                var (a, b) = (database.FindItem(Held(session, style)), Other(session, style, i => i.IsTwoHanded() || style != "melee"));
                var types = style == "magic" ? new[] { session.Combat.Element, CombatDamageType.Ice } : new[] { session.Combat.ArrowPoints, CombatDamageType.Blunt };
                string potion = session.Combat.GetEquippedItemId("combat", EquipmentSlot.Potion);
                Start(session, style, "cinder_ram");
                UnityEngine.Random.InitState(11);
                int wins = 0;
                session.Combat.EnemyDefeated += _ => wins++;
                for (int i = 0; i < 6000; i++)
                {
                    if (clicks)
                    {
                        var luck = UnityEngine.Random.state;
                        Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, b), session.Combat.LastMessage);
                        if (style != "melee") session.Combat.ChooseType(types[1]);
                        _ = session.Combat.SurvivalText;
                        Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, a), session.Combat.LastMessage);
                        if (style != "melee") session.Combat.ChooseType(types[0]);
                        UnityEngine.Random.state = luck; // the forecast tries runs out
                    }
                    session.Combat.Tick(.1f);
                }
                return (session.Skills.GetXp(style), session.Skills.GetXp("defence"), session.Gold, session.Combat.PlayerHealth, session.Combat.EnemyHealth, session.Combat.DamageTaken, session.Inventory.Count(potion ?? ""), wins);
            }
            Assert.AreEqual(Fight(false), Fight(true));
        }

        /// <summary>Nor does another weapon for every enemy: who changes each time is between the two, and never quicker than with the better one.</summary>
        [Test]
        public void AnotherWeaponForEachEnemyIsNeverQuickerThanTheBetterOne()
        {
            double Wins(int which) // 0 and 1: that weapon all the time, 2: another one for each enemy
            {
                var session = New();
                session.Inventory.Set("fire_rune", 1000000);
                var wand = database.GearFor("magic", EquipmentSlot.Tool).Where(i => i.IsWand() && i.CombatPower > 0 && i.RequiredSkillLevel <= 60).OrderByDescending(GearPath.Worth).First();
                var staff = database.GearFor("magic", EquipmentSlot.Tool).Where(i => i.IsStaff() && i.CombatPower > 0 && i.RequiredSkillLevel <= 60).OrderByDescending(GearPath.Worth).First();
                foreach (var item in new[] { wand, staff }) session.Inventory.Set(item.Id, 1);
                Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, which == 1 ? staff : wand) || Held(session, "magic") == (which == 1 ? staff : wand).Id, session.Combat.LastMessage);
                Start(session, "magic", "cinder_ram");
                UnityEngine.Random.InitState(3);
                int wins = 0;
                session.Combat.EnemyDefeated += _ => { wins++; };
                for (int i = 0; i < 72000; i++)
                {
                    if (which == 2 && session.Combat.NextWeapon("magic") == null) session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, Held(session, "magic") == wand.Id ? staff : wand);
                    session.Combat.Tick(.1f);
                }
                return wins;
            }
            Assert.Less(Wins(2), Math.Max(Wins(0), Wins(1)) * 1.03);
        }

        [Test]
        public void AGearSetPutsWeaponAndShieldOnWithTheNextEnemyAndTheRestAtOnce()
        {
            var session = New();
            var combat = session.Combat;
            string sword = Held(session, "melee"), shield = Held(session, "defence");
            var great = Other(session, "melee", i => i.IsGreatsword());
            var helmet = Other(session, "melee", null, EquipmentSlot.Helmet);
            var first = session.GearSets.SaveNew("melee");
            foreach (var piece in new[] { great, helmet }) Assert.IsTrue(combat.TryEquipItem("melee", piece.EquipmentSlot, piece), combat.LastMessage);
            var second = session.GearSets.SaveNew("melee");
            Assert.IsTrue(session.GearSets.Wear(first).Complete);
            Start(session, "melee");
            var report = session.GearSets.Wear(second);
            Assert.IsTrue(report.Complete, report.Text);
            StringAssert.StartsWith($"You now wear {second.Name}. {great.DisplayName} from the next enemy on.", report.Text);
            Assert.AreEqual((sword, shield, helmet.Id), (Held(session, "melee"), Held(session, "defence"), combat.GetEquippedItemId("melee", EquipmentSlot.Helmet)));
            Assert.IsTrue(session.GearSets.IsWorn(second) && !session.GearSets.IsWorn(first));
            Assert.AreEqual($"You already wear {second.Name}.", session.GearSets.Wear(second).Text);
            NextEnemy(session);
            Assert.AreEqual((great.Id, (string)null), (Held(session, "melee"), Held(session, "defence")));
            report = session.GearSets.Wear(first);
            Assert.IsTrue(report.Complete, report.Text);
            NextEnemy(session);
            Assert.AreEqual((sword, shield), (Held(session, "melee"), Held(session, "defence")));
        }

        [Test]
        public void TheBetterGearOfTheBankGoesTheSameWay()
        {
            var session = New();
            foreach (var worse in database.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.CombatPower > 0).OrderBy(GearPath.Worth).Take(1))
            {
                session.Inventory.Set(worse.Id, 1);
                Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, worse), session.Combat.LastMessage);
            }
            string held = Held(session, "ranged");
            Start(session, "ranged");
            GearPiece Weapon() => GearPath.For(session, database, "ranged")[0];
            Assert.AreEqual((held, GearStep.Wear), (Weapon().Worn.Id, Weapon().Step));
            var other = Weapon().Next;
            Assert.AreEqual(1, BetterGear.Wear(session, new[] { new GearSwap { Skill = database.Get("ranged"), Slot = EquipmentSlot.Tool, New = other } }));
            Assert.AreEqual((held, other), (Held(session, "ranged"), session.Combat.NextWeapon("ranged")));
            Assert.AreEqual((other, false), (Weapon().Worn, Weapon().Step == GearStep.Wear), "nobody asks for it again");
        }
    }
}
