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

namespace Pachari.Tests
{
    /// <summary>"Safe" and "too weak" are one judgement, and it is compared here with nights and runs that are really fought.</summary>
    public class SafeForecastTests
    {
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private const string Large = "large_health_potion", Tiny = "tiny_health_potion", Minor = "minor_health_potion", Small = "small_health_potion", Superior = "superior_health_potion";
        private SkillDatabase database;

        [SetUp]
        public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private ItemDefinition Item(string id) => database.FindItem(id);
        private ItemDefinition[] Kinds => database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToArray();

        /// <summary>A fighter of this level in gear crafted for a lower one, with every land open and only this potion.</summary>
        private GameSession Fighter(int level, int gear, string potion, long count = 1_000_000)
        {
            var session = RaidSimulation.Crafted(database, gear, 0);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
            session.Skills.SetXp("alchemy", XpTable.XpForLevel(99)); // the shop sells them every kind
            Wear(session, potion, count);
            return session;
        }

        private void Wear(GameSession session, string potion, long count)
        {
            session.Inventory.Set(potion, Math.Max(1, count));
            Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, Item(potion), session.Inventory));
            session.Inventory.Set(potion, count);
        }

        private void Fight(GameSession session, string enemyId, string style = "melee")
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemyId));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == enemyId), style), session.Combat.LastMessage);
        }

        // Without the levels a long night brings, so that it stays the fight that was judged.
        private static double HoursUntilTheFall(GameSession session, double most, int level)
        {
            int step = 0;
            double seconds = 0;
            for (; seconds < most * 3600 && session.Combat.IsActive; seconds += 2)
            {
                session.Combat.Tick(2);
                if (++step % 500 == 0) foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            }
            return session.Combat.IsDead ? seconds / 3600 : double.PositiveInfinity;
        }

        /// <summary>For the weakest kind that is called strong enough, nobody falls in many nights. That is where a mistake would show first.</summary>
        [Test] public void WhatIsCalledSafeNeverFalls() => Cases.Run(this);
        private void WhatIsCalledSafeNeverFalls([Values("melee", "ranged", "magic")] string style)
        {
            foreach (var (level, gear) in new[] { (40, 25), (60, 45), (75, 60), (90, 70), (98, 75) })
            {
                var session = Fighter(level, gear, Large);
                var enemy = database.CombatAreas.SelectMany(a => a.Enemies.Where(e => Math.Max(a.RequiredLevel, e.Level) <= level)).OrderByDescending(e => e.Level).First();
                var kind = Kinds.First(k => session.Combat.IsStrongEnough(k, enemy, style));
                foreach (var stronger in Kinds.Where(k => k.HealingAmount > kind.HealingAmount)) Assert.IsTrue(session.Combat.IsStrongEnough(stronger, enemy, style), stronger.Id);
                Wear(session, kind.Id, 1_000_000);
                UnityEngine.Random.InitState(level);
                for (int night = 0; night < 3; night++)
                {
                    Fight(session, enemy.Id, style);
                    Assert.IsFalse(session.Combat.PotionTooWeak);
                    Assert.IsTrue(double.IsInfinity(HoursUntilTheFall(session, 10, level)), $"level {level}, {kind.Id} at {enemy.Id}, night {night}");
                }
            }
        }

        /// <summary>
        /// A mage avoids nothing, so there is no luck in the fight: where blows and potions are worth the same, a single point decides. One like this was called safe
        /// and fell after two hours in one of twelve fights. With one level of Defence more or less the potion is enough.
        /// </summary>
        [Test]
        public void AMageForWhomASinglePointDecidesIsNotCalledSafe()
        {
            var session = Fighter(98, 98, Kinds[0].Id);
            session.Skills.SetXp("defence", XpTable.XpForLevel(83));
            session.Combat.SetStance("magic", Stance.Guard);
            var sentinel = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "star_sentinel");
            Assert.IsFalse(session.Combat.IsStrongEnough(Kinds[0], sentinel, "magic"));
            Assert.IsTrue(session.Combat.IsStrongEnough(Kinds[2], sentinel, "magic"), "a stronger one is");
            foreach (int other in new[] { 82, 84 })
            {
                session.Skills.SetXp("defence", XpTable.XpForLevel(other));
                Assert.IsTrue(session.Combat.IsStrongEnough(Kinds[0], sentinel, "magic"), $"with Defense {other} it is");
            }
        }

        /// <summary>A mage with little Defence: one blow of the Void Stalker takes more than the usual limit, and he once died waiting for it.</summary>
        [Test]
        public void APotionIsDrunkBeforeTheNextBlowCanEndIt()
        {
            var session = Fighter(80, 50, "divine_health_potion");
            session.Skills.SetXp("defence", XpTable.XpForLevel(60));
            int usual = session.Combat.AutoPotionHealth;
            Assert.AreEqual(usual, session.Combat.DrinksBelow, "no fight, no blow");
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "void_stalker");
            Fight(session, enemy.Id, "magic");
            int blow = session.Combat.IncomingDamageFrom(enemy, "magic");
            Assert.Greater(blow, usual, "else it shows nothing");
            Assert.AreEqual(blow + 1, session.Combat.DrinksBelow);
            int lowest = int.MaxValue;
            for (int i = 0; i < 20_000 && session.Combat.IsActive; i++) { session.Combat.Tick(.25f); lowest = Math.Min(lowest, session.Combat.PlayerHealth); }
            Assert.IsTrue(session.Combat.IsActive, $"fell: {session.Combat.LastMessage}");
            Assert.Greater(lowest, 0);
        }

        /// <summary>The same mage goes in hurt: the first blow must not be the end either, in a place and in a dungeon.</summary>
        [Test]
        public void WhoGoesInHurtDrinksUntilTheFirstBlowIsNotTheEnd()
        {
            int shown = 0;
            GameSession Mage(int defence)
            {
                var mage = Fighter(80, 50, "divine_health_potion");
                mage.Skills.SetXp("defence", XpTable.XpForLevel(defence));
                return mage;
            }
            void GoIn(string where, int defence, CombatEnemyDefinition enemy, Func<GameSession, bool> begin)
            {
                shown = 0;
                for (double lost = .5; lost < 1; lost += .03)
                {
                    var save = Mage(defence).ToSaveData(DateTime.UtcNow);
                    (save.healthLost, save.healthUtcTicks) = (lost, DateTime.UtcNow.Ticks);
                    var session = GameSession.FromSave(0, save, database);
                    int blow = session.Combat.IncomingDamageFrom(enemy, "magic"), before = session.Combat.PlayerHealth;
                    Assert.Greater(blow, session.Combat.AutoPotionHealth, where + ": else it shows nothing");
                    Assert.IsTrue(begin(session), $"{where}: {session.Combat.LastMessage}");
                    Assert.Greater(session.Combat.PlayerHealth, blow, $"{where}, began with {before}");
                    if (before > session.Combat.AutoPotionHealth && before <= blow) shown++;
                }
                Assert.Greater(shown, 0, where + ": nobody began between the usual limit and the blow");
            }
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "void_stalker"));
            var stalker = area.Enemies.First(e => e.Id == "void_stalker");
            GoIn("void_stalker", 60, stalker, s => s.Combat.StartAreaCombat(area, stalker, "magic"));
            var (guard, dungeon) = new[] { 60, 45, 30, 15, 1 }.SelectMany(g => database.Dungeons.Where(d => d.RecommendedLevel <= 80).Select(d => (g, d))).FirstOrDefault(x =>
            {
                var mage = Mage(x.g).Combat;
                return mage.IncomingDamageFrom(x.d.Waves[0].Enemy, "magic") is var blow && blow > mage.AutoPotionHealth * 1.2 && blow < mage.PlayerMaximumHealth * .5;
            });
            Assert.IsNotNull(dungeon, "a dungeon whose first enemy hits that hard");
            GoIn(dungeon.Id, guard, dungeon.Waves[0].Enemy, s => s.Combat.StartDungeon(dungeon, "magic"));
        }

        [Test]
        public void WhatIsCalledTooWeakIsTrulyARisk()
        {
            int judged = 0, fell = 0;
            foreach (var (level, gear) in new[] { (40, 25), (60, 45), (75, 60), (90, 70), (98, 75) })
                foreach (var kind in Kinds)
                {
                    var session = Fighter(level, gear, kind.Id);
                    var enemy = database.CombatAreas.SelectMany(a => a.Enemies.Where(e => Math.Max(a.RequiredLevel, e.Level) <= level)).OrderByDescending(e => e.Level).First();
                    double falls = session.Combat.FallsPerHour(kind, enemy, "melee");
                    if (falls < .2) continue; // it would take too many nights to see one
                    judged++;
                    Fight(session, enemy.Id);
                    Assert.IsTrue(session.Combat.PotionTooWeak);
                    UnityEngine.Random.InitState(level);
                    if (HoursUntilTheFall(session, 8 / falls, level) < double.PositiveInfinity) fell++;
                }
            Assert.Greater(judged, 5);
            Assert.Greater(fell, judged * .8, $"{fell} of {judged} fell");
        }

        // The veteran of the play test: old armor at the Abyss Weaver, with twenty thousand Large potions "for 27 hours".
        [Test]
        public void TheFightPageTheBarAndTheShopWarnTogether()
        {
            var session = Fighter(90, 65, Large, 20_000);
            Fight(session, "void_weaver");
            var combat = session.Combat;
            Assert.IsTrue(combat.PotionTooWeak);
            StringAssert.StartsWith("Large Health Potions are too weak here: you can fall at any time.", combat.SurvivalText);
            StringAssert.Contains("too weak", FightOutlook.Line(combat, database, n => $"{n:N0}"));
            Assert.IsTrue(FightOutlook.IsLosing(combat, database));
            Assert.IsFalse(combat.SuitsLastFight(Item(Large)));
            Assert.Less(combat.EstimatedSecondsToFall, 10 * 3600);
            Assert.AreNotEqual("void_weaver", combat.WayToLevel("melee", 91)?.enemy.Id, "the way to a level leads to no such fight");
            session.Inventory.Set(Superior, 5);
            StringAssert.Contains("Put your Superior Health Potions in the potion slot", combat.SurvivalText);
            Wear(session, Superior, 20_000);
            Assert.IsFalse(combat.PotionTooWeak);
            StringAssert.DoesNotContain("weak", combat.SurvivalText);
        }

        [Test]
        public void OneWinIsNotWritten1Wins()
        {
            Assert.AreEqual("1 win", CombatPanel.Wins(1.2));
            Assert.AreEqual("0 wins", CombatPanel.Wins(.2));
            Assert.AreEqual("1,200 wins", CombatPanel.Wins(1200));
        }

        [Test]
        public void ADungeonIsJudgedByItsWorstRunAndByManyRealOnes()
        {
            var ready = Fighter(97, 97, "divine_health_potion");
            var throne = database.Dungeons.First(d => d.Id == "hollow_throne");
            Assert.IsTrue(ready.Combat.IsStrongEnough(Item("divine_health_potion"), throne, "melee"));
            Assert.IsFalse(ready.Combat.IsStrongEnough(Item(Large), throne, "melee"));
            foreach (var dungeon in database.Dungeons)
            {
                var session = RaidSimulation.Crafted(database, Math.Min(99, dungeon.RecommendedLevel + 2), 1000);
                Assert.IsTrue(session.Combat.IsStrongEnough(Item(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), dungeon, "melee"), $"{dungeon.Id}: gear and potion of its level");
            }
        }

        // The two mages of the play test. Their health ran down slowly: nine fights went well, and no night lasted longer than minutes.
        [Test]
        public void AFallThatComesSlowlyIsSeen()
        {
            foreach (var (level, gear, enemyId, potion) in new[] { (77, 40, "blackguard", Tiny), (85, 50, "rift_eye", Tiny) })
            {
                var mage = Fighter(level, gear, potion);
                var enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == enemyId);
                double falls = mage.Combat.FallsPerHour(Item(potion), enemy, "magic");
                Assert.IsFalse(mage.Combat.IsStrongEnough(Item(potion), enemy, "magic"), enemyId);
                UnityEngine.Random.InitState(level);
                double hours = 0;
                for (int i = 0; i < 5; i++) { var again = Fighter(level, gear, potion); Fight(again, enemyId, "magic"); hours += HoursUntilTheFall(again, 10, level) / 5; } // a new one each time: a fall can cost the staff
                Assert.That(hours * falls, Is.InRange(.4, 2.5), $"{enemyId}: {hours * 60:0.0} minutes, {60 / falls:0.0} expected");
            }
        }

        // A weak hit now and then: the health falls by a little more than what comes back, for hundreds of fights.
        [Test]
        public void HealthThatRunsDownForHundredsOfFightsIsTheEndToo()
        {
            var kit = new FallRisk { Health = 300, DrinkAt = 100, Heal = 1, Blow = 5, BlowWhenLow = 5, Recovery = 4, Avoid = 0, Interval = 2, Rest = 3, Fights = new[] { new FightShape { Seconds = 3.5 } } };
            Assert.That(kit.PerHour(), Is.InRange(.5, 3));
            kit.Recovery = 5;
            Assert.AreEqual(0, kit.PerHour(), "all of it comes back");
        }

        /// <summary>
        /// Fighters at the edge: with the weakest potion that is called safe, and in some of them it was not. The length of a fight, the health a special
        /// attack gives back and the potion that has to wait for the next enemy differ from one fight to the next, and an average hid it.
        /// </summary>
        [Test]
        public void TheWeakestPotionThatIsCalledSafeIsSafeAtTheEdgeToo()
        {
            int judged = 0;
            foreach (var (id, level, gear, defence, style, stance) in new[]
            {
                ("thorn_treant", 52, 42, 27, "magic", Stance.Attack), ("mire_toad", 19, 9, 19, "magic", Stance.Guard), ("cave_troll", 27, 27, 7, "magic", Stance.Attack), ("blind_maw", 29, 19, 21, "ranged", Stance.Guard),
                ("reef_marauder", 47, 27, 39, "magic", Stance.Guard), ("tide_guard", 54, 54, 54, "ranged", Stance.Attack), ("thorn_treant", 52, 42, 44, "ranged", Stance.Guard),
                ("moon_stag", 58, 58, 58, "magic", Stance.Guard), ("star_sentinel", 95, 75, 95, "ranged", Stance.HeavyBlows), ("star_sentinel", 99, 79, 91, "ranged", Stance.Attack),
            })
            {
                GameSession Edge(string potion)
                {
                    var session = Fighter(level, gear, potion);
                    session.Skills.SetXp("defence", XpTable.XpForLevel(defence));
                    session.Combat.SetStance(style, stance);
                    return session;
                }
                var enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == id);
                var asked = Edge(Tiny);
                var kind = Kinds.First(k => asked.Combat.IsStrongEnough(k, enemy, style));
                for (int tried = 0; tried < 12; tried++)
                {
                    var session = Edge(kind.Id);
                    UnityEngine.Random.InitState(tried);
                    Fight(session, id, style);
                    float step = tried % 2 == 0 ? .25f : CombatManager.AwayStepSeconds;
                    for (double t = 0; t < 1800 && session.Combat.IsActive; t += step) session.Combat.Tick(step);
                    Assert.IsFalse(session.Combat.IsDead, $"{id}, level {level}, {style} in {stance}: {kind.Id}, try {tried}");
                    judged++;
                }
            }
            Assert.AreEqual(120, judged);
        }

        /// <summary>In the long steps of the time away a potion that got ready between the last blow and the last hit was drunk too late: after the rest, or not at all.</summary>
        [Test]
        public void AwayFromTheGamePotionsAreDrunkAtTheSameMoments()
        {
            // An archer who dodges and lives on the edge: one missed potion shows.
            long Drunk(float step)
            {
                var session = Fighter(30, 30, Minor);
                session.Skills.SetXp("defence", XpTable.XpForLevel(10));
                if (EnemiesDodge.IsOn) session.Combat.ChooseType(CombatDamageType.Blunt); // right for the ram: with Needle points he would fall
                long had = session.Inventory.Count(Minor);
                for (int night = 0; night < 24; night++)
                {
                    UnityEngine.Random.InitState(night);
                    Fight(session, "cinder_ram", "ranged");
                    for (int i = 0; i * step < 3600; i++)
                    {
                        session.Combat.Tick(step);
                        if (i % 100 == 0) foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(id == "defence" ? 10 : 30));
                    }
                    Assert.IsTrue(session.Combat.IsActive, $"steps of {step} s");
                }
                return had - session.Inventory.Count(Minor);
            }
            Assert.That(Drunk(CombatManager.AwayStepSeconds), Is.EqualTo(Drunk(.05f)).Within(3).Percent);
        }

        // The archer of the play test: the card said "Bring 61", and three of four runs were lost.
        [Test]
        public void ADungeonIsTriedOutWithAnotherLuckEachTime()
        {
            var citadel = database.Dungeons.First(d => d.Id == "void_citadel");
            for (int level = 76; level <= 82; level++)
            {
                var archer = Fighter(level, 50, Large);
                archer.Equipment.Unequip("combat", EquipmentSlot.Charm, archer.Inventory); // he had none, and any necklace answers the rule of the Eclipse Queen
                int lost = Enumerable.Range(5000, 40).Count(number => archer.Combat.PlayOut(citadel, "ranged", Item(Large), number, out _).CanFall);
                Assert.That(lost, Is.InRange(2, 39), $"level {level}: no two runs are alike, and here some of them are lost");
                Assert.IsFalse(archer.Combat.IsStrongEnough(Item(Large), citadel, "ranged"), $"level {level}: {lost} of 40 runs are lost");
                StringAssert.StartsWith("Large Health Potions are too weak here", archer.Combat.WhatToBring(citadel, "ranged").text);
            }
        }

        // At the door whoever is hurt drinks until the health is safe, but nobody does between two runs. Every tried run began at the door, so the card called this mage safe,
        // who fell in the third run each time.
        [Test]
        public void TheNextRunIsTriedAsItIsPlayed()
        {
            var hollow = database.Dungeons.First(d => d.Id == "spiritwood_hollow");
            GameSession Mage(string potion)
            {
                var session = Fighter(63, 63, potion);
                session.Combat.TakeType(CombatDamageType.Water);
                return session;
            }
            // Ten hours at most.
            bool Falls(string potion)
            {
                var session = Mage(potion);
                UnityEngine.Random.InitState(5);
                Assert.IsTrue(session.Combat.StartDungeon(hollow, "magic"), session.Combat.LastMessage);
                for (int t = 0; t < 36000 && session.Combat.IsActive; t++)
                {
                    session.Combat.Tick(1);
                    foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(63));
                }
                return !session.Combat.IsActive;
            }
            Assert.IsTrue(Falls(Tiny), "or there is no example any more");
            Assert.IsFalse(Mage(Tiny).Combat.IsStrongEnough(Item(Tiny), hollow, "magic"));
            Assert.IsTrue(Mage(Minor).Combat.IsStrongEnough(Item(Minor), hollow, "magic"));
            Assert.IsFalse(Falls(Minor));
        }

        // A mage has no luck, so the runs were the same every evening: 93 of them went well with this potion, and the next one was the end. None of the 300 that are tried first shows it.
        [Test]
        public void WhatGoesWrongForAMageAfterNinetyRunsIsSeen()
        {
            GameSession Mage(int level, string weapon, CombatDamageType element, string potion)
            {
                var session = Fighter(level, level, potion);
                session.Equipment.Unequip("magic", EquipmentSlot.Tool, session.Inventory);
                Assert.IsTrue(session.Equipment.Restore("magic", EquipmentSlot.Tool, weapon, database, level), weapon);
                session.Combat.TakeType(element);
                return session;
            }
            bool IsStrong(int level, string weapon, string potion, string dungeon, CombatDamageType element = CombatDamageType.Ice) =>
                Mage(level, weapon, element, potion).Combat.IsStrongEnough(Item(potion), database.Dungeons.First(d => d.Id == dungeon), "magic");
            // The runs until the fall, a hundred and fifty at most.
            int Runs(string potion)
            {
                var session = Mage(91, "elderwood_staff", CombatDamageType.Ice, potion);
                UnityEngine.Random.InitState(5);
                Assert.IsTrue(session.Combat.StartDungeon(database.Dungeons.First(d => d.Id == "buried_sun"), "magic"), session.Combat.LastMessage);
                long before = session.Combat.DefeatedCount("buried_sun");
                while (session.Combat.IsActive && session.Combat.DefeatedCount("buried_sun") < before + 150)
                {
                    session.Combat.Tick(1);
                    foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(91));
                }
                return (int)(session.Combat.DefeatedCount("buried_sun") - before);
            }
            Assert.That(Runs(Minor), Is.InRange(50, 149), "or there is no example any more");
            Assert.IsFalse(IsStrong(91, "elderwood_staff", Minor, "buried_sun"));
            Assert.IsTrue(IsStrong(91, "elderwood_staff", Small, "buried_sun"));
            Assert.AreEqual(150, Runs(Small));
            Assert.IsTrue(IsStrong(31, "yew_staff", Minor, "ashen_sanctum", CombatDamageType.Earth), "hardly anything is left there, but always enough");
        }

        // One run with the worst luck cost this knight no potion, so the card called the smallest one strong enough. But the health is not full again before the next run.
        [Test]
        public void ARunThatCostsNoPotionSaysNothingAboutTheNextOne()
        {
            // With enemies that dodge it is another place than without.
            int near = EnemiesDodge.IsOn ? 82 : 63;
            var hollow = database.Dungeons.First(d => d.Id == (EnemiesDodge.IsOn ? "void_citadel" : "spiritwood_hollow"));
            GameSession knight = null;
            RunStart row = null;
            int lost = 0;
            foreach (int level in Enumerable.Range(near - 6, 13).OrderBy(l => Math.Abs(l - near)))
            {
                knight = Fighter(level, level, Tiny);
                Assert.IsTrue(GreatswordTests.TakeUp(knight, database, level), knight.Combat.LastMessage);
                if (!knight.Combat.PlayOut(hollow, "melee", Item(Tiny), null, out _).IsHarmless) continue;
                row = new RunStart { Health = knight.Combat.PlayerMaximumHealth };
                if ((lost = Enumerable.Range(1, 200).Count(number => knight.Combat.PlayOut(hollow, "melee", Item(Tiny), number, out _, row).CanFall)) > 0) break;
            }
            Assert.Greater(lost, 0, "or there is no example any more");
            Assert.IsFalse(knight.Combat.IsStrongEnough(Item(Tiny), hollow, "melee"), $"{lost} of 200 runs are lost");
            // The potion that is called strong enough now is.
            var enough = Kinds.First(k => knight.Combat.IsStrongEnough(k, hollow, "melee"));
            row = new RunStart { Health = knight.Combat.PlayerMaximumHealth };
            Assert.AreEqual(0, Enumerable.Range(1, 200).Count(number => knight.Combat.PlayOut(hollow, "melee", enough, number, out _, row).CanFall), enough.Id);
        }

        // Of a hundred runs none is lost, and still nobody comes through a night: a prepared player never loses, so the card names the next potion.
        [TestCase("frostbound_crypt", 65, Minor)]
        [TestCase("starfall_raid", 93, Tiny)]
        public void AKindThatFailsOnceInAThousandRunsIsNotStrongEnough(string id, int level, string weak)
        {
            var dungeon = database.Dungeons.First(d => d.Id == id);
            var knight = Fighter(level, level, weak);
            int Lost(ItemDefinition potion)
            {
                var row = new RunStart { Health = knight.Combat.PlayerMaximumHealth };
                return Enumerable.Range(1000, 4000).Count(number => knight.Combat.PlayOut(dungeon, "melee", potion, number, out _, row).CanFall);
            }
            int lost = Lost(Item(weak));
            Assert.That(lost, Is.InRange(1, 120), "or it is no example any more");
            Assert.IsFalse(knight.Combat.IsStrongEnough(Item(weak), dungeon, "melee"), $"{lost} of 4,000 runs are lost");
            var enough = Kinds.First(k => knight.Combat.IsStrongEnough(k, dungeon, "melee"));
            Assert.AreEqual(0, Lost(enough), enough.Id);
        }

        // The card on the screen does not wait for all the runs: it asks again with the next picture.
        [TestCase(Tiny, "Tiny Health Potions are too weak here: you can fall at any time. Minor Health Potions are strong enough")] // 32 of 20,000 runs are lost
        [TestCase(Minor, "You look well prepared.")]
        public void TheCardTriesAFewRunsAtATimeAndEndsWithTheSameWords(string potion, string words)
        {
            var cellar = database.Dungeons.First(d => d.Id == "clockwork_cellar");
            var knight = Fighter(54, 41, potion);
            var (text, ready) = knight.Combat.WhatToBringSoon(cellar, "melee", out bool known);
            int looks = 1;
            for (; !known && looks < 1000; looks++)
            {
                Assert.AreEqual(("Trying out how safe you are here…", true), (text, ready));
                (text, ready) = knight.Combat.WhatToBringSoon(cellar, "melee", out known);
            }
            Assert.Greater(looks, 1);
            Assert.AreEqual(Fighter(54, 41, potion).Combat.WhatToBring(cellar, "melee"), (text, ready));
            StringAssert.StartsWith(words, text);
        }

        // ---- What is bought is also drunk ----

        private List<ShopOffer> Sold => ShopCatalog.GetOffers(database).Where(o => o.Category == ShopCatalog.PotionsCategory).ToList();

        [Test]
        public void BoughtPotionsReplaceAKindThatIsTooWeakAndCarryTheNight([Values(true, false)] bool slotFilled)
        {
            var session = Fighter(75, 60, Tiny, 5000);
            Fight(session, "rift_eye");
            if (!slotFilled) session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            session.GiveGold(100_000_000);
            var offer = session.PotionToBuy(Sold);
            Assert.AreNotEqual(Tiny, offer.Item.Id);
            Assert.IsTrue(session.BuyPotions(offer, session.PotionsMissing(offer).Packs, out var inSlot));
            Assert.AreEqual(offer.Item.Id, inSlot.Id);
            Assert.AreEqual(offer.Item.Id, session.Combat.NextPotion.Id, "the strong ones are drunk first");
            Assert.AreEqual(5000, session.Inventory.Count(Tiny));
            UnityEngine.Random.InitState(5);
            var fight = session.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight;
            Assert.AreEqual(CombatAwayStop.StillFighting, fight.Stop);
            Assert.AreEqual(5000, session.Inventory.Count(Tiny));
        }

        [Test]
        public void AKindThatIsStrongEnoughStaysInTheSlot()
        {
            var session = Fighter(75, 75, Superior, 10);
            Fight(session, "rift_eye");
            session.GiveGold(1_000_000);
            Assert.IsTrue(session.BuyPotions(Sold.Single(o => o.Item.Id == Large), 1, out var inSlot));
            Assert.IsNull(inSlot);
            Assert.AreEqual(Superior, session.Combat.NextPotion.Id);
        }


        [Test]
        public void RunAgainTakesTheStrongKindOutOfTheBank()
        {
            var session = Fighter(97, 97, Large, 500);
            session.Inventory.Set("divine_health_potion", 5000);
            var throne = database.Dungeons.First(d => d.Id == "hollow_throne");
            Assert.IsTrue(session.Combat.StartDungeon(throne, "melee"), session.Combat.LastMessage);
            Assert.AreEqual("divine_health_potion", session.Combat.PutStrongPotionIn().Id);
            Assert.IsNull(session.Combat.PutStrongPotionIn(), "nothing left to change");
            var kept = Fighter(97, 97, Large, 500);
            kept.Inventory.Set("divine_health_potion", 5000);
            kept.Inventory.Marks.SetLocked("divine_health_potion", true);
            Assert.IsTrue(kept.Combat.StartDungeon(throne, "melee"));
            Assert.IsNull(kept.Combat.PutStrongPotionIn(), "locked ones are kept");
        }

        // ---- What the screens say before and after ----

        [Test]
        public void TheDungeonCardSaysWhatToBring()
        {
            var throne = database.Dungeons.First(d => d.Id == "hollow_throne");
            const string divine = "divine_health_potion";
            var session = Fighter(97, 97, divine, 5000);
            var (text, ready) = session.Combat.WhatToBring(throne, "melee");
            int need = session.Combat.NeedOf(throne, "melee").Potions;
            Assert.AreEqual(("You look well prepared.", true), (text, ready));
            foreach (var (held, words) in new[] { (need * 9 / 10, "This will be close."), (3, "Do not go in there like this: you have far too few potions.") })
            {
                session.Inventory.Set(divine, held);
                (text, ready) = session.Combat.WhatToBring(throne, "melee");
                StringAssert.StartsWith(words, text);
                Assert.IsFalse(ready);
            }
            Wear(session, Large, 5000);
            StringAssert.StartsWith("Large Health Potions are too weak here", session.Combat.WhatToBring(throne, "melee").text);
            StringAssert.EndsWith("Put your Divine Health Potions in the potion slot.", session.Combat.WhatToBring(throne, "melee").text);
            Assert.IsTrue(session.Combat.StartDungeon(throne, "melee"));
            Assert.IsEmpty(session.Combat.WhyNoOtherRun(throne), "the card warns, but a kind that is too weak stops no run");
            session.Combat.Stop();
            Assert.AreEqual(("You are stronger than everything in there.", true), session.Combat.WhatToBring(database.Dungeons[0], "melee"));
        }

        [Test]
        public void AfterAFallTheWeakOnesThatAreLeftAreNamed()
        {
            const string minor = "minor_health_potion";
            var session = Fighter(90, 65, Superior, 200);
            session.Inventory.Set(minor, 432);
            Fight(session, "void_weaver");
            UnityEngine.Random.InitState(2);
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(10));
            Assert.AreEqual(CombatAwayStop.Defeated, report.Fight.Stop);
            session.Inventory.Set(minor, 40);
            Assert.AreEqual(minor, session.Combat.OnlyWeakPotion.Id);
            Assert.IsTrue(FallAdvice.NeedsPotions(session));
            Assert.IsFalse(FallAdvice.NoPotions(session));
            string story = string.Join(" ", WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem),
                new WelcomeStory.Facts { WeakPotion = session.Combat.OnlyWeakPotion }).Sentences);
            StringAssert.Contains("your Superior Health Potions were used up, and the Minor Health Potions you have left are too weak there. You lost nothing.", story);
            session.Inventory.Set(Superior, 5);
            Assert.IsNull(session.Combat.OnlyWeakPotion);
        }

        [Test]
        public void AKindTooWeakForARaidBossIsNamed()
        {
            var duskwyrm = RaidCatalog.Bosses.First(b => b.Name == "Duskwyrm");
            var session = Fighter(99, 99, Large);
            foreach (string style in RaidFighter.Styles) Assert.IsTrue(session.Combat.IsStrongEnoughInGroup(Item("divine_health_potion"), duskwyrm, style, 2), style);
            Assert.IsFalse(Fighter(99, 40, Large).Combat.IsStrongEnoughInGroup(Item(Large), duskwyrm, "melee", 2));
        }
    }
}
