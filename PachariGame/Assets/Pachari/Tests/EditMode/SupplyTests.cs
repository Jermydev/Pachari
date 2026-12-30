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
    /// <summary>How long the potions and the arrows last: the time that is shown is about the time it really takes, and it runs down calmly.</summary>
    public class SupplyTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static readonly string[] Styles = RaidFighter.Styles;

        private UnityEngine.Random.State luck;
        [SetUp] public void KeepLuck() { luck = UnityEngine.Random.state; UnityEngine.Random.InitState(11); }
        [TearDown] public void GiveLuckBack() => UnityEngine.Random.state = luck;

        // Somebody of this level with the hardest enemy of it, the weakest potion that is strong enough there, and so many of them.
        private static (GameSession session, CombatAreaDefinition area, CombatEnemyDefinition enemy, ItemDefinition potion) Fight(string style, int level, long potions, long arrows = 100_000)
        {
            var db = Database();
            var session = FightClimb.Fighter(db, level, level - 5);
            var (area, enemy) = db.CombatAreas.Where(a => a.RequiredLevel <= level).SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.Level <= level).OrderByDescending(x => x.e.Level).First();
            var kinds = db.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToList();
            foreach (var kind in kinds) session.Inventory.Set(kind.Id, 0);
            var potion = kinds.First(p => session.Combat.IsStrongEnough(p, enemy, style));
            Assert.IsTrue(session.Equipment.Restore("combat", EquipmentSlot.Potion, potion.Id, db, 99));
            session.Inventory.Set(potion.Id, potions);
            if (session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo) is { } ammo) session.Inventory.Set(ammo, arrows);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
            return (session, area, enemy, potion);
        }

        private static void StayAt(GameSession session, int level)
        {
            foreach (string id in Styles) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            session.Skills.SetXp("defence", XpTable.XpForLevel(level - 5));
        }

        [Test]
        public void TheTimeIsAboutWhatTheyReallyLast()
        {
            var off = new List<string>();
            foreach (int level in new[] { 20, 60, 99 })
                foreach (string style in Styles)
                {
                    var (session, _, enemy, potion) = Fight(style, level, 120);
                    var said = session.Combat.SuppliesNow[0];
                    bool never = said.Seconds > 24 * 3600;
                    int limit = never ? 3600 : (int)(said.Seconds * 3), t = 0;
                    for (; t < limit && session.Combat.IsActive && session.Inventory.Count(potion.Id) > 0; t++)
                    {
                        session.Combat.Tick(1f);
                        if (t % 60 == 0) StayAt(session, level);
                    }
                    string what = $"{level} {style}, {enemy.Id}: said {said.Line}, was {Supply.Time(t)}, {session.Inventory.Count(potion.Id)} left";
                    if (never ? session.Inventory.Count(potion.Id) < 115 : t < said.Seconds * .75 || t > said.Seconds * 1.8) off.Add(what);
                }
            Assert.IsEmpty(off);
        }

        /// <summary>The page asks with every picture. Within a second it gets the same answer without a new count, but more potions are seen at once.</summary>
        [Test]
        public void BetweenTwoLooksNothingIsCountedAgain()
        {
            foreach (string style in Styles)
            {
                var (session, _, _, potion) = Fight(style, 60, 120);
                var combat = session.Combat;
                var first = combat.SuppliesNow;
                combat.Tick(.02f);
                Assert.AreSame(first, combat.SuppliesNow, style);
                session.Inventory.Add(potion.Id, 5000);
                Assert.AreNotSame(first, combat.SuppliesNow, style);
                Assert.GreaterOrEqual(combat.SuppliesNow[0].Seconds, first[0].Seconds, style);
                var more = combat.SuppliesNow;
                for (int i = 0; i < 12; i++) combat.Tick(.1f);
                Assert.AreNotSame(more, combat.SuppliesNow, style + " a second later");
            }
        }

        /// <summary>New gear in the middle of a fight: the times stay for a moment and then they are the new ones. There is never no line at all.</summary>
        [Test]
        public void NewGearInAFightIsCountedAfterAMoment()
        {
            foreach (string style in Styles)
            {
                var (session, _, enemy, _) = Fight(style, 99, 400);
                var combat = session.Combat;
                foreach (var kind in Database().HealingItems.Where(i => i.Id.EndsWith("_health_potion"))) session.Inventory.Add(kind.Id, 50); // all of them have to be worked out
                combat.Tick(.02f);
                double before = combat.SuppliesNow[0].Seconds;
                Assert.IsTrue(combat.TryUnequipItem(style, EquipmentSlot.Chest), style);
                for (int i = 0; i < 120; i++)
                {
                    combat.Tick(1 / 60f);
                    Assert.IsNotEmpty(combat.SuppliesNow, $"{style}, picture {i}");
                }
                double shown = combat.SuppliesNow[0].Seconds, right = combat.SuppliesFor(enemy, null, style, Math.Max(1, combat.PlayerHealth))[0].Seconds;
                Assert.Less(shown, before * .95, style);
                Assert.AreEqual(right, shown, Math.Max(60, right * .25), style);
            }
        }

        /// <summary>A line that works out the time to the fall once says the same as one that works it out for each of its numbers.</summary>
        [Test]
        public void NumbersReadAtOnceAreTheSame()
        {
            foreach (int level in new[] { 20, 60, 99 })
                foreach (string style in Styles)
                    foreach (int potions in new[] { 0, 3, 500 })
                    {
                        var (session, _, _, _) = Fight(style, level, potions, potions * 4);
                        var combat = session.Combat;
                        for (int round = 0; round < 6 && combat.IsActive; round++)
                        {
                            string Read() => $"{combat.EstimatedSecondsToFall:R} {combat.EstimatedKillsPerHour:R} {combat.EstimatedXpPerHour(style):R} {combat.EstimatedXpPerHour("defence"):R} {combat.SurvivalText} {combat.EstimatedSecondsToFall:R}";
                            string each = Read(), once = combat.ReadAtOnce(Read), again = combat.ReadAtOnce(() => combat.ReadAtOnce(Read));
                            Assert.AreEqual(each, once, $"{level} {style} {potions} potions, round {round}");
                            Assert.AreEqual(each, again);
                            combat.Tick(2f); // other health, other numbers
                        }
                    }
        }

        // An archer with some of three kinds of arrows, and three kinds of potions that are drunk one after the other.
        private static GameSession WithSeveralKinds(int level)
        {
            var db = Database();
            var (session, _, _, potion) = Fight("ranged", level, 300, 2000);
            string worn = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
            foreach (var other in db.GearFor("ranged", EquipmentSlot.Ammo).Where(i => i.IsAmmo && i.Id != worn && i.AmmoFitsWeapon(db.FindItem(session.Equipment.GetItemId("ranged", EquipmentSlot.Tool)))
                && i.RequiredSkillLevel <= level).OrderByDescending(i => i.RequiredSkillLevel).Take(2)) session.Inventory.Set(other.Id, 2000);
            foreach (var other in db.HealingItems.Where(i => i.Id.EndsWith("_health_potion") && i != potion).OrderByDescending(i => i.HealingAmount).Take(2)) session.Inventory.Set(other.Id, 300);
            Assert.AreEqual(3, session.Combat.AmmoInOrder("ranged").Count);
            return session;
        }

        /// <summary>The line of the fight asks for one kind of arrows after the other, four times a second. What was worked out for one stays while the others are asked for.</summary>
        [Test]
        public void SeveralKindsOfArrowsAreWorkedOutOnlyOnce()
        {
            foreach (int level in new[] { 60, 95 })
            {
                var combat = WithSeveralKinds(level).Combat;
                int Worked() => ((System.Collections.ICollection)typeof(CombatManager).GetField("risks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(combat)).Count;
                double first = combat.EstimatedSecondsToFall;
                int worked = Worked();
                for (int i = 0; i < 3; i++) Assert.AreEqual(first, combat.EstimatedSecondsToFall);
                Assert.AreEqual(worked, Worked(), $"level {level}: worked out again");
            }
        }

        /// <summary>A line that may wait gets the same words in the end, and what is shown meanwhile is not spoiled. Also on a PC that has next to no time for it.</summary>
        [Test]
        public void ALineThatWaitsSaysTheSameInTheEnd()
        {
            foreach (int level in new[] { 60, 95 })
            {
                var session = WithSeveralKinds(level);
                var combat = session.Combat;
                string Read() => $"{combat.EstimatedSecondsToFall:R} {combat.EstimatedXpPerHour("ranged"):R} {combat.PotionTooWeak} {combat.SurvivalText}";
                var times = combat.SuppliesNow;
                session.Skills.SetXp("ranged", XpTable.XpForLevel(level + 1));
                int looks = 1;
                string words;
                for (; !combat.ReadSoon(Read, out words, 1e-9); looks++) Assert.Less(looks, 400, "it never comes to an end");
                Assert.Greater(looks, 1, "nothing had to wait");
                Assert.AreEqual(Read(), words);
                Assert.IsTrue(combat.ReadSoon(() => combat.SuppliesNow, out var shown, 1e9));
                Assert.AreEqual(times.Count, shown.Count);
                Assert.Greater(shown[1].Seconds, 0);
            }
        }

        /// <summary>The tables of one look are used again by the next one, and nothing of the last one may be left in them.</summary>
        [Test]
        public void TheChanceToFallHangsOnNothingThatWasAskedBefore()
        {
            var kits = new List<FallRisk>();
            var shapes = new FightShape[] { new() { Seconds = 14.2 }, new() { Seconds = 17.5, Heals = new[] { (6.0, 40) }, Guarded = new[] { false, true } } };
            foreach (int health in new[] { 90, 640, 2100 })
                foreach (double avoid in new[] { 0, .35 })
                    foreach (int heal in new[] { 0, health / 4 })
                        kits.Add(new FallRisk { Health = health, DrinkAt = health / 2, Heal = heal, Recovery = health / 20, Blow = health / 7, BlowWhenLow = health / 8, Avoid = avoid, Interval = 2.4, Rest = 3,
                            HitSeconds = 1.8, DodgesHasten = avoid > 0, Fights = shapes, Heavy = heal > 0 ? 2 : 0, HeavyEvery = (3, 4), StrikesBack = heal > 0 ? .2 : 0 });
            var alone = kits.Select(k => { double risk = 0; var thread = new System.Threading.Thread(() => risk = k.PerHour()); thread.Start(); thread.Join(); return risk; }).ToList(); // a thread has tables of its own
            Assert.IsTrue(alone.Any(r => r > 0));
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < kits.Count; i++) Assert.AreEqual(alone[i], kits[i].PerHour(), $"kit {i}, round {round}");
        }

        [Test]
        public void ArrowsLastAsLongAsItSays()
        {
            foreach (int level in new[] { 20, 80 })
            {
                var (session, _, enemy, _) = Fight("ranged", level, 100_000, 600);
                string ammo = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
                var said = session.Combat.SuppliesNow[1];
                Assert.AreEqual("Arrows", said.Name);
                int t = 0;
                for (; t < 7200 && session.Inventory.Count(ammo) > 0; t++) { session.Combat.Tick(1f); if (t % 60 == 0) StayAt(session, level); }
                Assert.That(t, Is.InRange(said.Seconds * .9, said.Seconds * 1.3), $"{level}, {enemy.Id}: {said.Line}");
                Assert.AreEqual("Arrows: none", session.Combat.SuppliesNow[1].Line);
            }
        }

        [Test]
        public void ItRunsDownCalmly()
        {
            foreach (string style in Styles)
            {
                var (session, _, enemy, potion) = Fight(style, 99, 100);
                double before = session.Combat.SuppliesNow[0].Seconds;
                int jumps = 0;
                for (int t = 0; t < 900 && session.Combat.IsActive; t++)
                {
                    session.Combat.Tick(1f);
                    if (t % 60 == 0) StayAt(session, 99);
                    double now = session.Combat.SuppliesNow[0].Seconds;
                    Assert.LessOrEqual(now, before + .01, $"{style}, {enemy.Id}: never up by itself, second {t}");
                    if (before - now > 1.6) jumps++;
                    before = now;
                }
                Assert.LessOrEqual(jumps, 3, style);
                session.Inventory.Add(potion.Id, 50);
                Assert.Greater(session.Combat.SuppliesNow[0].Seconds, before * 1.2, "and more potions are there at once");
            }
        }

        [Test]
        public void EveryKindThatWouldBeDrunkCounts()
        {
            var (session, _, enemy, potion) = Fight("melee", 99, 100);
            var better = Database().HealingItems.Where(i => i.Id.EndsWith("_health_potion") && i.HealingAmount > potion.HealingAmount).OrderBy(i => i.HealingAmount).First();
            double One() => session.Combat.SuppliesFor(enemy, null, "melee")[0].Seconds;
            double before = One();
            session.Inventory.Set(better.Id, 100);
            Assert.Greater(One(), before * 1.9);
            session.Combat.UseOtherPotions(false); // "only the kind in the slot"
            Assert.AreEqual(before, One(), 1);
        }

        [Test]
        public void OneWordWhenNoneIsThereAndOneWhenNoneIsNeeded()
        {
            var (session, _, enemy, potion) = Fight("ranged", 80, 0, 0);
            Assert.AreEqual("Potions: none\nArrows: none", Supply.Lines(session.Combat.SuppliesNow));
            var easy = Database().CombatAreas.SelectMany(a => a.Enemies).OrderBy(e => e.Level).First();
            session.Inventory.Set(potion.Id, 10);
            foreach (string style in Styles) StringAssert.StartsWith("Potions: not needed here", Supply.Lines(session.Combat.SuppliesFor(easy, null, style)), style);
            CollectionAssert.AreEqual(new[] { "Potions" }, session.Combat.SuppliesFor(enemy, null, "melee").Select(s => s.Name), "a knight uses nothing else up");
            CollectionAssert.AreEqual(new[] { "Potions", "Runes" }, session.Combat.SuppliesFor(enemy, null, "magic").Select(s => s.Name));
        }

        [Test]
        public void TimesAreWrittenToTheSecond()
        {
            Assert.AreEqual("1h 23m 11s", Supply.Time(3600 + 23 * 60 + 11.4));
            Assert.AreEqual("5m 0s", Supply.Time(300));
            Assert.AreEqual("42s", Supply.Time(42));
            Assert.AreEqual("2d 3h", Supply.Time(51 * 3600 + 59));
            Assert.AreEqual("Potions: about 1s", new Supply("Potions", .2).Line);
            Assert.AreEqual("Potions: over 30 days", new Supply("Potions", 1e8).Line);
        }

        [Test]
        public void ARaidAndTheTowerSayItToo()
        {
            var (session, _, _, _) = Fight("ranged", 60, 100, 500);
            var boss = RaidCatalog.Bosses.Last(b => b.Level <= 60);
            var potion = Database().HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).First(p => session.Combat.IsStrongEnoughInGroup(p, boss, "ranged", 2));
            session.Inventory.Set(potion.Id, 100);
            if (session.Equipment.GetItemId("combat", EquipmentSlot.Potion) != potion.Id) Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), session.Combat.LastMessage);
            session.Inventory.Set(potion.Id, 100);
            var before = session.Combat.SuppliesFor(boss, "ranged", 2);
            CollectionAssert.AreEqual(new[] { "Potions", "Arrows" }, before.Select(s => s.Name));
            Assert.That(before[0].Seconds, Is.InRange(60, 4 * 3600));
            var me = new RaidFighter(session, Database(), boss, 1, "ranged", new Random(3));
            Assert.IsEmpty(me.Supplies, "nothing has begun");
            var now = new RaidMoment(boss.Foe(0, 60), 1, 1);
            me.Tick(1f, now);
            double said = me.Supplies[0].Seconds, t = 1;
            for (; t < 4 * 3600 && !me.IsDown && session.Inventory.Count(potion.Id) > 0; t++) me.Tick(1f, now);
            Assert.That(t, Is.InRange(said * .75, said * 1.8));
        }
    }
}
