using System;
using System.Collections.Generic;
using System.IO;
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
    /// Arrows, bolts and runes against enemies that dodge (<see cref="EnemiesDodge"/>): both came with one version. What each does without the other is in RuneTests, ArrowTests
    /// and EnemiesDodgeTests.
    /// </summary>
    public class AmmoAndDodgeTests
    {
        private SkillDatabase database;
        private bool wasOn;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            wasOn = EnemiesDodge.IsOn;
        }

        [TearDown] public void TearDown() => EnemiesDodge.IsOn = wasOn;

        private static IEnumerable<string> DungeonIds() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset").Dungeons.Select(d => d.Id);

        /// <summary>In crafted gear of the level, with this many arrows, bolts or runes of the best kind (of each element) and no others.</summary>
        private GameSession Fighter(string style, int level, long ammo, bool crossbow = false)
        {
            var session = RaidSimulation.Crafted(database, level);
            if (crossbow)
            {
                var weapon = database.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow && i.RequiredSkillLevel <= level && database.Get("woodworking").Actions.Any(a => a?.Item == i)).OrderByDescending(i => i.CombatPower).First();
                session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
                session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
                Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Tool, weapon.Id, database, level));
                var bolts = database.GearFor("ranged", EquipmentSlot.Ammo).Where(i => i.IsBoltAmmo && i.RequiredSkillLevel <= level).OrderByDescending(i => i.RequiredSkillLevel).First();
                Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Ammo, bolts.Id, database, level));
                session.Inventory.Set(bolts.Id, 1);
            }
            foreach (string kind in session.Inventory.Slots.Where(id => database.FindItem(id)?.IsAmmo == true).ToList()) session.Inventory.Set(kind, ammo);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[gate] = 1000;
            return session;
        }

        private long Held(GameSession session) => session.Inventory.Slots.Where(id => database.FindItem(id)?.IsAmmo == true).Sum(session.Inventory.Count);

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Find(string enemy)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemy));
            return (area, area.Enemies.First(e => e.Id == enemy));
        }

        // Stronger or without potions the times would be others.
        private void Stay(GameSession session, int level)
        {
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), 1_000_000);
        }

        // ---- The potion that the card names ----

        /// <summary>
        /// Run after run really played with a potion that fails in the end: the card must not call it strong enough. In the Sanctum the tried runs drank at the door every time,
        /// which only the first one does. Before the Sun Queen it is the length of the fight: with all the misses of a bad luck the mage came past the bad moment, with a real one not.
        /// </summary>
        [TestCase("ashen_sanctum", 33, CombatDamageType.Water, "tiny_health_potion", true)]
        [TestCase("buried_sun", 88, CombatDamageType.Fire, "small_health_potion", false)]
        public void APotionThatFailsInTheEndIsNotCalledStrongEnough(string id, int level, CombatDamageType element, string weak, bool withRunes)
        {
            EnemiesDodge.IsOn = true;
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            var potion = database.FindItem(weak);
            int Falls(ItemDefinition drunk, int hours, out bool isStrong)
            {
                int falls = 0;
                GameSession session = null;
                UnityEngine.Random.InitState(5);
                for (int t = 0; t < hours * 3600; t++)
                {
                    if (session?.Combat.IsActive != true)
                    {
                        if (session != null) falls++;
                        session = FightClimb.Fighter(database, level, level);
                        DungeonSimulation.Open(session, id);
                        session.Combat.TakeType(element);
                        foreach (string rune in session.Inventory.Slots.Where(i => database.FindItem(i)?.IsAmmo == true).ToList()) session.Inventory.Set(rune, withRunes ? 1_000_000 : 0);
                        session.Inventory.Set(drunk.Id, 1_000_000);
                        session.Equipment.TryEquip("combat", EquipmentSlot.Potion, drunk, session.Inventory);
                        Assert.IsTrue(session.Combat.StartDungeon(dungeon, "magic"), session.Combat.LastMessage);
                        session.WorkGoals.SetRunsUntilFall(WorkGoals.DungeonId(id), "magic");
                    }
                    session.Combat.Tick(1);
                    if (t % 60 == 0) foreach (string skill in CombatSkills.Ids) session.Skills.SetXp(skill, XpTable.XpForLevel(level));
                }
                isStrong = session.Combat.IsStrongEnough(drunk, dungeon, "magic");
                return falls;
            }
            Assert.Greater(Falls(potion, 30, out bool strong), 0, "or there is no example any more");
            Assert.IsFalse(strong, potion.Id);
            // The next kind is, and it is.
            var next = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion") && i.HealingAmount > potion.HealingAmount).OrderBy(i => i.HealingAmount).First();
            Assert.AreEqual(0, Falls(next, 30, out strong), next.Id);
            Assert.IsTrue(strong, next.Id);
        }

        // ---- One hit, one arrow or rune ----

        /// <summary>Every spell and every shot takes one, whether it hits or is dodged. A special attack takes none of its own and is never dodged. Alone and in a group.</summary>
        [TestCase("magic", false)]
        [TestCase("ranged", false)]
        [TestCase("ranged", true)]
        public void AMissTakesOneTooAndASpecialAttackNone(string style, bool crossbow)
        {
            EnemiesDodge.IsOn = true;
            const int level = 60, held = 1_000_000;
            var session = Fighter(style, level, held, crossbow);
            var combat = session.Combat;
            combat.TakeType(style == "magic" ? CombatDamageType.Ice : CombatDamageType.Blunt); // both are wrong for the owl, which dodges 25%
            var (area, owl) = Find("frost_owl");
            Assert.AreEqual(60, combat.HitChance(owl, style));
            long start = Held(session);
            int hits = 0, misses = 0, specials = 0;
            combat.Hit += mine => { if (mine) hits++; };
            combat.Missed += () => misses++;
            combat.Special.Used += (_, _, _) => specials++;
            UnityEngine.Random.InitState(2);
            Assert.IsTrue(combat.StartAreaCombat(area, owl, style), combat.LastMessage);
            for (int i = 0; i < 100_000 && combat.IsActive && hits + misses < 1200; i++)
            {
                int before = hits, gone = specials;
                combat.Tick(.05f);
                Assert.AreEqual(hits + misses, start - Held(session), $"after {hits} hits, {misses} misses and {specials} special attacks");
                if (specials > gone) Assert.Greater(hits, before, "the hit that a special attack goes off with is never dodged");
                if (i % 1000 == 0) Stay(session, level);
            }
            Assert.AreEqual(.4, misses / (double)(hits + misses), .03);
            Assert.Greater(specials, 50, "there were special attacks");

            var boss = RaidCatalog.Find("mirejaw"); // slashing, lightning and wind are right in its second part; piercing, water and ice wrong
            var raider = Fighter(style, 30, held, crossbow);
            raider.Combat.TakeType(style == "magic" ? CombatDamageType.Water : CombatDamageType.Piercing);
            int part = Enumerable.Range(0, boss.Phases).First(p => raider.Combat.MatchOf(boss.Foe(p, 30), style) == TypeMatch.Wrong);
            var me = new RaidFighter(raider, database, boss, 0, style, new System.Random(1));
            start = Held(raider);
            (hits, misses, specials) = (0, 0, 0);
            me.Struck += (strike, _) => { if (strike == RaidStrike.Hit) hits++; if (strike == RaidStrike.Missed) misses++; if (strike == RaidStrike.Special) specials++; };
            for (int i = 0; i < 8000 && !me.IsDown; i++)
            {
                me.Tick(.25f, new RaidMoment(boss.Foe(part, 30), 1, .001));
                Assert.AreEqual(hits + misses, start - Held(raider), $"in a group, after {hits} hits, {misses} misses and {specials} special attacks");
            }
            Assert.Greater(misses, 30);
            Assert.Greater(specials, 5);
        }

        // ---- Forecasts, with the switch on and off ----

        /// <summary>The runes last as long as it is said, and so many enemies are beaten in an hour: with an element that is right and with one that is wrong.</summary>
        [Test] public void RunesLastAsLongAsItSays() => Cases.Run(this);
        private void RunesLastAsLongAsItSays([Values(false, true)] bool dodge, [Values("frost_owl", "cave_troll", "tide_guard")] string id, [Values(true, false)] bool best)
        {
            EnemiesDodge.IsOn = dodge;
            var (area, enemy) = Find(id);
            int level = enemy.Level + 3;
            var session = Fighter("magic", level, 1500);
            var combat = session.Combat;
            combat.TakeType(DamageTypes.Elements.OrderBy(e => enemy.Spot.Bonus(e) * (best ? -1 : 1)).First());
            Stay(session, level);
            UnityEngine.Random.InitState(5);
            Assert.IsTrue(combat.StartAreaCombat(area, enemy, "magic"), combat.LastMessage);
            var said = combat.SuppliesNow[1];
            double wins = combat.EstimatedKillsPerHour;
            int t = 0, beaten = 0;
            combat.EnemyDefeated += _ => beaten++;
            for (; t < 4 * 3600 && combat.IsActive && combat.AmmoHeld("magic") > 0; t++) { combat.Tick(1f); if (t % 60 == 0) Stay(session, level); }
            Assert.That(t, Is.InRange(said.Seconds * .9, said.Seconds * 1.2), $"{combat.Element}: {said.Line}");
            Assert.That(beaten * 3600.0 / t, Is.InRange(wins * .95, wins * 1.05), $"{combat.Element}: wins an hour");
        }

        // The number of a run has spare potions in it: so many were drunk.
        private static int Drunk(RunNeed run) => run.Potions == 0 ? 0 : Enumerable.Range(1, run.Potions).First(n => n + n * CombatManager.SparePotionPercent / 100 + CombatManager.SparePotions >= run.Potions);

        /// <summary>No real run uses more runes or potions than it is said to need, whatever the element. Where none is needed one may be drunk, but nobody falls without it.</summary>
        [Test] public void NoRunTakesMoreThanItIsSaidToNeed() => Cases.Run(this);
        private void NoRunTakesMoreThanItIsSaidToNeed([Values(false, true)] bool dodge, [Values("sunken_mine", "spiritwood_hollow", "frostbound_crypt", "hollow_throne")] string id, [Values(true, false)] bool hasRunes)
        {
            EnemiesDodge.IsOn = dodge;
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            var session = Fighter("magic", Math.Min(99, dungeon.RecommendedLevel + 2), hasRunes ? 1_000_000 : 0);
            var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            foreach (var element in DamageTypes.Elements)
            {
                session.Combat.TakeType(element);
                var need = session.Combat.PlayOut(dungeon, "magic", potion, null, out long worst);
                Assert.AreEqual(hasRunes, worst > 0);
                for (int number = 1; number <= 40; number++)
                {
                    var run = session.Combat.PlayOut(dungeon, "magic", potion, number, out long used);
                    Assert.LessOrEqual(used, worst * 1.1 + 20, $"{element}, run {number}: runes");
                    if (need.Potions > 0) Assert.LessOrEqual(Drunk(run), need.Potions, $"{element}, run {number}: potions");
                    else Assert.IsFalse(session.Combat.PlayOut(dungeon, "magic", null, number, out _).CanFall, $"{element}, run {number}: without potions");
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InARaidTheRunesLastAsLongAsItSays(bool dodge)
        {
            EnemiesDodge.IsOn = dodge;
            var raider = Fighter("magic", 60, 300);
            raider.Combat.TakeType(CombatDamageType.Fire); // not right in its first part
            var storm = RaidCatalog.Find("galeshriek");
            var me = new RaidFighter(raider, database, storm, 1, "magic", new System.Random(3));
            var now = new RaidMoment(storm.Foe(0, 60), 1, 1);
            me.Tick(1f, now);
            double said = me.Supplies[1].Seconds, t = 1;
            for (; t < 4 * 3600 && !me.IsDown && raider.Combat.AmmoHeld("magic") > 0; t++) me.Tick(1f, now);
            Assert.That(t, Is.InRange(said * .9, said * 1.2));
        }

        // ---- A mage without runes ----

        /// <summary>
        /// Weak spells have no element: every enemy of a dungeon dodges them as often as any plain hit, whatever element is chosen, and the dungeon is judged with that. A potion
        /// that is called strong enough then does not fail him in hundreds of real runs.
        /// </summary>
        [Test] public void AMageWithoutRunesIsJudgedAsHeFights() => Cases.Run(this);
        private void AMageWithoutRunesIsJudgedAsHeFights([Values(false, true)] bool dodge, [ValueSource(nameof(DungeonIds))] string id)
        {
            EnemiesDodge.IsOn = dodge;
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            var session = Fighter("magic", Math.Min(99, dungeon.RecommendedLevel + 2), 0);
            var combat = session.Combat;
            var needs = new List<int>();
            foreach (var element in DamageTypes.Elements)
            {
                combat.TakeType(element);
                foreach (var wave in dungeon.Waves)
                    Assert.AreEqual((dodge ? 100 - wave.Enemy.Spot.Dodge : 100, 0), (combat.HitChance(wave.Enemy, "magic"), combat.WeakBonus(wave.Enemy, "magic")), $"{element} against {wave.Enemy.Id}");
                needs.Add(combat.NeedOf(dungeon, "magic").Potions);
            }
            Assert.AreEqual(1, needs.Distinct().Count(), "the element makes no difference: " + string.Join(" ", needs));
            var strong = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).FirstOrDefault(p => combat.IsStrongEnough(p, dungeon, "magic"));
            Assert.IsNotNull(strong, "there is a potion that does");
            var row = new RunStart { Health = combat.PlayerMaximumHealth };
            UnityEngine.Random.InitState(8);
            int falls = Enumerable.Range(1, 300).Count(number => combat.PlayOut(dungeon, "magic", strong, number, out _, row).CanFall);
            Assert.AreEqual(0, falls, $"of 300 runs with {strong.Id}");
        }

        /// <summary>Really played, with weak spells from the first hit on: nobody falls while there are potions, they last about as long as it says, and then the mage falls.</summary>
        [Test] public void WithoutRunesTheRunsLastAsLongAsItSays() => Cases.Run(this);
        private void WithoutRunesTheRunsLastAsLongAsItSays([Values(false, true)] bool dodge, [Values("frostbound_crypt", "hollow_throne")] string id)
        {
            EnemiesDodge.IsOn = dodge;
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            int level = Math.Min(99, dungeon.RecommendedLevel + 2);
            var session = Fighter("magic", level, 0);
            DungeonSimulation.Open(session, id);
            var combat = session.Combat;
            var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            Assert.IsTrue(combat.IsStrongEnough(potion, dungeon, "magic"), potion.Id);
            const int runs = 4;
            long held = combat.NeedOf(dungeon, "magic").Potions * runs;
            session.Inventory.Set(potion.Id, held);
            UnityEngine.Random.InitState(9);
            Assert.IsTrue(combat.StartDungeon(dungeon, "magic"), combat.LastMessage);
            session.WorkGoals.SetRunsUntilFall(WorkGoals.DungeonId(id), "magic");
            Assert.AreEqual("Runes: none", combat.SuppliesNow[1].Line);
            var said = combat.SuppliesNow[0];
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
            Assert.IsTrue(combat.IsActive, $"second {t}, {session.Inventory.Count(potion.Id)} of {held} potions left: {said.Line}");
            Assert.That(t, Is.InRange(said.Seconds * .75, said.Seconds * 1.8), $"{held} {potion.Id}: {said.Line}"); // as in EnemiesDodgeTests
            Assert.GreaterOrEqual(combat.DefeatedCount(id) - 1000, runs, "potions for so many runs, as the need of one says"); // 1,000 were in the book before
            Live(() => true, 24 * 3600);
            Assert.IsTrue(combat.IsDead, "without potions he falls");
        }

        // ---- What the player reads ----

        [Test]
        public void TheWordsForWeakSpellsWhenEnemiesDodge()
        {
            EnemiesDodge.IsOn = true;
            var combat = Fighter("magic", 60, 0).Combat;
            CombatEnemyDefinition Foe(CombatDamageType right, params CombatDamageType[] wrong) =>
                new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(15, new[] { right }, wrong));
            Assert.AreEqual(("Your hit chance is 85%. Water would be right for it, but you need water runes for that.", false), combat.MatchupText(Foe(CombatDamageType.Water, CombatDamageType.Fire), "magic"));
            Assert.AreEqual("Without fire runes your spells have no element. That is right in no part of this fight.", combat.RightPartsText(RaidCatalog.Find("mirejaw"), "magic"));
            foreach (var dungeon in database.Dungeons)
                StringAssert.IsMatch(@"^Best here: (\w+), but you need \1 runes for that\. Right for \d of \d(, wrong for \d)?\.$", combat.BestTypeText(dungeon, "magic"), dungeon.Id);
        }

        // ---- An old save ----

        /// <summary>
        /// A whole save of the version before both (35, a mage in a fight with water, as the published game wrote it): only the marks of the new rules are other ones than before,
        /// and each piece of news is told once.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ASaveOfVersion35LosesNothing(bool dodge)
        {
            EnemiesDodge.IsOn = dodge;
            var old = JsonUtility.FromJson<SaveData>(File.ReadAllText("Assets/Pachari/Tests/EditMode/OldSaves/version35.json"));
            Assert.AreEqual((35, false, false, false), (old.version, old.runeRuleTold, old.firstRunesGiven, old.dodgeTold));
            var session = GameSession.FromSave(0, old, database);
            var now = session.ToSaveData(old.LastSavedUtc);
            string Json(System.Reflection.FieldInfo field, SaveData of)
            {
                var alone = new SaveData();
                foreach (var other in Fields) other.SetValue(alone, other.FieldType.IsValueType ? Activator.CreateInstance(other.FieldType) : null);
                field.SetValue(alone, field.GetValue(of));
                return JsonUtility.ToJson(alone);
            }
            var before = JsonUtility.FromJson<SaveData>(File.ReadAllText("Assets/Pachari/Tests/EditMode/OldSaves/version35.json")); // loading may have changed the other one
            // The clock, and the merchant who came nearer in the meantime.
            var changed = Fields.Where(f => Json(f, before) != Json(f, now)).Select(f => f.Name).Except(new[] { "lastSavedUtcTicks", "clockMarkUtcTicks", "merchantArrivalIn" }).ToList();
            CollectionAssert.AreEquivalent(new[] { "version", "firstRunesGiven" }.Concat(dodge ? new[] { "dodgeTold" } : new string[0]), changed);
            Assert.AreEqual((36, CombatDamageType.Water, CombatDamageType.Slashing, true), (now.version, session.Combat.Element, session.Combat.ArrowPoints, session.Combat.IsActive));
            Assert.AreEqual((1, dodge ? 1 : 0, 0), (session.LoadNotes.Count(n => n == AmmoWords.RunesNote), session.LoadNotes.Count(n => n == CombatManager.DodgeNote), session.LoadNotes.Count(n => n == GameSession.ArrowsNote)));
            Assert.IsFalse(now.runeRuleTold, "the time away is still owed by the old rule");

            // The time away: his spells were free then, and he had an element. From then on he needs runes.
            Assert.AreEqual((true, CombatDamageType.Water), (session.Combat.OldRuneRule, session.Combat.DamageTypeOf("magic")));
            var report = session.ApplyOfflineProgress(old.LastSavedUtc, old.LastSavedUtc.AddHours(2));
            Assert.Greater(report.Fight.Kills, 100);
            Assert.AreEqual((false, true), (session.Combat.OldRuneRule, session.Combat.IsMakeshift("magic")));
            var next = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(old.LastSavedUtc.AddHours(2)))), database);
            CollectionAssert.IsEmpty(next.LoadNotes.Where(n => n == AmmoWords.RunesNote || n == CombatManager.DodgeNote));
            Assert.IsFalse(next.Combat.OldRuneRule);
        }

        private static readonly System.Reflection.FieldInfo[] Fields = typeof(SaveData).GetFields().Where(f => !f.IsStatic).ToArray();
    }
}
