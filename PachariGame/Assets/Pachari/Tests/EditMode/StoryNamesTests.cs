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
            session.Quests.Restore(session.Quests.Definitions.Where(q => q.Stop < quest.Stop).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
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
            foreach (string name in new[] { Rider, Lady }) Assert.GreaterOrEqual(lists.Count(l => l.Contains(name)), 5, name);
        }

        [TestCase(Kester, "Kester", Rider, "quest.act3.antler_saint")]
        [TestCase(Veyra, "Veyra", Lady, "quest.act4.hollow-throne")]
        public void TheNameComesWithTheQuestOrWithTheWin(string id, string name, string until, string questId)
        {
            var session = New();
            Assert.AreEqual(until, Boss(id).DisplayName);
            ComeTo(session, session.Quests.Definitions.Last(q => q.Stop < session.Quests.Definitions.Single(x => x.Id == questId).Stop).Id);
            Assert.AreEqual(until, Boss(id).DisplayName, "one step before");
            ComeTo(session, questId);
            Assert.AreEqual(name, Boss(id).DisplayName);
            var dungeon = database.Dungeons.Single(d => d.Waves.Any(w => w.Enemy.Id == id));
            StringAssert.StartsWith($"Defeat {name} to win", dungeon.Description);
            Assert.AreEqual(name, session.Trophies.Catalog.Find("dungeon." + dungeon.Id).Name);

            session = New();
            Assert.AreEqual(until, Boss(id).DisplayName, "every profile reads its own");
            StringAssert.StartsWith($"Defeat {until} to win", dungeon.Description);
            session.Combat.Records[id] = 1;
            Assert.AreEqual(name, Boss(id).DisplayName, "beaten before the story came there");
            Assert.AreEqual(name, session.Trophies.Catalog.Find("dungeon." + dungeon.Id).Name);
        }

        [Test]
        public void TheOthersKeepTheirNames()
        {
            New();
            Assert.AreEqual("The Burning Man", Boss("eclipse_queen").DisplayName);
            Assert.AreEqual("The Astral Hydra", Boss("astral_hydra").DisplayName);
        }
    }
}
