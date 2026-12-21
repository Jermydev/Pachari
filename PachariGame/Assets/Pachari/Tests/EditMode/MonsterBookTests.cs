using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    public class MonsterBookTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [Test]
        public void EnemiesHaveFourStepsAndBossesHaveFewerKills()
        {
            var book = new MonsterBook(database, _ => 0);
            var normal = database.CombatAreas.SelectMany(a => a.Enemies).First(e => !e.IsBoss);
            var boss = database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy).First(e => e.IsBoss);
            CollectionAssert.AreEqual(new[] { 10, 100, 500, 2000 }, book.StepsFor(normal));
            CollectionAssert.AreEqual(new[] { 1, 5, 20, 50 }, book.StepsFor(boss));
            Assert.AreEqual(0, book.StepsDone(normal, 9));
            Assert.AreEqual(1, book.StepsDone(normal, 10));
            Assert.AreEqual(3, book.StepsDone(normal, 1999));
            Assert.AreEqual(4, book.StepsDone(normal, 2000));
            Assert.AreEqual(100, book.NextStep(normal, 10));
            Assert.AreEqual(0, book.NextStep(normal, 5000));
            Assert.AreEqual(4, book.StepsDone(boss, 50));
        }

        /// <summary>A dungeon with only enemies of its own is finished in the book after 50 runs, not after 2,000.</summary>
        [Test]
        public void FiftyRunsFinishADungeonWithEnemiesOfItsOwn()
        {
            var kills = new Dictionary<string, long>();
            var book = new MonsterBook(database, id => kills.TryGetValue(id, out long n) ? n : 0);
            foreach (string id in new[] { "clockwork_cellar", "frostbound_crypt", "buried_sun" })
            {
                foreach (var wave in database.Dungeons.Single(d => d.Id == id).Waves) kills[wave.Enemy.Id] = 49 * wave.Count;
                Assert.IsFalse(book.IsFinished(book.Places.Single(p => p.Id == id)), id);
                foreach (var wave in database.Dungeons.Single(d => d.Id == id).Waves) kills[wave.Enemy.Id] = 50 * wave.Count;
                Assert.IsTrue(book.IsFinished(book.Places.Single(p => p.Id == id)), id);
            }
        }

        [Test]
        public void AFinishedAreaPaysOnePercentOnlyForItsOwnEnemies()
        {
            var kills = new Dictionary<string, long>();
            var book = new MonsterBook(database, id => kills.TryGetValue(id, out long n) ? n : 0);
            var area = database.CombatAreas.First(a => a.Enemies.Count > 1);
            var place = book.Places.First(p => p.Id == area.Id);
            Assert.AreEqual(0, book.GoldPercent(area.Enemies[0].Id));
            foreach (var enemy in place.Enemies.Skip(1)) kills[enemy.Id] = 2000;
            Assert.AreEqual(0, book.GoldPercent(area.Enemies[0].Id), "One enemy short");
            kills[place.Enemies[0].Id] = 1999;
            Assert.IsFalse(book.IsFinished(place));
            kills[place.Enemies[0].Id] = 2000;
            Assert.IsTrue(book.IsFinished(place));
            Assert.AreEqual(1 + book.PlacesOf(place.Enemies[0].Id).Count(p => p != place && book.IsFinished(p)), book.GoldPercent(place.Enemies[0].Id));
            var outsider = database.CombatAreas.SelectMany(a => a.Enemies).First(e => book.PlacesOf(e.Id).All(p => p != place));
            Assert.AreEqual(0, book.GoldPercent(outsider.Id), "Another area is not touched");
        }

        [Test]
        public void TheBonusIsGoldOnly()
        {
            // The book hands the combat code one number for gold: nothing in it can reach damage, defence or health.
            var combat = new CombatManager(new PlayerSkills(), new Inventory(), new EquipmentLoadout(), database);
            Assert.IsNull(combat.GoldBonusPercent, "Off until a session sets it");
            var fields = typeof(MonsterBook).GetProperties().Select(p => p.Name.ToLowerInvariant());
            Assert.IsFalse(fields.Any(n => n.Contains("damage") || n.Contains("health") || n.Contains("defence")));
        }

        [Test]
        public void TheGoldBonusPaysAKillAndCarriesTheRestOver()
        {
            long paid = 0, plain = 0;
            long Fight(int bonus)
            {
                long total = 0;
                var combat = new CombatManager(new PlayerSkills(), new Inventory(), new EquipmentLoadout(), database, g => total += g);
                combat.GoldBonusPercent = _ => bonus;
                var area = database.CombatAreas.First(a => a.Enemies.Count > 0 && combat.CanEnter(a.RequiredLevel, "melee"));
                Assert.IsTrue(combat.StartAreaCombat(area, area.Enemies[0], "melee"));
                int kills = 0;
                combat.EnemyDefeated += _ => kills++;
                var defeat = typeof(CombatManager).GetMethod("OnEnemyDefeated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                while (kills < 40) defeat.Invoke(combat, null);
                return total;
            }
            plain = Fight(0);
            paid = Fight(25);
            // 25% on 40 kills: a quarter more, to within one coin (the rest is carried between kills).
            Assert.That(paid, Is.EqualTo(plain + plain / 4).Within(1));
        }

        [Test]
        public void ASessionWiresTheBookToItsCombatKills()
        {
            var session = GameSession.CreateNew(0, "Book", DateTime.UtcNow, database);
            Assert.IsNotNull(session.Book);
            Assert.IsNotNull(session.Combat.GoldBonusPercent);
            Assert.AreEqual(0, session.Combat.GoldBonusPercent("slime"));
            Assert.AreEqual(database.CombatAreas.Count(a => a != null) + database.Dungeons.Count(d => d != null), session.Book.Places.Count);
        }
    }
}
