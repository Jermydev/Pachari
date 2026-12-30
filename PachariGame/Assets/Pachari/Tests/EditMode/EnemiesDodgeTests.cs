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
    /// <summary>Enemies that dodge, which wait behind <see cref="EnemiesDodge"/>: here it is on. What holds while it is off is in DamageTypeTests.</summary>
    public class EnemiesDodgeTests
    {
        private SkillDatabase database;
        private bool wasOn;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            (wasOn, EnemiesDodge.IsOn) = (EnemiesDodge.IsOn, true);
        }

        [TearDown] public void TearDown() => EnemiesDodge.IsOn = wasOn;

        private IEnumerable<CombatEnemyDefinition> Enemies => database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
            .Where(e => e != null).GroupBy(e => e.Id).Select(g => g.First());

        private GameSession Fighter(int level = 60)
        {
            var session = RaidSimulation.Crafted(database, level);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(Enemies.Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[gate] = 1000;
            session.Combat.Note("summit_map");
            return session;
        }

        private static T With<T>(bool dodge, Func<T> work)
        {
            bool was = EnemiesDodge.IsOn;
            EnemiesDodge.IsOn = dodge;
            try { return work(); }
            finally { EnemiesDodge.IsOn = was; }
        }

        // ---- The switch ----

        /// <summary>Off is the game as it was: nothing misses, nothing is wrong, and enemies, raids, giant and tower have the health of the version before.</summary>
        [Test]
        public void SwitchedOffNothingIsDifferent()
        {
            EnemiesDodge.IsOn = false;
            foreach (var enemy in Enemies)
            {
                Assert.AreEqual((0, 0, false), (enemy.Spot.Dodge, enemy.Spot.Wrong.Count, enemy.Spot.CanBeMissed), enemy.Id);
                foreach (var type in DamageTypes.Hits.Concat(DamageTypes.Elements))
                {
                    Assert.AreEqual(100, enemy.Spot.HitChance(type), enemy.Id);
                    Assert.IsTrue(enemy.Spot.Bonus(type) is 0 or WeakSpots.Small or WeakSpots.Strong, enemy.Id);
                }
            }
            CollectionAssert.AreEqual(new[] { 20700, 34700, 48700, 60400, 77000, 103400 }, RaidCatalog.Bosses.Select(b => b.HealthPerPlayer));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                for (int part = 0; part < boss.Phases; part++)
                    foreach (var type in DamageTypes.Hits.Concat(DamageTypes.Elements))
                        Assert.AreEqual((100, boss.WeakIn(part).Contains(type) ? 30 : 0), (boss.SpotIn(part).HitChance(type), boss.SpotIn(part).Bonus(type)), $"{boss.Id}, part {part + 1}");
            Assert.AreEqual(5 * 3600 * (2 + .533 * 99 + .00945 * 99 * 99), RaidCatalog.GiantPool(99), .001);
            Assert.AreEqual(1500, TowerCatalog.HealthOf(1));
        }

        /// <summary>The kind of hit that was right for an enemy stays right: no knight and no archer has to look for other gear. The spells follow the circle now.</summary>
        [Test]
        public void WhatWasRightIsStillRightAndTheHealthMakesUpForTheMisses()
        {
            foreach (var enemy in Enemies)
            {
                var (before, health) = With(false, () => (enemy.Spot, enemy.MaximumHealth));
                foreach (var type in before.Right.Where(t => DamageTypes.IsHit(t) && before.Bonus(t) == WeakSpots.Strong && !enemy.Spot.Wrong.Contains(t)))
                    Assert.AreEqual(TypeMatch.Right, enemy.Spot.MatchOf(type), $"{enemy.Id}: {type}");
                Assert.IsFalse(enemy.Spot.Wrong.Any(t => DamageTypes.IsHit(t) && before.Bonus(t) > 0), enemy.Id);
                Assert.AreEqual(health * DamageTypes.HealthShare(enemy.Spot.Dodge), enemy.MaximumHealth, 1.01, enemy.Id);
            }
            foreach (var boss in RaidCatalog.Bosses) Assert.That(boss.HealthPerPlayer / (double)With(false, () => boss.HealthPerPlayer), Is.InRange(.78, .81), boss.Id);
        }

        // ---- The rule ----

        /// <summary>
        /// The misses made no fight longer. Without them the right kind does 30% more damage, or 20%: nobody is slower than that,
        /// but whoever comes with the wrong kind.
        /// </summary>
        [Test]
        public void NoFightTakesLongerThanBeforeTheMissesButWithTheWrongKind()
        {
            foreach (int dodge in new[] { 0, WeakSpots.Rooted, WeakSpots.Heavy, WeakSpots.Usual, WeakSpots.Quick, WeakSpots.Flying })
            {
                double Pace(TypeMatch match) => DamageTypes.HitChance(dodge, match) / 100.0 * (1 + (int)match * DamageTypes.DamagePercent / 100.0) / DamageTypes.HealthShare(dodge);
                Assert.GreaterOrEqual(Pace(TypeMatch.Plain), .999, $"{dodge}: plain");
                if (dodge > 0) Assert.That(Pace(TypeMatch.Right), Is.InRange(1.29, 1.33), $"{dodge}: right");
                Assert.That(Pace(TypeMatch.Wrong) / Pace(TypeMatch.Plain), Is.InRange(.7, .78), $"{dodge}: wrong");
            }
        }

        /// <summary>The owner's rule: one element for each enemy. What beats it is right, its own and the one it beats are wrong, and the other three are plain.</summary>
        [Test]
        public void EveryEnemyHasOneElementAndOneOtherBeatsIt()
        {
            Assert.AreEqual("Water Fire Ice Wind Earth Lightning", string.Join(" ", DamageTypes.Circle));
            CollectionAssert.AreEquivalent(DamageTypes.Elements, DamageTypes.Circle);
            void Check(WeakSpot spot, string what)
            {
                Assert.IsNotNull(spot.Element, what);
                var element = spot.Element.Value;
                Assert.AreEqual(element, DamageTypes.WhatItBeats(DamageTypes.WhatBeats(element)), what);
                CollectionAssert.AreEqual(new[] { DamageTypes.WhatBeats(element) }, spot.Right.Where(DamageTypes.IsElement), what);
                CollectionAssert.AreEqual(new[] { element, DamageTypes.WhatItBeats(element) }, spot.Wrong.Where(DamageTypes.IsElement), what);
                Assert.IsTrue(spot.Right.Any(DamageTypes.IsHit), what);
            }
            foreach (var enemy in Enemies) Check(enemy.Spot, enemy.Id);
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                for (int part = 0; part < boss.Phases; part++)
                {
                    if (boss.Id == "duskwyrm" && part == 3)
                    {
                        Assert.IsNull(boss.SpotIn(part).Element);
                        Assert.AreEqual(9, boss.SpotIn(part).Right.Count, "in its last part everything is right");
                        continue;
                    }
                    Check(boss.SpotIn(part), $"{boss.Id}, part {part + 1}");
                    if (boss.Id == "duskwyrm" && part == 2) continue;
                    foreach (var next in boss.SpotIn(part + 1).Right) CollectionAssert.Contains(boss.SpotIn(part).Wrong, next, $"{boss.Id}, part {part + 1}: right in the next part, wrong in this one");
                }
            var pool = TowerCatalog.Pool(database);
            for (int floor = 1; floor <= 60; floor++) Check(TowerCatalog.Floor(pool, 1234, floor).Foe.Spot, $"floor {floor}");
        }

        [Test]
        public void EveryEnemyHasSomethingForEveryClassAndOneLineWhy()
        {
            foreach (var enemy in Enemies)
            {
                Assert.IsTrue(WeakSpots.Knows(enemy.Id), enemy.Id);
                var spot = enemy.Spot;
                Assert.IsTrue(spot.Right.Any(DamageTypes.IsHit), $"{enemy.Id}: no hit");
                Assert.IsTrue(spot.Right.Any(DamageTypes.IsElement), $"{enemy.Id}: no element");
                CollectionAssert.AllItemsAreUnique(spot.Right.Concat(spot.Wrong), enemy.Id);
                Assert.IsTrue(spot.CanBeMissed, enemy.Id);
                Assert.That(spot.Dodge, Is.InRange(WeakSpots.Rooted, WeakSpots.Flying), enemy.Id);
                // Not all that is not right is wrong.
                Assert.That(spot.Wrong.Count, Is.InRange(2, 3), enemy.Id);
                Assert.LessOrEqual(spot.Wrong.Count(DamageTypes.IsHit), 1, enemy.Id);
                StringAssert.EndsWith(".", spot.Why, enemy.Id);
                StringAssert.EndsWith(".", spot.WhyWrong, enemy.Id);
                StringAssert.StartsWith("Weak to ", DamageWords.WeakTo(spot), enemy.Id);
            }
            foreach (var element in DamageTypes.Elements)
                Assert.GreaterOrEqual(Enemies.Count(e => e.WeakTo.Contains(element)), 9, $"enemies for {element}");
        }

        /// <summary>What a new player begins with is wrong for nobody in the first area.</summary>
        [Test]
        public void ANewPlayerBeginsWithNothingWrong()
        {
            foreach (var enemy in database.CombatAreas[0].Enemies)
                foreach (var type in DamageTypes.Hits.Append(CombatManager.FirstElement)) // fists are blunt
                    Assert.AreNotEqual(TypeMatch.Wrong, enemy.Spot.MatchOf(type), $"{enemy.Id}: {type}");
        }

        [Test]
        public void TheRightKindHitsMoreOftenAndHarderAndTheWrongOneLess()
        {
            var session = Fighter();
            CombatEnemyDefinition Foe(int dodge, CombatDamageType right, CombatDamageType wrong) =>
                new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(dodge, new[] { right }, new[] { wrong }));
            foreach (var (style, mine) in new[] { ("melee", CombatDamageType.Slashing), ("ranged", CombatDamageType.Piercing), ("magic", CombatDamageType.Fire) })
            {
                CombatEnemyDefinition plain = Foe(15, CombatDamageType.Blunt, CombatDamageType.Water), good = Foe(15, mine, CombatDamageType.Water), bad = Foe(15, CombatDamageType.Blunt, mine);
                double hit = session.Combat.RaidHit(plain, style);
                Assert.AreEqual(1.1, session.Combat.RaidHit(good, style) / hit, .02, style);
                Assert.AreEqual(.9, session.Combat.RaidHit(bad, style) / hit, .02, style);
                Assert.AreEqual((85, 100, 70), (session.Combat.HitChance(plain, style), session.Combat.HitChance(good, style), session.Combat.HitChance(bad, style)), style);
                Assert.AreEqual((95, 100, 80), (session.Combat.HitChance(Foe(5, CombatDamageType.Blunt, CombatDamageType.Water), style),
                    session.Combat.HitChance(Foe(5, mine, CombatDamageType.Water), style), session.Combat.HitChance(Foe(5, CombatDamageType.Blunt, mine), style)), "never above 100");
            }
        }

        /// <summary>A miss is a miss: no damage, no number, but the arrow is gone. Alone and in a group.</summary>
        [Test]
        public void AMissDoesNothingAndIsToldAsAMiss()
        {
            var session = Fighter();
            session.Combat.TakeType(CombatDamageType.Blunt);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "frost_owl")); // dodges 25%, and blunt is wrong
            var owl = area.Enemies.First(e => e.Id == "frost_owl");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, owl, "ranged"), session.Combat.LastMessage);
            Assert.AreEqual(60, session.Combat.HitChance(owl, "ranged"));
            int hits = 0, misses = 0;
            session.Combat.Hit += mine => { if (mine) hits++; };
            session.Combat.Missed += () => misses++;
            string arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
            for (int i = 0; i < 24000 && session.Combat.IsActive; i++)
            {
                session.Inventory.Set(arrows, 1000);
                int health = session.Combat.EnemyHealth, before = misses, struck = hits;
                session.Combat.Tick(.05f);
                if (misses > before && hits == struck && !session.Combat.IsEnemyDefeated) Assert.Less(health - session.Combat.EnemyHealth, session.Combat.PlayerDamage() / 2, "only an older wound can hurt it now");
            }
            Assert.Greater(misses, 100);
            // A hit with a special attack never misses, but the miss that was due comes with a later one: so it is what the card says.
            Assert.AreEqual(.4, misses / (double)(hits + misses), .02);

            var mirejaw = RaidCatalog.Find("mirejaw");
            var raider = Fighter(30);
            var fighter = new RaidFighter(raider, database, mirejaw, 0, "melee", new System.Random(1));
            int raidHits = 0, raidMisses = 0;
            fighter.Struck += (strike, amount) => { if (strike == RaidStrike.Hit) raidHits++; if (strike == RaidStrike.Missed) { raidMisses++; Assert.AreEqual(0, amount); } };
            for (int i = 0; i < 4000 && !fighter.IsDown; i++) fighter.Tick(.25f, new RaidMoment(mirejaw.Foe(0, 30), 1, .001));
            Assert.That(raidMisses / (double)(raidHits + raidMisses), Is.InRange(.18, .26), "slashing is wrong in its first part: 25 of 100 miss, and none with a special attack");
        }

        // ---- Arrows ----

        /// <summary>A shot that is dodged takes its arrow too: the times that are shown count that, with the right points and with the wrong ones.</summary>
        [TestCase(CombatDamageType.Slashing)]
        [TestCase(CombatDamageType.Blunt)]
        public void ArrowsLastAsLongAsItSaysAlsoWhenManyMiss(CombatDamageType points)
        {
            var session = Fighter();
            session.Combat.TakeType(points);
            string potion = session.Equipment.GetItemId("combat", EquipmentSlot.Potion), arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
            void Stay() { session.Skills.SetXp("ranged", XpTable.XpForLevel(60)); session.Skills.SetXp("defence", XpTable.XpForLevel(60)); session.Inventory.Set(potion, 100_000); }
            Stay();
            session.Inventory.Set(arrows, 1500);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "frost_owl"));
            UnityEngine.Random.InitState(5);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "frost_owl"), "ranged"), session.Combat.LastMessage);
            int shots = 0, t = 0;
            session.Combat.Hit += mine => { if (mine) shots++; };
            session.Combat.Missed += () => shots++;
            var said = session.Combat.SuppliesNow[1];
            for (; t < 4 * 3600 && session.Combat.IsActive && session.Inventory.Count(arrows) > 0; t++) { session.Combat.Tick(1f); if (t % 60 == 0) Stay(); }
            Assert.That(shots, Is.InRange(1500, 1502), "one arrow for each shot, hit or miss");
            Assert.That(t, Is.InRange(said.Seconds * .9, said.Seconds * 1.2), $"{points}: {said.Line}");
        }

        /// <summary>What a run is said to need is enough for every real one, and in a raid the arrows last as long as it says.</summary>
        [Test]
        public void ARunNeverShootsMoreArrowsThanItIsSaidToNeed()
        {
            foreach (string id in new[] { "sunken_mine", "frostbound_crypt", "hollow_throne" })
            {
                var dungeon = database.Dungeons.Single(d => d.Id == id);
                foreach (var points in DamageTypes.Hits)
                {
                    var session = Fighter(Math.Min(99, dungeon.RecommendedLevel + 2));
                    session.Combat.TakeType(points);
                    var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
                    session.Inventory.Set(session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), 100_000);
                    session.Combat.PlayOut(dungeon, "ranged", potion, null, out long worst);
                    for (int number = 1; number <= 40; number++)
                    {
                        session.Combat.PlayOut(dungeon, "ranged", potion, number, out long used);
                        Assert.LessOrEqual(used, worst * 1.1 + 20, $"{id}, {points}, run {number}: the worst one took {worst}");
                    }
                }
            }
            var raider = Fighter(60);
            raider.Combat.TakeType(CombatDamageType.Piercing); // wrong in its first part
            string arrows = raider.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), drink = raider.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            raider.Inventory.Set(arrows, 300);
            raider.Inventory.Set(drink, 100_000);
            var storm = RaidCatalog.Find("galeshriek");
            Assert.AreEqual(75, raider.Combat.HitChance(storm.Foe(0, 60), "ranged"));
            var me = new RaidFighter(raider, database, storm, 1, "ranged", new System.Random(3));
            var now = new RaidMoment(storm.Foe(0, 60), 1, 1);
            me.Tick(1f, now);
            double said = me.Supplies[1].Seconds, t = 1;
            for (; t < 4 * 3600 && !me.IsDown && raider.Inventory.Count(arrows) > 0; t++) me.Tick(1f, now);
            Assert.That(t, Is.InRange(said * .9, said * 1.2), "in a raid");
        }

        /// <summary>
        /// Runs until the player falls: the time that was shown is about the time until the last potion is drunk, whether the kind of damage is right or wrong. Before that nobody
        /// falls, and afterwards the player does and nothing begins again.
        /// </summary>
        [Test] public void RunsUntilTheFallLastAboutAsLongAsItSays() => Cases.Run(this);
        private void RunsUntilTheFallLastAboutAsLongAsItSays([Values("clockwork_cellar", "frostbound_crypt", "hollow_throne")] string id, [Values("melee", "ranged", "magic")] string style, [Values(true, false)] bool best)
        {
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            int level = Math.Min(99, dungeon.RecommendedLevel + 2);
            var session = Fighter(level);
            DungeonSimulation.Open(session, id);
            var combat = session.Combat;
            if (style != "melee")
            {
                // The one that is right for most of the dungeon, or wrong for most.
                int Worth(CombatDamageType type) => dungeon.Waves.Sum(w => w.Count * (w.Enemy.Spot.MatchOf(type) switch { TypeMatch.Right => 1, TypeMatch.Wrong => -1, _ => 0 }));
                combat.TakeType((style == "magic" ? DamageTypes.Elements : DamageTypes.Hits).OrderByDescending(t => best ? Worth(t) : -Worth(t)).First());
            }
            else if (!best) return; // the sword is what it is
            var kinds = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToList();
            var potion = kinds.First(p => combat.IsStrongEnough(p, dungeon, style));
            session.Inventory.Set(potion.Id, 1000);
            if (session.Equipment.GetItemId("combat", EquipmentSlot.Potion) != potion.Id)
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory, 99), potion.Id);
            foreach (var kind in kinds) session.Inventory.Set(kind.Id, kind == potion ? 1000 : 0);
            string arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
            session.Inventory.Set(arrows, 1_000_000);
            int need = combat.NeedOf(dungeon, style).Potions;
            long held = Math.Max(60, need * 6);
            session.Inventory.Set(potion.Id, held);
            UnityEngine.Random.InitState(9);
            Assert.IsTrue(combat.StartDungeon(dungeon, style), combat.LastMessage);
            var said = combat.SuppliesNow[0];
            string what = $"{id} {style} {combat.DamageTypeOf(style)} at {level}, {held} {potion.Id}: {said.Line}";
            int t = 0;
            void Live(Func<bool> goesOn, double most)
            {
                for (double end = t + most; t < end && combat.IsActive && goesOn(); t++)
                {
                    combat.Tick(1f);
                    if (t % 60 == 0) foreach (string skill in CombatSkills.Ids) session.Skills.SetXp(skill, XpTable.XpForLevel(level));
                }
            }
            Live(() => session.Inventory.Count(potion.Id) > 0, said.Seconds * 3);
            Assert.IsTrue(combat.IsActive, $"{what}: nobody falls while potions are there, second {t}");
            Assert.That(t, Is.InRange(said.Seconds * .75, said.Seconds * 1.8), what);
            long runs = combat.DefeatedCount(id);
            Assert.Greater(runs, 1, what);
            Live(() => true, 24 * 3600);
            Assert.IsTrue(combat.IsDead, $"{what}: without potions the player falls");
            Assert.IsEmpty(session.WorkGoals.All, what);
        }

        /// <summary>Arrows that run out stop no run either. The time that is shown for them is right, and makeshift ones miss as often.</summary>
        [Test]
        public void TheRunsGoOnWithoutArrowsAndTheTimeWasRight()
        {
            var dungeon = database.Dungeons.Single(d => d.Id == "frostbound_crypt");
            var session = Fighter(Math.Min(99, dungeon.RecommendedLevel + 2));
            var combat = session.Combat;
            combat.TakeType(CombatDamageType.Slashing);
            string arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), potion = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            session.Inventory.Set(potion, 1_000_000);
            session.Inventory.Set(arrows, 1200);
            UnityEngine.Random.InitState(4);
            Assert.IsTrue(combat.StartDungeon(dungeon, "ranged"), combat.LastMessage);
            var said = combat.SuppliesNow[1];
            int t = 0, shots = 0;
            combat.Hit += mine => { if (mine) shots++; };
            combat.Missed += () => shots++;
            for (; t < 4 * 3600 && combat.IsActive && session.Inventory.Count(arrows) > 0; t++) combat.Tick(1f);
            Assert.That(shots, Is.InRange(1200, 1202), "one arrow for each shot, hit or miss");
            Assert.That(t, Is.InRange(said.Seconds * .9, said.Seconds * 1.3), said.Line);
            long runs = combat.DefeatedCount(dungeon.Id);
            for (int i = 0; i < 3600 && combat.IsActive; i++) combat.Tick(1f);
            Assert.Greater(combat.DefeatedCount(dungeon.Id), runs, "the next runs begin without arrows");
        }

        /// <summary>
        /// The miss that is due goes on from run to run, in the tried runs as in the played ones, and a mage has no other bad luck. With water a minor potion fails about once in
        /// a hundred runs there. When every tried run began with a fresh luck it was called strong enough.
        /// </summary>
        [Test]
        public void APotionThatFailsAMageNowAndThenIsCalledTooWeak()
        {
            var dungeon = database.Dungeons.Single(d => d.Id == "buried_sun");
            var session = Fighter(91);
            DungeonSimulation.Open(session, dungeon.Id);
            var combat = session.Combat;
            combat.TakeType(CombatDamageType.Water);
            var (minor, small) = (database.FindItem("minor_health_potion"), database.FindItem("small_health_potion"));
            Assert.IsFalse(combat.IsStrongEnough(minor, dungeon, "magic"));
            Assert.IsTrue(combat.IsStrongEnough(small, dungeon, "magic"), "the next one never fails");

            // It is worked out from what is left at the worst moment of each run, and a run is lost exactly when that is nothing.
            int falls = 0;
            List<double> Left(ItemDefinition potion)
            {
                var row = new RunStart { Health = combat.PlayerMaximumHealth };
                return Enumerable.Range(1, 600).Select(number =>
                {
                    bool fell = combat.PlayOut(dungeon, "magic", potion, number, out _, row).CanFall;
                    Assert.AreEqual(fell, row.Reserve <= 0, $"{potion.Id}, run {number}: {row.Reserve}");
                    if (fell) falls++;
                    return row.Reserve;
                }).ToList();
            }
            var (weak, strong) = (Left(minor), Left(small));
            double Far(List<double> left) => NearFalls.Distance(left.Select(l => (l, 1.0)).ToList());
            Assert.Less(weak.Min(), 1, "one more blow would have been too much");
            Assert.Greater(strong.Min(), 1, "never less than a whole blow");
            Assert.Greater(Far(strong), 5);
            combat.TakeType(CombatDamageType.Fire);
            Left(minor);
            Assert.Greater(falls, 0, "with fire in the land of fire there are falls to compare");
        }

        /// <summary>What is due after one run comes in the next, and the worst luck begins with a miss at once.</summary>
        [Test]
        public void TheMissThatIsDueIsNotForgottenBetweenTwoRuns()
        {
            var kept = new HitLuck(() => .999);
            int Misses(HitLuck luck, int hits) => Enumerable.Range(0, hits).Count(_ => !luck.Hits(75));
            Assert.AreEqual(0, Misses(kept, 3), "three quarters of a miss are due");
            Assert.AreEqual(1, Misses(kept, 2), "and it comes with the next hits");
            Assert.IsFalse(new HitLuck(() => 0, 1).Hits(95));

            var dungeon = database.Dungeons.Single(d => d.Id == "sunken_mine");
            var session = Fighter(dungeon.RecommendedLevel);
            var row = new RunStart { Health = session.Combat.PlayerMaximumHealth };
            session.Combat.PlayOut(dungeon, "melee", database.FindItem("large_health_potion"), 1, out _, row);
            var after = row.Hits;
            Assert.IsNotNull(after);
            session.Combat.PlayOut(dungeon, "melee", database.FindItem("large_health_potion"), 2, out _, row);
            Assert.AreSame(after, row.Hits);
        }

        /// <summary>A hit without any kind, as a spell without its element, is never right and never wrong.</summary>
        [Test]
        public void AHitWithoutAKindMeetsThePlainDodgeChance()
        {
            foreach (var spot in Enemies.Select(e => e.Spot))
                Assert.AreEqual((TypeMatch.Plain, 100 - spot.Dodge, 0), (spot.MatchOf(CombatDamageType.Neutral), spot.HitChance(CombatDamageType.Neutral), spot.Bonus(CombatDamageType.Neutral)));
        }

        // ---- What the player reads ----

        [Test]
        public void TheWordsSayHitChanceAndDamage()
        {
            var session = Fighter(60);
            var combat = session.Combat;
            CombatEnemyDefinition Foe(CombatDamageType right, params CombatDamageType[] wrong) =>
                new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(15, new[] { right }, wrong));
            Assert.AreEqual(("Your fire is right for it: hit chance 100%, 10% more damage.", true), combat.MatchupText(Foe(CombatDamageType.Fire), "magic"));
            Assert.AreEqual(("Your fire is wrong for it: hit chance 70%, 10% less damage. Water would be right for it.", false), combat.MatchupText(Foe(CombatDamageType.Water, CombatDamageType.Fire), "magic"));
            Assert.AreEqual(("Your hit chance is 85%. Water would be right for it.", false), combat.MatchupText(Foe(CombatDamageType.Water), "magic"));
            Assert.AreEqual(("Your hit chance is 85%. A piercing weapon would be right for it.", false), combat.MatchupText(Foe(CombatDamageType.Piercing), "melee"));
            combat.TakeType(CombatDamageType.Blunt);
            Assert.AreEqual(("Your blunt tips are right for it: hit chance 100%, 10% more damage.", true), combat.MatchupText(Foe(CombatDamageType.Blunt), "ranged"));
            Assert.AreEqual(("Your blunt tips are wrong for it: hit chance 70%, 10% less damage. Razor points would be better.", false), combat.MatchupText(Foe(CombatDamageType.Ice, CombatDamageType.Blunt), "ranged"));
            session.Inventory.Set(session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), 0);
            Assert.AreEqual(("Without arrows your bow pierces. That is wrong for it: hit chance 70%, 10% less damage. Blunt tips would be right for it, but you need arrows for that.", false),
                combat.MatchupText(Foe(CombatDamageType.Blunt, CombatDamageType.Piercing), "ranged"));
            var spot = new WeakSpot(20, new[] { CombatDamageType.Slashing, CombatDamageType.Piercing, CombatDamageType.Ice }, new[] { CombatDamageType.Blunt, CombatDamageType.Fire });
            Assert.AreEqual("Weak to slashing, piercing and ice.", DamageWords.WeakTo(spot));
            Assert.AreEqual("Dodges 20%. Wrong here: blunt and fire.", DamageWords.DodgeAndWrong(spot));
            Assert.AreEqual("blunt and any magic but fire", DamageWords.Kinds(DamageTypes.Elements.Where(t => t != CombatDamageType.Fire).Prepend(CombatDamageType.Blunt)));
        }

        [Test]
        public void TheLobbySaysWhereTheOwnKindIsRightAndWhereWrong()
        {
            var session = Fighter(99);
            var mirejaw = RaidCatalog.Find("mirejaw"); // earth: blunt and wind / water: slashing and lightning / ice: piercing and fire
            Assert.AreEqual("Your weapon is right in part 2 of 3 and wrong in part 1.", session.Combat.RightPartsText(mirejaw, "melee"));
            Assert.AreEqual("Your fire is right in part 3 of 3 and wrong in part 2.", session.Combat.RightPartsText(mirejaw, "magic"));
            Assert.AreEqual("Your weapon is right in parts 1 and 4 of 4 and wrong in part 3.", session.Combat.RightPartsText(RaidCatalog.Find("duskwyrm"), "melee"));
            foreach (var dungeon in database.Dungeons)
                foreach (string style in RaidFighter.Styles)
                    StringAssert.IsMatch(@"^Best here: (blunt tips|\w+( points)?)\. Right for \d of \d(, wrong for \d)?\.$", session.Combat.BestTypeText(dungeon, style), $"{dungeon.Id}, {style}");
        }

        [Test]
        public void TheSignsShowWhatIsRightAndWhatIsWrong()
        {
            var owl = Enemies.First(e => e.Id == "frost_owl"); // ice: piercing and fire; not blunt, ice and wind
            var signs = new DamageSigns(_ => { });
            signs.Show(owl.Spot, "ranged", CombatDamageType.Blunt);
            CollectionAssert.AreEqual(new[] { "Weak to:", "Wrong:" }, signs.Query<Label>(className: "damage-signs__word").ToList().Select(l => l.text));
            CollectionAssert.AreEqual(new[] { "Piercing", "Fire", "Blunt", "Ice", "Wind" }, signs.Query<Button>().ToList().Select(b => b.text));
            CollectionAssert.AreEqual(new[] { "Blunt", "Ice", "Wind" }, signs.Query<Button>(className: "damage-sign--wrong").ToList().Select(b => b.text));
            Assert.AreEqual("Blunt", signs.Query<Button>(className: "damage-sign--mine").ToList().Single().text);
            Assert.AreEqual("Piercing", signs.Query<Button>(className: "damage-sign--pick").ToList().Single().text);
            With(false, () => { signs.Show(owl.Spot, "ranged", CombatDamageType.Blunt); return 0; });
            CollectionAssert.AreEqual(new[] { "Piercing +30%", "Fire +20%" }, signs.Query<Button>().ToList().Select(b => b.text));
            Assert.AreEqual(0, signs.Query<Label>(className: "damage-signs__word").ToList().Count);
            Assert.AreEqual("Miss", FightEffects.TextOf(FightNumber.Miss, 0));
        }

        /// <summary>The card of a dungeon names the element beside the potions, for a mage who is not ready and has chosen a worse one.</summary>
        [Test]
        public void TheCardOfADungeonNamesTheElementToo()
        {
            var citadel = database.Dungeons.Single(d => d.Id == "void_citadel");
            var session = Fighter(75);
            session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), 1);
            var order = DamageTypes.Elements.OrderBy(e => CombatManager.HitsToClear(citadel, e)).ToList();
            string best = DamageWords.Of(order[0]);
            string Card(string style) { var (text, ready) = session.Combat.WhatToBring(citadel, style); Assert.IsFalse(ready, text); return text; }
            session.Combat.TakeType(order[0]);
            StringAssert.DoesNotContain("best in there", Card("magic"));
            session.Combat.TakeType(order[^1]);
            StringAssert.Contains($" Choose {best} first: it is best in there.", Card("magic"));
            StringAssert.DoesNotContain("best in there", session.Combat.WhatToBring(citadel, "melee").text);
            foreach (var rune in database.GearFor("magic", EquipmentSlot.Ammo).Where(i => i.RuneElement == order[0])) session.Inventory.Set(rune.Id, 0);
            StringAssert.Contains($" Bring {best} runes too: {best} is best in there.", Card("magic"));
        }

        /// <summary>The help stays as short as it is, and nothing in it says that the wrong kind costs nothing.</summary>
        [Test]
        public void TheHelpTellsOfIt()
        {
            string Card(string page, string title) => HelpBook.Find(page).Cards.Single(c => c.Title == title).Text;
            StringAssert.Contains($"hits {DamageTypes.HitPoints}% more often and does {DamageTypes.DamagePercent}% more", Card("combat", "Use its weakness"));
            StringAssert.Contains("never miss", Card("specials", "Two that go off by themselves"));
            foreach (var card in HelpBook.Pages.SelectMany(p => p.Cards))
            {
                Assert.LessOrEqual(card.Text.Length, 190, card.Title);
                Assert.LessOrEqual(card.Text.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None).Length, 2, card.Title);
                StringAssert.DoesNotContain("costs you nothing", card.Text);
            }
        }

        /// <summary>Everybody who has fought before reads once that enemies dodge now, and only when they do.</summary>
        [Test]
        public void ThePlayerIsToldOnce()
        {
            GameSession Again(GameSession of) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(of.ToSaveData(DateTime.UtcNow))), database);
            var before = With(false, () => Again(Fighter()));
            CollectionAssert.DoesNotContain(before.LoadNotes, CombatManager.DodgeNote);
            var saved = With(false, () => JsonUtility.ToJson(before.ToSaveData(DateTime.UtcNow)));
            var now = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(saved), database);
            Assert.AreEqual(1, now.LoadNotes.Count(n => n == CombatManager.DodgeNote));
            CollectionAssert.DoesNotContain(Again(now).LoadNotes, CombatManager.DodgeNote);
            CollectionAssert.DoesNotContain(Again(GameSession.CreateNew(0, "New", DateTime.UtcNow, database)).LoadNotes, CombatManager.DodgeNote, "nobody who has not fought yet");
        }

        // ---- Another class ----

        [Test]
        public void AnotherClassIsAdvisedOnlyWhenItBringsWhatSuitsBetter()
        {
            var session = Fighter(30);
            var mirejaw = RaidCatalog.Find("mirejaw"); // earth: blunt and wind / water: slashing and lightning / ice: piercing and fire
            session.Combat.ChooseType(CombatDamageType.Wind);
            string Advised(int part) => session.Combat.BetterStyle(mirejaw.Foe(part, 30), "melee", _ => true);
            Assert.AreEqual("magic", Advised(0), "his wind");
            Assert.IsNull(Advised(1), "the sword is right");
            Assert.AreEqual("ranged", Advised(2));
            session.Combat.ChooseType(CombatDamageType.Water);
            Assert.AreEqual("magic", Advised(0), "nobody brings blunt or wind now, but his water is not wrong as the sword is");
            session.Combat.ChooseType(CombatDamageType.Lightning);
            session.Combat.ChooseType(CombatDamageType.Slashing);
            Assert.IsNull(Advised(0), "all of them are wrong");
        }
    }
}
