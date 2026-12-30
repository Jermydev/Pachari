using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Every normal spell of a wand takes one rune of the chosen element and one of a staff takes two, the best that the level allows first. Another element is never used. Without any a mage casts weak
    /// spells: half the damage and no element. The rule is the one of the arrows (ArrowTests); how strong a mage is beside the others stands in ClassBalanceTests.
    /// </summary>
    public class RuneTests
    {
        private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<string> DungeonIds => Database().Dungeons.Select(d => d.Id);
        private static CombatEnemyDefinition Foe(int level, params (CombatDamageType, int)[] weak) => new("even", "Even", level, 1000, 10, 5, 10, CombatDamageType.Neutral, 3, 1, null, null, false, new WeakSpot(weak));
        private static string Id(CombatDamageType element, int grade) => $"rune_{DamageWords.Of(element)}_{grade}";

        /// <summary>A mage of this level with these runes and no others.</summary>
        private static GameSession Mage(int level, params (string id, long count)[] runes)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (string old in session.Inventory.Slots.Where(id => db.FindItem(id)?.IsRune == true).ToList()) session.Inventory.Set(old, 0);
            foreach (var (id, count) in runes) session.Inventory.Set(id, count);
            foreach (string id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id))) session.Combat.Records[id] = 1000;
            foreach (var dungeon in db.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            return session;
        }

        private static string Fight(GameSession session, string enemy)
        {
            var area = Database().CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemy));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == enemy), "magic"), session.Combat.LastMessage);
            return enemy;
        }

        // ---- The runes ----

        [Test]
        public void SixElementsHaveSixGradesAndEachAddsFourPercentMore()
        {
            var db = Database();
            var runes = db.AllItems.Where(i => i.IsRune).ToList();
            Assert.AreEqual(36, runes.Count);
            Assert.AreEqual(36, runes.Select(r => r.Icon).Distinct().Count(), "each one has a picture of its own");
            foreach (var element in DamageTypes.Elements)
                for (int grade = 1; grade <= 6; grade++)
                {
                    var rune = db.FindItem(Id(element, grade));
                    Assert.IsNotNull(rune, Id(element, grade));
                    Assert.AreEqual((element, "magic", EquipmentSlot.Ammo, (grade - 1) * 4), (rune.RuneElement, rune.EquipmentSkillId, rune.EquipmentSlot, rune.AmmoDamagePercent), rune.Id);
                    Assert.AreEqual(AmmoWords.RuneName(element, grade), rune.DisplayName, "the names stand in AmmoWords only");
                    Assert.IsNotNull(rune.Icon, rune.Id);
                    Assert.IsFalse(rune.IsBoltAmmo);
                }
        }

        /// <summary>The owner's levels: at first only fire, then an element every second level, and about ten levels later the next grade, again one after the other.</summary>
        [Test]
        public void TheElementsOpenTheirGradesOneAfterTheOther()
        {
            var db = Database();
            var order = new[] { CombatDamageType.Fire, CombatDamageType.Water, CombatDamageType.Ice, CombatDamageType.Earth, CombatDamageType.Lightning, CombatDamageType.Wind };
            var levels = new[] { "1 3 5 7 9 11", "20 21 23 24 26 27", "37 38 40 41 43 44", "54 55 57 58 60 61", "71 72 74 75 77 78", "88 89 91 92 94 95" };
            for (int grade = 1; grade <= 6; grade++)
                Assert.AreEqual(levels[grade - 1], string.Join(" ", order.Select(e => db.FindItem(Id(e, grade)).RequiredSkillLevel)), $"grade {grade}");
        }

        /// <summary>An element above the level can't be taken: nothing would happen with it. Its button says when it opens.</summary>
        [Test]
        public void AnElementOpensWithItsFirstRune()
        {
            var session = Mage(8, ("rune_fire_1", 40), ("rune_lightning_1", 40));
            var combat = session.Combat;
            Assert.AreEqual("True True True True False False", string.Join(" ", new[] { CombatDamageType.Fire, CombatDamageType.Water, CombatDamageType.Ice, CombatDamageType.Earth, CombatDamageType.Lightning, CombatDamageType.Wind }.Select(combat.IsOpen)));
            Assert.IsFalse(combat.ChooseType(CombatDamageType.Lightning));
            Assert.AreEqual((CombatDamageType.Fire, "Lightning opens at Mage level 9."), (combat.Element, combat.LastMessage));
            Assert.AreEqual("Mage level 9 and lightning runes", combat.NeededFor("magic", CombatDamageType.Lightning));
            var picker = new DamageTypePicker();
            picker.Refresh(combat, "magic");
            var button = picker.Q<Button>("element-lightning");
            StringAssert.Contains(">level 9<", button.text);
            Assert.AreEqual((false, "Lightning opens at Mage level 9."), (button.enabledSelf, button.tooltip));
            Assert.IsTrue(picker.Q<Button>("element-earth").enabledSelf);
            session.Skills.SetXp("magic", XpTable.XpForLevel(9));
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Lightning));
            Assert.AreEqual("rune_lightning_1", combat.AmmoFor("magic").Id);
        }

        /// <summary>With the same staff or wand and the same runes a level more is never a weaker hit, although the mage's own part grows smaller while the runes grow better.</summary>
        [Test]
        public void ALevelMoreNeverMakesAMageWeaker()
        {
            var db = Database();
            foreach (bool wand in new[] { false, true })
                for (int level = wand ? 10 : 1; level < 99; level++)
                {
                    var session = MageWeaponTests.Mage(db, level, wand);
                    foreach (int armour in new[] { 0, 3, 10, 30 })
                    {
                        var foe = new CombatEnemyDefinition("even", "Even", level, 1000, 10, armour, armour, CombatDamageType.Neutral, 3, 1, null);
                        double now = session.Combat.RaidHit(foe, "magic");
                        session.Skills.SetXp("magic", XpTable.XpForLevel(level + 1));
                        Assert.GreaterOrEqual(session.Combat.RaidHit(foe, "magic"), now, $"from level {level} to the next, ward {armour}, {(wand ? "wand" : "staff")}");
                        session.Skills.SetXp("magic", XpTable.XpForLevel(level));
                    }
                }
        }

        // ---- What a spell takes ----

        [TestCase("oak_staff", 15)]
        [TestCase("oak_wand", 30)]
        public void ASpellOfAStaffTakesTwoRunesAndOneOfAWandTakesOneAndThenTheyAreWeak(string weapon, int spells)
        {
            var session = Mage(30, ("rune_fire_2", 30));
            session.Equipment.DestroyEquipped("magic", EquipmentSlot.Tool);
            Assert.IsTrue(session.Equipment.Restore("magic", EquipmentSlot.Tool, weapon, Database(), 30));
            Fight(session, "cave_troll");
            int casts = 0;
            ItemDefinition last = null;
            session.Combat.Hit += mine => { if (mine && last == null) casts++; };
            session.Combat.Missed += () => { if (last == null) casts++; };
            session.Combat.AmmoOut += ammo => last = ammo;
            for (int i = 0; i < 400 && session.Inventory.Count("rune_fire_2") > 0; i++) session.Combat.Tick(.5f);
            Assert.AreEqual((0L, spells, "rune_fire_2"), (session.Inventory.Count("rune_fire_2"), casts, last?.Id));
            Assert.IsTrue(session.Combat.IsMakeshift("magic"));
        }

        [Test]
        public void WithoutRunesASpellIsWeakAndHasNoElement()
        {
            double weakest = Mage(60, ("rune_fire_1", 5)).Combat.RaidHit(Foe(60), "magic");
            for (int grade = 2; grade <= 4; grade++)
                Assert.AreEqual(1 + (grade - 1) * .04, Mage(60, (Id(CombatDamageType.Fire, grade), 5)).Combat.RaidHit(Foe(60), "magic") / weakest, .015, $"grade {grade}");
            foreach (var (what, session) in new[]
                     { ("none", Mage(60)), ("another element", Mage(60, ("rune_water_3", 500))), ("a level too low", Mage(60, ("rune_fire_5", 500))), ("arrows only", Mage(60, ("wood_arrow", 500))) })
            {
                var combat = session.Combat;
                Assert.AreEqual(weakest / 2, combat.RaidHit(Foe(60), "magic"), 1, what);
                Assert.AreEqual((true, "Weak spell", CombatDamageType.Neutral, 0L), (combat.IsMakeshift("magic"), combat.MakeshiftName("magic"), combat.DamageTypeOf("magic"), combat.AmmoHeld("magic")), what);
                Assert.AreEqual(0, combat.WeakBonus(Foe(60, (CombatDamageType.Fire, 30)), "magic"), what);
                Assert.IsFalse(combat.IsMakeshift("ranged") || combat.IsMakeshift("melee"), what);
                Assert.AreEqual(CombatDamageType.Fire, combat.Element, "the choice stays");
            }
            Assert.AreEqual(("Fire", "No element, without fire runes"), (Mage(60, ("rune_fire_1", 5)).Combat.HitText("magic"), Mage(60).Combat.HitText("magic")));
            Assert.AreEqual(30, Mage(60, ("rune_fire_1", 5)).Combat.WeakBonus(Foe(60, (CombatDamageType.Fire, 30)), "magic"));
        }

        [Test]
        public void TheBestOfTheElementGoFirstAndNoOtherElementIsEverUsed()
        {
            var session = Mage(55, ("rune_fire_1", 7), ("rune_fire_4", 7), ("rune_fire_3", 7), ("rune_fire_5", 7), ("rune_water_3", 9), ("rune_water_4", 9));
            var combat = session.Combat;
            string InOrder() => string.Join(" ", combat.AmmoInOrder("magic").Select(a => a.ammo.Id));
            Assert.AreEqual("rune_fire_4 rune_fire_3 rune_fire_1", InOrder(), "the fifth needs level 71");
            Assert.AreEqual((21L, 21L, 18L, 0L), (combat.AmmoHeld("magic"), combat.RunesHeld(CombatDamageType.Fire), combat.RunesHeld(CombatDamageType.Water), combat.RunesHeld(CombatDamageType.Wind)));
            session.Inventory.Marks.SetLocked("rune_fire_4", true);
            Assert.AreEqual("rune_fire_3 rune_fire_1", InOrder(), "locked ones are kept");
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Water));
            Assert.AreEqual("rune_water_4 rune_water_3", InOrder());
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Wind));
            Assert.AreEqual(("", "Your spells are wind now. You have no wind runes."), (InOrder(), combat.LastMessage));
            session.Skills.SetXp("magic", XpTable.XpForLevel(54));
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Water));
            Assert.AreEqual("rune_water_3", InOrder(), "the fourth needs level 55");
        }

        /// <summary>A rune in the bank is not put on. A click on it takes its element.</summary>
        [Test]
        public void ARuneFromTheBankChoosesItsElement()
        {
            var db = Database();
            var session = Mage(30, ("rune_ice_2", 40), ("rune_fire_1", 40));
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Ammo, db.FindItem("rune_ice_2")));
            Assert.AreEqual((CombatDamageType.Ice, 40L, "rune_ice_2"), (session.Combat.Element, session.Inventory.Count("rune_ice_2"), session.Combat.AmmoFor("magic").Id));
            Assert.IsTrue(string.IsNullOrEmpty(session.Equipment.GetItemId("magic", EquipmentSlot.Ammo)));
            Assert.IsTrue(session.IsInUse("rune_ice_2"));
            Assert.IsFalse(session.IsInUse("rune_fire_1"));
            Fight(session, "goblin_scout");
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Ammo, db.FindItem("rune_fire_1")), session.Combat.LastMessage);
            Assert.AreEqual((CombatDamageType.Ice, CombatDamageType.Fire), (session.Combat.Element, session.Combat.NextType("magic").GetValueOrDefault()), "in a fight it waits for the next enemy");
            session.Combat.Stop();
            Assert.AreEqual(CombatDamageType.Fire, session.Combat.Element);
        }

        // ---- Forecasts ----

        /// <summary>Potions for days but runes for a few runs: the runs go on with weak spells, until the mage falls.</summary>
        [Test] public void TheRunsGoOnWhenTheRunesAreGone() => Cases.Run(this);
        private void TheRunsGoOnWhenTheRunesAreGone([ValueSource(nameof(DungeonIds))] string id)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == id);
            string rune = db.AllItems.Where(i => i.IsRune && i.RuneElement == CombatDamageType.Fire && i.RequiredSkillLevel <= dungeon.RecommendedLevel).OrderByDescending(i => i.AmmoDamagePercent).First().Id;
            var session = Mage(dungeon.RecommendedLevel, (rune, 1_000_000));
            DungeonSimulation.Open(session, id);
            Assert.IsTrue(session.Combat.PlayOut(dungeon, "magic", db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), null, out long worst).CanFinish);
            session.Inventory.Set(rune, worst * 4);
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "magic"), session.Combat.LastMessage);
            UnityEngine.Random.InitState(1);
            var fight = session.ApplyOfflineProgress(T0, T0.AddHours(12)).Fight;
            Assert.That(fight.Stop, Is.EqualTo(CombatAwayStop.Defeated).Or.EqualTo(CombatAwayStop.StillFighting), $"after {fight.Runs} runs");
            Assert.AreEqual(fight.Stop == CombatAwayStop.StillFighting, session.Combat.IsActive);
            Assert.AreEqual(0, session.Inventory.Count(rune), $"after {fight.Runs} runs: the runes are used up first");
            Assert.GreaterOrEqual(fight.Runs, 2, "some runs were done");
        }

        [Test]
        public void TheCardAndTheTimesCountTheRunes()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            GameSession Before(long runes)
            {
                var session = Mage(dungeon.RecommendedLevel, ("rune_fire_1", 1_000_000));
                DungeonSimulation.Open(session, dungeon.Id);
                session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), session.Combat.NeedOf(dungeon, "magic").Potions); // just enough for whoever has runes
                session.Inventory.Set("rune_fire_1", runes);
                return session;
            }
            Assert.IsTrue(Before(1_000_000).Combat.WhatToBring(dungeon, "magic").isReady);
            Assert.AreEqual(("Your fire runes will not last for this dungeon. Bring more: without them you do half the damage.", false), Before(30).Combat.WhatToBring(dungeon, "magic"));
            Assert.AreEqual(("Do not go in there like this: you have no fire runes, so you do half the damage.", false), Before(0).Combat.WhatToBring(dungeon, "magic"));

            var enemy = db.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "cave_troll");
            Supply Runes(params (string, long)[] held) => Mage(40, held).Combat.SuppliesFor(enemy, null, "magic")[1];
            Assert.AreEqual("Runes: none", Runes().Line);
            StringAssert.IsMatch(@"^Runes: about (\d+h )?\d+m \d+s$", Runes(("rune_fire_1", 1000)).Line);
            Assert.AreEqual(2, Runes(("rune_fire_1", 1000), ("rune_fire_2", 1000)).Seconds / Runes(("rune_fire_1", 1000)).Seconds, .1, "all of the element count");
            Assert.AreEqual(Runes(("rune_fire_1", 1000)).Seconds, Runes(("rune_fire_1", 1000), ("rune_wind_2", 1000)).Seconds, .01, "no other element does");
        }

        /// <summary>As with arrows (ArrowTests): whoever is prepared all the same reads in the colour of a warning that the runes run out.</summary>
        [Test]
        public void RunesThatRunOutStandAsAWarningOnAGreenCard()
        {
            var dungeon = Database().Dungeons.Single(d => d.Id == "frostbound_crypt");
            string[] Card(params (string, long)[] runes)
            {
                var session = Mage(dungeon.RecommendedLevel, runes);
                DungeonSimulation.Open(session, dungeon.Id);
                var (text, isReady) = session.Combat.WhatToBring(dungeon, "magic");
                Assert.IsTrue(isReady, text);
                return SupplyIconTests.Said(session.Combat, dungeon, "magic", text);
            }
            Assert.IsFalse(Card(("rune_fire_1", 1_000_000)).Any(line => line.Contains("<color")));
            var few = Card(("rune_fire_1", 30));
            Assert.AreEqual("You look well prepared. <color=#ffb278>But your fire runes will not last for all of it.</color>", few[0]);
            StringAssert.StartsWith("Potions: ", few[1]);
            StringAssert.IsMatch("^<color=#ffb278>Runes: about .*</color>$", few[2]);
            Assert.AreEqual("<color=#ffb278>Runes: none</color>", Card(("rune_water_1", 1_000_000))[2], "of the element that is chosen");
        }

        /// <summary>Said before and really counted: runes for some time against an enemy of the level.</summary>
        [Test]
        public void TheRunesLastAsLongAsItSays()
        {
            foreach (int level in new[] { 10, 40, 75 })
            {
                var db = Database();
                var session = Mage(level, ("rune_fire_1", 800));
                var enemy = db.CombatAreas.Where(a => a.RequiredLevel <= level).SelectMany(a => a.Enemies).Where(e => e.Level <= level - 5).OrderByDescending(e => e.Level).First();
                Fight(session, enemy.Id);
                double said = session.Combat.SuppliesNow[1].Seconds;
                UnityEngine.Random.InitState(4);
                double t = 0;
                for (; t < said * 3 && session.Combat.IsActive && session.Inventory.Count("rune_fire_1") > 0; t += .5)
                {
                    session.Combat.Tick(.5f);
                    foreach (string id in new[] { "magic", "defence" }) session.Skills.SetXp(id, XpTable.XpForLevel(level)); // stronger, they would last longer
                }
                Assert.IsTrue(session.Combat.IsActive, session.Combat.LastMessage);
                Assert.That(t / said, Is.InRange(.9, 1.2), $"level {level}, {enemy.Id}: said {said:0}, lasted {t:0}");
            }
        }

        [Test]
        public void TheTimeAwayTellsWhenTheRunesRanOut()
        {
            var session = Mage(60, ("rune_fire_3", 1000), ("rune_fire_1", 600), ("rune_ice_1", 600));
            Fight(session, "goblin_scout");
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(6));
            CollectionAssert.AreEqual(new[] { ("rune_fire_3", 1000L), ("rune_fire_1", 600L) }, report.Fight.AmmoUsed.Select(a => (a.item.Id, a.quantity)));
            Assert.That(report.Fight.AmmoOutAfter, Is.InRange(800 * 1.5, 800 * 8), "1,600 runes are 800 spells of a staff");
            Assert.AreEqual((CombatAwayStop.StillFighting, 600L), (report.Fight.Stop, session.Inventory.Count("rune_ice_1")));
            var db = Database();
            var story = WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, db.FindItem), new WelcomeStory.Facts { SkillName = id => db.Get(id).DisplayName }).Sentences;
            Assert.AreEqual(1, story.Count(s => s.StartsWith("Your fire runes ran out after ")), string.Join("\n", story));
        }

        // ---- Beginning and update ----

        /// <summary>The owner's rule: nobody gives a mage runes. The first staff or wand only says where they come from, once, and not to who has some.</summary>
        [TestCase("pine_staff", 0, 1)]
        [TestCase("birch_wand", 0, 1)]
        [TestCase("pine_staff", 5, 0)]
        public void TheFirstStaffOrWandSaysOnceWhereRunesComeFrom(string weapon, int runes, int told)
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "New", T0, db);
            int heard = 0;
            void Take(GameSession by)
            {
                by.RunesMissing += () => heard++;
                by.Skills.SetXp("magic", XpTable.XpForLevel(db.FindItem(weapon).RequiredSkillLevel));
                by.Inventory.Add(weapon, 1);
                Assert.IsTrue(by.Combat.TryEquipItem("magic", EquipmentSlot.Tool, db.FindItem(weapon)));
            }
            session.Inventory.Set("rune_fire_1", runes);
            Take(session);
            Assert.AreEqual((told, (long)runes), (heard, session.Inventory.Count("rune_fire_1")));
            session.Inventory.Set("rune_fire_1", 0);
            var again = GameSession.FromSave(0, session.ToSaveData(T0), db);
            Assert.IsFalse(again.LoadNotes.Contains(AmmoWords.FirstRunesHint));
            Assert.IsTrue(again.Combat.TryUnequipItem("magic", EquipmentSlot.Tool));
            Take(again);
            Assert.AreEqual(told, heard, "only once");
        }

        /// <summary>
        /// Nothing in the first fights is lost because a new mage has no runes: with the starter potions and the first staff or wand every enemy up to level 3 is fought for an hour, by
        /// whoever can do it with runes. A weak spell loses little then, half its damage only from level 20 on, and says so.
        /// </summary>
        [Test]
        public void WithoutAnyRunesTheFirstFightsAreWon()
        {
            var db = Database();
            int fights = 0;
            foreach (string weapon in new[] { "pine_staff", "pine_wand" })
                foreach (var area in db.CombatAreas.Where(a => a.RequiredLevel <= 3))
                    foreach (var enemy in area.Enemies.Where(e => e.Level <= 3))
                        for (int luck = 0; luck < 5; luck++)
                        {
                            (double seconds, long wins) Hour(int runes)
                            {
                                var session = GameSession.CreateNew(0, "New", T0, db);
                                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(enemy.Level));
                                foreach (string gate in db.CombatAreas.SelectMany(a => a.Enemies.Select(e => e.Id).Append(a.Id))) session.Combat.Records[gate] = 1000;
                                long before = session.Combat.DefeatedCount(enemy.Id);
                                session.Inventory.Set("rune_fire_1", runes);
                                session.Inventory.Add(weapon, 1);
                                Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, db.FindItem(weapon)));
                                Assert.AreEqual(runes == 0, session.Combat.IsMakeshift("magic"));
                                Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "magic"), session.Combat.LastMessage);
                                UnityEngine.Random.InitState(luck);
                                double seconds = 0;
                                for (; session.Combat.IsActive && seconds < 3600; seconds += .25) session.Combat.Tick(.25f);
                                return (seconds, session.Combat.DefeatedCount(enemy.Id) - before);
                            }
                            var (with, without) = (Hour(1_000_000), Hour(0));
                            if (with.seconds < 3600) continue;
                            fights++;
                            Assert.AreEqual(3600, without.seconds, $"{weapon} fell to {enemy.Id} after {without.seconds / 60:0} min and {without.wins} wins (luck {luck})");
                            Assert.Greater(without.wins, with.wins * .6, $"{weapon}, {enemy.Id}");
                        }
            Assert.GreaterOrEqual(fights, 10, "fights looked at");
            var combat = Mage(3).Combat;
            Assert.AreEqual(.989, combat.MakeshiftShare("magic"), .001);
            Assert.AreEqual("You have no fire runes, so you do less damage.", combat.MakeshiftText("magic"));
            Assert.AreEqual("Weak spells do less damage and have no element.", combat.NoAmmoText("magic").Substring(0, 47));
            Assert.AreEqual((.5f, "You have no fire runes, so you do half the damage."), (Mage(20).Combat.MakeshiftShare("magic"), Mage(20).Combat.MakeshiftText("magic")));
        }

        // As the version with arrows, but without runes, wrote it.
        private static SaveData From35(GameSession session)
        {
            string json = JsonUtility.ToJson(session.ToSaveData(T0));
            foreach (string field in new[] { "runeRuleTold", "runeHintTold" })
            {
                StringAssert.Contains($"\"{field}\"", json);
                json = json.Replace($"\"{field}\"", "\"unknown\"");
            }
            var data = JsonUtility.FromJson<SaveData>(json);
            data.version = 35;
            return data;
        }

        [Test]
        public void TheTimeAwayFromBeforeTheRunesIsPaidAsItWasPlayed()
        {
            var db = Database();
            (int kills, GameSession session) Night(GameSession mage, bool old)
            {
                Fight(mage, "cave_troll");
                var session = GameSession.FromSave(0, old ? From35(mage) : JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(mage.ToSaveData(T0))), db);
                Assert.AreEqual(old, session.LoadNotes.Contains(AmmoWords.RunesNote));
                UnityEngine.Random.InitState(3);
                return (session.ApplyOfflineProgress(T0, T0.AddHours(2)).Fight.Kills, session);
            }
            var before = Night(Mage(40), true);
            Assert.Greater(before.kills, Night(Mage(40), false).kills * 1.4, "spells were free then");
            Assert.AreEqual(1, before.kills / (double)Night(Mage(40, ("rune_fire_2", 100_000), ("rune_fire_3", 100_000)), false).kills, .08, "and as strong as with the runes of the level now, but for the 8% that the third kind adds");
            var updated = before.session;
            Assert.AreEqual((false, true, 0), (updated.Combat.OldRuneRule, updated.Combat.IsMakeshift("magic"), updated.Inventory.Slots.Count(id => db.FindItem(id)?.IsRune == true)), "nothing is given to whoever was a mage before");
            var next = GameSession.FromSave(0, updated.ToSaveData(T0.AddHours(2)), db);
            Assert.IsFalse(next.LoadNotes.Contains(AmmoWords.RunesNote), "told once");
            Assert.IsFalse(next.Combat.OldRuneRule);
            next.Combat.Stop();
            Assert.IsTrue(next.Combat.TryUnequipItem("magic", EquipmentSlot.Tool));
            next.Inventory.Add("pine_staff", 1);
            Assert.IsTrue(next.Combat.TryEquipItem("magic", EquipmentSlot.Tool, db.FindItem("pine_staff")));
            Assert.AreEqual(0, next.Combat.AmmoHeld("magic"), "had a first staff already");
        }

        /// <summary>Whoever plays the version with arrows already keeps that rule: only the runes are new.</summary>
        [Test]
        public void TheArrowsOfAnArcherAreNotFreeAgainWhenTheRunesCome()
        {
            var db = Database();
            var archer = Mage(40);
            archer.Inventory.Set(archer.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), 100);
            var session = GameSession.FromSave(0, From35(archer), db);
            Assert.AreEqual((false, true), (session.Combat.OldArrowRule, session.Combat.OldRuneRule));
            Assert.AreEqual(100, session.Combat.AmmoHeld("ranged"));
            Assert.IsFalse(session.LoadNotes.Contains(GameSession.ArrowsNote));
        }

        [Test]
        public void WhoNeverCastIsNotToldOfTheChangeAndLearnsWhereRunesComeFrom()
        {
            var db = Database();
            var knight = GameSession.CreateNew(0, "Knight", T0, db);
            knight.Skills.SetXp("melee", XpTable.XpForLevel(30));
            var session = GameSession.FromSave(0, From35(knight), db);
            Assert.IsFalse(session.LoadNotes.Contains(AmmoWords.RunesNote));
            Assert.IsFalse(session.LoadNotes.Contains(AmmoWords.FirstRunesHint), "no staff yet");
            int heard = 0;
            session.RunesMissing += () => heard++;
            session.Inventory.Add("pine_staff", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, db.FindItem("pine_staff")));
            Assert.AreEqual((1, 0L), (heard, session.Inventory.Count("rune_fire_1")));

            // With the staff in the hands already, and an element chosen that opens later now: fire it is.
            knight.Inventory.Add("pine_staff", 1);
            Assert.IsTrue(knight.Combat.TryEquipItem("magic", EquipmentSlot.Tool, db.FindItem("pine_staff")));
            knight.Inventory.Set("rune_fire_1", 0);
            knight.Combat.TakeType(CombatDamageType.Water);
            session = GameSession.FromSave(0, From35(knight), db);
            session.ApplyOfflineProgress(T0, T0.AddMinutes(1));
            Assert.AreEqual((CombatDamageType.Fire, 0L, 0L), (session.Combat.Element, session.Inventory.Count("rune_fire_1"), session.Inventory.Count("rune_water_1")));
            Assert.AreEqual(1, session.LoadNotes.Count(n => n == AmmoWords.FirstRunesHint));
        }

        // ---- The shop ----

        [Test]
        public void TheShopSellsTheWeakRunesOfAnElementFromItsLevelOn()
        {
            var db = Database();
            var packs = ShopTabs.Find(db, "magic").Ammo;
            CollectionAssert.AreEquivalent(DamageTypes.Elements.Select(e => Id(e, 1)), packs.Select(o => o.Item.Id));
            var session = GameSession.CreateNew(0, "Buyer", T0, db);
            foreach (var pack in packs)
            {
                int level = pack.Item.RequiredSkillLevel;
                if (level > 1)
                {
                    session.Skills.SetXp("magic", XpTable.XpForLevel(level - 1));
                    session.GiveGold(pack.GoldCost);
                    Assert.IsFalse(session.BuyShopOffer(pack.Item.Id, 1, db), pack.Item.Id);
                    Assert.AreEqual($"{DamageWords.Name(pack.Item.RuneElement)} opens at Mage level {level}.", session.WhyNotSold(pack.Item));
                    session.Skills.SetXp("magic", XpTable.XpForLevel(level));
                }
                Assert.Greater(pack.GoldCost, pack.Item.ValueOf(pack.UnitsPerPurchase), "no gold is made with it");
                session.GiveGold(pack.GoldCost);
                Assert.IsTrue(session.BuyShopOffer(pack.Item.Id, 1, db));
                Assert.AreEqual(pack.UnitsPerPurchase, session.Inventory.Count(pack.Item.Id));
            }
        }

        // ---- "Take my best", and the page ----

        [Test]
        public void TakeMyBestKnowsWhichRunesAreThere()
        {
            var db = Database();
            var watery = Foe(60, (CombatDamageType.Water, 30));
            string Take(GameSession session) => BestWeapon.For(session, db, "magic", watery).Take(session, "magic");
            Assert.AreEqual("You take water. It does the most damage here.", Take(Mage(60, ("rune_fire_3", 9), ("rune_water_1", 9))));
            Assert.AreEqual(BestWeapon.AlreadyText, Take(Mage(60, ("rune_fire_3", 9), ("rune_ice_2", 9))), "no water runes: the best fire is stronger than the lesser ice");
            Assert.AreEqual("You take ice. It does the most damage here.", Take(Mage(60, ("rune_ice_2", 9))));
            Assert.AreEqual(BestWeapon.AlreadyText, Take(Mage(60)), "without any runes the element makes no difference");
            Assert.AreEqual($"Water would {(EnemiesDodge.IsOn ? "be right for it" : "do 30% more")}, but you need water runes for that.", Mage(60, ("rune_fire_3", 9)).Combat.MatchupText(watery, "magic").text);
        }

        /// <summary>Of several right elements the hint names one that there are runes of, even when another one does more. Only without any it names the best one.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheHintNamesAnElementThatThereAreRunesOf(bool dodge)
        {
            bool wasOn = EnemiesDodge.IsOn;
            EnemiesDodge.IsOn = dodge;
            try
            {
                var foe = !dodge ? Foe(60, (CombatDamageType.Fire, 30), (CombatDamageType.Water, 30), (CombatDamageType.Ice, 20))
                    : new CombatEnemyDefinition("even", "Even", 60, 1000, 10, 5, 10, CombatDamageType.Neutral, 3, 1, null, null, false,
                        new WeakSpot(15, new[] { CombatDamageType.Fire, CombatDamageType.Water, CombatDamageType.Ice }, Array.Empty<CombatDamageType>()));
                (CombatDamageType better, string needed) Hint(params (string, long)[] runes)
                {
                    var combat = Mage(60, runes).Combat;
                    combat.TakeType(CombatDamageType.Wind);
                    var better = combat.BetterType(foe, "magic");
                    if (!dodge) StringAssert.Contains($"{better} would do {foe.Spot.Bonus(better.Value)}% more", combat.MatchupText(foe, "magic").text);
                    return (better.Value, combat.NeededFor("magic", better.Value));
                }
                Assert.AreEqual((CombatDamageType.Ice, ""), Hint(("rune_wind_3", 9), ("rune_ice_1", 9)));
                Assert.AreEqual((CombatDamageType.Water, ""), Hint(("rune_wind_3", 9), ("rune_ice_1", 9), ("rune_water_1", 9)));
                Assert.AreEqual((CombatDamageType.Fire, "fire runes"), Hint(("rune_wind_3", 9)));
                Assert.AreEqual((CombatDamageType.Fire, "fire runes"), Hint(("rune_wind_3", 9), ("rune_earth_3", 9)));
            }
            finally { EnemiesDodge.IsOn = wasOn; }
        }

        [Test]
        public void TheButtonsSayHowManyRunesThereAre()
        {
            var session = Mage(60, ("rune_fire_3", 1200), ("rune_fire_1", 40), ("rune_water_1", 7));
            var picker = new DamageTypePicker();
            void Shows(string element, string count, bool none)
            {
                picker.Refresh(session.Combat, "magic");
                var button = picker.Q<Button>("element-" + element);
                StringAssert.StartsWith(DamageWords.Name(Enum.Parse<CombatDamageType>(element, true)) + "\n", button.text);
                StringAssert.Contains($">{count}<", button.text);
                Assert.AreEqual(none, button.ClassListContains("damage-type__none"), element);
            }
            Shows("fire", "1,240", false);
            Shows("water", "7", false);
            Shows("wind", "none", true);
            var note = picker.Q<Label>("damage-type-note");
            Assert.AreEqual(DisplayStyle.None, note.style.display.value);
            session.Combat.ChooseType(CombatDamageType.Wind);
            Shows("wind", "none", true);
            Assert.AreEqual((DisplayStyle.Flex, "Without wind runes your spells have no element."), (note.style.display.value, note.text));
        }

        // ---- With friends ----

        [Test]
        public void TheHostKnowsWhoHasNoRunes()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[2];
            var session = Mage(boss.Level, ("rune_fire_2", 50));
            session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory);
            session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
            double loaded = RaidKit.Of(session).MostDamagePerSecond(db, boss);
            session.Inventory.Set("rune_fire_2", 0);
            session.Inventory.Set("rune_wind_1", 50);
            Assert.Less(RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .55, "only runes of the element count: it can't be changed any more");
            session.Combat.TakeType(CombatDamageType.Wind);
            Assert.AreEqual(1 / 1.04 * loaded, RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .02);
        }

        [Test]
        public void RunesThatRunOutInARaidLeaveWeakSpells()
        {
            var db = Database();
            foreach (var boss in RaidCatalog.Bosses)
            {
                var session = Mage(boss.Level, ("rune_fire_1", 100_000));
                Assert.IsTrue(session.Combat.CanDoAShare(boss, "magic"), $"{boss.Id} with enough runes");
                var me = new RaidFighter(session, db, boss, 1, "magic", new System.Random(1));
                session.Inventory.Set("rune_fire_1", 20); // ten spells of a staff
                var now = new RaidMoment(boss.Foe(0, boss.Level), 1, 0);
                var hits = new List<int>();
                me.Struck += (strike, damage) => { if (strike == RaidStrike.Hit) hits.Add(damage); };
                for (int i = 0; i < 400; i++) me.Tick(.25f, now);
                Assert.AreEqual(0, session.Inventory.Count("rune_fire_1"));
                Assert.Greater(hits.Count, 13);
                Assert.Less(hits.Skip(10).Average(), hits.Take(10).Average() * .75, boss.Id);
            }
        }

        // ---- What is prepared ----
    }
}
