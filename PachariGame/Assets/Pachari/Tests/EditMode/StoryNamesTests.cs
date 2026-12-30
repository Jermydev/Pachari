using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Kester and Veyra have another name as bosses until the player has beaten them or the story names them, on every list.</summary>
    public class StoryNamesTests
    {
        private const string Kester = "antler_saint", Veyra = "hollow_sovereign", Rider = "The Black Rider", Lady = "The Lady of the House";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
        private CombatEnemyDefinition Boss(string id) => database.Dungeons.SelectMany(d => d.Waves).Single(w => w.Enemy.Id == id).Enemy;
        private static void ComeTo(GameSession session, string questId)
        {
            var quest = session.Quests.Definitions.Single(q => q.Id == questId);
            session.Quests.Restore(session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
        }

        // All that names a boss and can be read from the first day.
        private IEnumerable<string> EveryList(GameSession session) => new EverythingSearch(session, database).All.Select(e => $"search: {e.Name}, {e.Note}")
            .Concat(session.Trophies.Catalog.All.Select(t => $"trophy: {t.Name}, {t.How}"))
            .Concat(session.Book.Places.SelectMany(p => p.Enemies).Select(e => "monster book: " + e.DisplayName))
            .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => $"dungeon: {w.Enemy.DisplayName}").Append("dungeon: " + d.Description)))
            .Concat(session.Raids.Dungeons.SelectMany(b => new[] { $"with friends: {b.Name}, {b.Description}" }))
            .Concat(session.Quests.Shown.Select(q => "goal: " + NextSteps.Goal(session, database, q)?.text));

        [Test]
        public void ANewPlayerReadsNoNameOfALaterAct()
        {
            var lists = EveryList(New()).ToList();
            foreach (string line in lists) StringAssert.DoesNotMatch(@"\bKester\b|\bVeyra\b(?!'s)", line);
            foreach (string line in lists) StringAssert.DoesNotMatch("Man on Fire|Burning Man|Lantern Warden|Black Rider|Lady of the House|Defeat .*(Karn|Hroth|Tock|Neferis|Hydra|Drowned Crown)", line);
            Assert.GreaterOrEqual(lists.Count(l => l.StartsWith("monster book: ???")), 10);
            Assert.IsTrue(lists.Any(l => l.Contains("Ghelbak")), "the boss of the first act is no secret");
        }

        [TestCase(Kester, "Kester", Rider, "quest.act3.antler_saint")]
        [TestCase(Veyra, "Veyra", Lady, "quest.act4.hollow-throne")]
        public void TheNameComesWithTheQuestOrWithTheWin(string id, string name, string until, string questId)
        {
            var session = New();
            Assert.AreEqual("???", Boss(id).DisplayName);
            ComeTo(session, session.Quests.Definitions.Last(q => q.Stop < session.Quests.Definitions.Single(x => x.Id == questId).Stop).Id);
            Assert.AreEqual(until, Boss(id).DisplayName, "one step before");
            ComeTo(session, questId);
            Assert.AreEqual(name, Boss(id).DisplayName);
            var dungeon = database.Dungeons.Single(d => d.Waves.Any(w => w.Enemy.Id == id));
            StringAssert.StartsWith($"Defeat {name} to win", dungeon.Description);
            Assert.AreEqual(name, session.Trophies.Catalog.Find("dungeon." + dungeon.Id).Name);

            session = New();
            Assert.AreEqual("???", Boss(id).DisplayName, "every profile reads its own");
            StringAssert.StartsWith("Defeat its master to win", dungeon.Description);
            session.Combat.Records[id] = 1;
            Assert.AreEqual(name, Boss(id).DisplayName, "beaten before the story came there");
            Assert.AreEqual(name, session.Trophies.Catalog.Find("dungeon." + dungeon.Id).Name);
        }

        [Test]
        public void EveryBossOfAnActIsHiddenUntilItsActBegins()
        {
            var session = New();
            foreach (var last in session.Quests.Definitions.Where(q => q.IsActFinal && !string.IsNullOrEmpty(q.TargetEnemyId)))
            {
                string id = last.TargetEnemyId;
                var first = session.Quests.Definitions.First(q => q.ActNumber == last.ActNumber);
                ComeTo(session, first.Id);
                bool late = id == "eclipse_queen"; // who he is, is told directly before the fight
                Assert.AreEqual(late, StoryNames.IsHidden(id), $"{id} in its act");
                ComeTo(session, last.Id);
                Assert.IsFalse(StoryNames.IsHidden(id), id);
                if (last.ActNumber == 1) continue;
                ComeTo(session, session.Quests.Definitions.Last(q => q.ActNumber == last.ActNumber - 1).Id);
                Assert.IsTrue(StoryNames.IsHidden(id), $"{id} before its act");
                Assert.AreEqual("???", Boss(id).DisplayName);
                Assert.AreNotEqual(database.Dungeons.SelectMany(d => d.Waves).First(w => w.Enemy.Id == "hobgoblin_chief").Enemy.Icon, Boss(id).Icon);
                Assert.AreEqual("unknown", Boss(id).Icon.name, "a dark outline");
                Assert.Greater(Boss(id).Level, 0);
                session.Combat.Records[id] = 1;
                Assert.IsFalse(StoryNames.IsHidden(id), "beaten in an older save");
                Assert.AreNotEqual("unknown", Boss(id).Icon.name);
                session.Combat.Records.Remove(id);
            }
        }

        /// <summary>The owner's choice of 30 December 2026; the id stays, because it is in the saves.</summary>
        [Test]
        public void TheManOnFireHasHisNewNameEverywhere()
        {
            var session = New();
            session.Combat.Records["eclipse_queen"] = 1;
            var dungeon = database.Dungeons.Single(d => d.Id == "void_citadel");
            Assert.AreEqual("The Man on Fire", Boss("eclipse_queen").DisplayName);
            Assert.AreEqual("Defeat the Man on Fire to win the Eclipse Coffer.", dungeon.Description);
            Assert.AreEqual("The Man on Fire", session.Trophies.Catalog.Find("dungeon.void_citadel").Name);
            var lists = EveryList(session).ToList();
            Assert.IsTrue(lists.Any(l => l.Contains("Man on Fire")));
            foreach (string line in lists) StringAssert.DoesNotContain("Burning Man", line);
        }

        [Test]
        public void WhoeverStandsBeforeAHiddenBossSeesIt()
        {
            var session = New();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            var boss = Boss("eclipse_queen");
            var dungeon = database.Dungeons.Single(d => d.Waves.Any(w => w.Enemy == boss));
            Assert.IsTrue(StoryNames.IsHidden(boss.Id));
            Assert.IsNull(BossRules.ToShow(dungeon, session.Combat), "the citadel is still locked");
            var field = typeof(CombatManager).GetProperty("CurrentEnemy");
            field.SetValue(session.Combat, boss);
            Assert.AreEqual("The Man on Fire", boss.DisplayName);
            Assert.IsNotNull(BossRules.ToShow(dungeon, session.Combat));
            field.SetValue(session.Combat, null);
            Assert.AreEqual("???", boss.DisplayName);
        }
    }
}
