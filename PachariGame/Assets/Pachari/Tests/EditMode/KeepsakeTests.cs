using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Something to keep beside one random event in ten: how often, what, that it waits, and what it does to the hours for a map.</summary>
    public class KeepsakeTests
    {
        private SkillDatabase database;
        private GameSession session;
        private RandomEvents Events => session.Events;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Tester", DateTime.UtcNow, database);
            Events.Random = new System.Random(11);
            session.Maps.Dice = new System.Random(12);
        }

        private SkillAction Stone => database.FindAction("mining.stone");

        private Keepsake Next(string id = null)
        {
            Assert.IsTrue(Events.Appear(Stone, id));
            Events.Choose(0);
            return Events.LastKeepsake;
        }

        [Test]
        public void OneEventInTenHasOne()
        {
            int with = 0;
            const int events = 6000;
            for (int i = 0; i < events; i++)
            {
                Assert.IsTrue(Events.Appear(Stone));
                if (Events.HasKeepsake) with++;
                Events.Leave();
            }
            Assert.That(with * 100.0 / events, Is.InRange(8.5, 11.5));
        }

        [Test]
        public void EachKindReallyComesIntoThePlayersHands()
        {
            Events.KeepsakeRoll = () => 0;
            var seen = new HashSet<KeepsakeKind>();
            for (int i = 0; i < 40; i++)
            {
                int pieces = session.Maps.Pieces, pages = session.Stories.FoundCount, looks = session.Wardrobe.OwnedIds.Count();
                var found = Next();
                Assert.IsNotNull(found);
                seen.Add(found.Kind);
                Assert.AreEqual(pieces + (found.Kind == KeepsakeKind.MapPiece ? 1 : 0), session.Maps.Pieces);
                Assert.AreEqual(pages + (found.Kind == KeepsakeKind.StoryPage ? 1 : 0), session.Stories.FoundCount);
                Assert.AreEqual(looks + (found.Kind == KeepsakeKind.Dye ? 1 : 0), session.Wardrobe.OwnedIds.Count());
                if (found.Kind == KeepsakeKind.StoryPage) Assert.IsTrue(session.Stories.Has(found.Page));
                if (found.Kind == KeepsakeKind.Dye) Assert.IsTrue(session.Wardrobe.Owns(found.Dye.Id));
                Assert.Greater(found.Text.Length, 20);
            }
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void ItComesOnTopOfTheUsualAlsoWhenARiskyAnswerFails()
        {
            Events.KeepsakeRoll = () => 0;
            int failed = 0;
            for (int i = 0; i < 24; i++)
            {
                Events.Appear(Stone, i % 2 == 0 ? "shiny_crow" : "old_master");
                int risky = Array.FindIndex(Events.Waiting.Choices, c => c.IsRisky);
                string miss = Events.Waiting.Choices[risky].Failed;
                if (Events.Choose(risky) != miss) continue;
                failed++;
                Assert.IsNotNull(Events.LastKeepsake);
            }
            Assert.Greater(failed, 8);
            Events.KeepsakeRoll = () => 1;
            Assert.IsNull(Next(), "a plain event has none, and the last one is not told again");
        }

        [Test]
        public void ItWaitsUntilItIsAnswered()
        {
            Events.KeepsakeRoll = () => 0;
            Events.Appear(Stone);
            for (int i = 0; i < 1000; i++) Events.Tick(60, false);
            Assert.IsNotNull(Events.Waiting);
            Assert.IsNotNull(Events.Choose(0));
            Assert.IsNotNull(Events.LastKeepsake);
        }

        [Test]
        public void ASaveKeepsWhatItWillBe()
        {
            Events.KeepsakeRoll = () => 0;
            for (int i = 0; i < 12; i++)
            {
                Events.Appear(Stone);
                var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
                Assert.IsTrue(again.Events.HasKeepsake);
                again.Events.Choose(0);
                Events.Choose(0);
                Assert.AreEqual(Events.LastKeepsake.Text, again.Events.LastKeepsake.Text);
            }
        }

        [Test]
        public void AnEventWaitingInAnOldSaveIsAPlainOne()
        {
            Events.KeepsakeRoll = () => 0;
            Events.Appear(Stone);
            string json = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\"randomEventKeepsake\":\\d+", "");
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), database);
            Assert.IsNotNull(old.Events.Waiting);
            Assert.IsFalse(old.Events.HasKeepsake);
        }

        [Test]
        public void TheEndOfAStoryAndTheDearestDyesAreNeverGivenAndNothingComesTwice()
        {
            Events.KeepsakeRoll = () => 0;
            var pages = new HashSet<string>();
            var dyes = new HashSet<string>();
            for (int i = 0; i < 400; i++)
            {
                var found = Next();
                if (found == null) continue;
                if (found.Kind == KeepsakeKind.StoryPage) { Assert.AreNotEqual(found.Page.Story.Pages.Last(), found.Page); Assert.IsTrue(pages.Add(found.Page.Id)); }
                if (found.Kind == KeepsakeKind.Dye) { Assert.LessOrEqual(found.Dye.GoldCost, RandomEvents.DearestDye); Assert.IsTrue(dyes.Add(found.Dye.Id)); }
            }
            Assert.AreEqual(Stories.All.Sum(s => s.Pages.Count - 1), pages.Count);
            Assert.AreEqual(Wardrobe.Items.Count(i => i.IsDye && i.GoldCost <= RandomEvents.DearestDye), dyes.Count);
            int have = session.Maps.Pieces, more = 0;
            for (int i = 0; i < 900; i++) if (Next() is { } found) { Assert.AreEqual(KeepsakeKind.MapPiece, found.Kind); more++; }
            Assert.AreEqual(have + more, session.Maps.Pieces);
            Assert.That(more, Is.InRange(240, 360), "still a third: having it all does not turn everything into map pieces");
        }

        /// <summary>The rule: about seven hours of work for a whole map. Played with the game open the whole time and every event answered at once, which is the most there can be.</summary>
        [Test]
        public void AWholeMapStillTakesSixAndAHalfToSevenHours()
        {
            Assert.IsTrue(session.Runner.TryStart(Stone));
            const double hours = 20000;
            const float step = 60;
            for (double t = 0; t < hours * 3600; t += step)
            {
                Events.Tick(step, false);
                if (Events.Waiting != null) Events.Choose(0);
                session.Maps.Work("mining", step);
            }
            double perMap = hours / (session.Maps.Pieces / (double)TreasureMaps.PiecesPerMap);
            Debug.Log($"KEEPSAKES {perMap:0.00} hours of open play for a whole map, 7 without");
            Assert.That(perMap, Is.InRange(6.3, 6.9));
        }
    }
}
