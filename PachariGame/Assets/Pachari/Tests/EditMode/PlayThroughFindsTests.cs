using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Small things found while the whole story was played: names told too early, and entries cut in the middle.</summary>
    public class PlayThroughFindsTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Finds", DateTime.UtcNow, database);
        }

        private void ComeToAct(int act) => session.Quests.Restore(session.Quests.Definitions.Where(q => q.ActNumber < act)
            .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList(), 0);

        [Test]
        public void AnAchievementNamesNoActThatIsStillToCome()
        {
            var acts = AchievementCatalog.All.Where(a => a.Act > 0).ToList();
            CollectionAssert.AreEqual(new[] { 1, 4, 8, 12 }, acts.Select(a => a.Act));
            foreach (int now in new[] { 1, 4, 7, 8, 12 })
            {
                ComeToAct(now);
                foreach (var achievement in acts)
                {
                    string title = session.Quests.Definitions.First(q => q.ActNumber == achievement.Act).ActTitle;
                    Assert.AreEqual(achievement.Act <= now ? title : $"Act {achievement.Act}", achievement.NameFor(session), $"in act {now}");
                    StringAssert.DoesNotContain(title, achievement.Text);
                    Assert.AreEqual(achievement.Act < now ? 1 : 0, achievement.Progress(session));
                }
            }
            Assert.AreEqual("Skilled Hands", AchievementCatalog.Find("level_30").NameFor(session), "all others keep their names");
        }

        [Test]
        public void TheCardOfAFriendWhoIsFurtherNamesNoneEither()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var holder = new GameObject("screen");
            try
            {
                holder.SetActive(false);
                var screen = holder.AddComponent<MainScreenController>();
                void Set(string name, object value) => typeof(MainScreenController).GetField(name, hidden).SetValue(screen, value);
                var body = new VisualElement();
                Set("currentSession", session);
                var game = holder.AddComponent<GameManager>();
                typeof(GameManager).GetField("database", hidden).SetValue(game, database);
                Set("game", game);
                Set("friendBody", body);
                var card = FriendCard.Of(session, database);
                card.Achievements.Clear();
                card.Achievements.AddRange(new[] { "act_1", "act_3", "level_30" });
                typeof(MainScreenController).GetMethod("DrawFriendFacts", hidden).Invoke(screen, new object[] { card });
                CollectionAssert.AreEquivalent(new[] { "The Greenwood Promise", "Act 8", "Skilled Hands" }, body.Query<Label>(className: "friend__achievement").ToList().Select(l => l.text));
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        [Test]
        public void TheLockedLastDungeonDoesNotNameTheLastQuest() =>
            Assert.AreEqual("Reach the last quest of the story", session.Combat.Gate("hollow_throne"));

        [Test]
        public void AnEntryOfTheListIsThereAsAWholeOrNotAtAll()
        {
            var ends = new[] { 100f, 210f, 300f };
            Assert.AreEqual(3, ForecastGoal.HowManyFit(ends, 300, 78), "all fit, and no word is needed");
            Assert.AreEqual(2, ForecastGoal.HowManyFit(ends, 299, 78));
            Assert.AreEqual(1, ForecastGoal.HowManyFit(ends, 287, 78), "the second would leave no room for the word");
            Assert.AreEqual(0, ForecastGoal.HowManyFit(ends, 120, 78));
            Assert.AreEqual(0, ForecastGoal.HowManyFit(Array.Empty<float>(), 0, 78));
        }
    }
}
