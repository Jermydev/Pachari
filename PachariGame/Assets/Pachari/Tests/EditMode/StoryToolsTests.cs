using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The developer tools of the story: to any act and back, and one quest further. After each of them the game stands as if it had been played so.</summary>
    public class StoryToolsTests
    {
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Tools", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(60));
            session.Inventory.Add("pine_logs", 77);
            for (int i = 0; i < 4; i++) session.TickContent(1.1f); // what the levels and the goods earn comes first
        }

        [TearDown] public void StoryOn() => StorySwitch.IsOn = true;

        private void Reload() => session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);

        // Gold, goods, skills, companions and the town: what the tools never touch.
        private string Kept() => string.Join("|", session.Gold, string.Join(",", session.Inventory.Slots.Select(i => i + session.Inventory.Count(i))), string.Join(",", session.Skills.All.Select(p => $"{p.Key}{session.Skills.GetXp(p.Key)}")),
            session.Town.TotalLevels, string.Join(",", session.Companions.FoundIds));

        // Everything that hangs on the story, in one text.
        private string Story() => string.Join("|", string.Join(",", Quests.AllProgress.OrderBy(p => p.id).Select(p => $"{p.id} {p.claimed} {p.progress}")), Quests.CurrentStop, Quests.ActNews, Quests.LastActWaits, Quests.StoryFrom,
            session.Fire.Waiting?.Id, session.Fire.PrologueWaits, session.Fire.BeginningWaits, session.Fire.NightsSeen, string.Join(",", session.People.Met.Select(p => p.Id)), session.Companions.FreeGiven,
            string.Join(",", session.Achievements.Earned.OrderBy(a => a)), session.Titles.Shown, session.Combat.DefeatedCount(LastAct.DungeonOpenRecord));

        private void AssertStandsAt(int act, string when)
        {
            foreach (var quest in Quests.Definitions) Assert.AreEqual(quest.ActNumber < act, Quests.GetProgress(quest.Id)?.claimed == true, $"{when}: {quest.Id}");
            Assert.AreEqual(Quests.Definitions.FirstOrDefault(q => q.ActNumber == act), Quests.Current, when);
            Assert.AreEqual(act <= 12 ? 1 : 0, Quests.GetActiveOrAvailable().Count(), when);
            Assert.AreEqual(Math.Min(act, 12), Quests.CurrentActNumber, when);
            Assert.AreEqual((0, false, act > 12), (Quests.ActNews, Quests.LastActWaits, Quests.IsAllDone), when);
            Assert.AreEqual((act <= 1, act <= 1), (session.Fire.PrologueWaits, session.Fire.BeginningWaits), when);
            foreach (var page in session.Fire.All)
            {
                Assert.AreEqual(page.Act < act || page.IsAtBeginning && page.Act == act && act > 1, session.Fire.HasCome(page), $"{when}: {page.Title}");
                if (page.Act < act) Assert.IsTrue(session.Fire.IsBehind(page), $"{when}: {page.Title} does not come again");
                else Assert.IsFalse(session.Fire.IsBehind(page), $"{when}: {page.Title} was never read");
            }
            Assert.AreEqual(act > 1, session.Companions.FreeGiven, when);
            foreach (var feat in AchievementCatalog.All.Where(a => a.Act > 0)) Assert.AreEqual(feat.Act < act, session.Achievements.IsEarned(feat.Id), $"{when}: {feat.Id}");
            Assert.AreEqual(act > 12, session.Titles.IsEarned("feat.act_4"), when);
            Assert.AreEqual(act > 12 ? "" : "Reach the last quest of the story", session.Combat.Gate("hollow_throne"), when);
        }

        [Test]
        public void TheTownHallStandsWhenItsQuestIsFinishedByTheTool()
        {
            session.GoToAct(1);
            for (int i = 0; Quests.Current.Id != TownHallEndsActOne.QuestId; i++) { Assert.Less(i, 40); Assert.IsTrue(session.FinishQuestNow()); }
            Assert.AreEqual(0, session.Town.GetLevel(TownConditions.Hall), "not before its quest");
            Assert.IsTrue(session.FinishQuestNow());
            Assert.AreEqual(1, session.Town.GetLevel(TownConditions.Hall));
            Assert.IsTrue(Quests.IsActFinished(1));
            session.GoToAct(1);
            session.Town.SetLevel(TownConditions.Hall, 3);
            for (int i = 0; !Quests.IsActFinished(1); i++) { Assert.Less(i, 40); Assert.IsTrue(session.FinishQuestNow()); }
            Assert.AreEqual(3, session.Town.GetLevel(TownConditions.Hall), "a higher hall stays");
        }

        [Test]
        public void EveryActCanBeReachedForwardAndBack([Values(true, false)] bool story)
        {
            StorySwitch.IsOn = story;
            string kept = Kept();
            foreach (int act in Enumerable.Range(1, GameSession.EndOfTheStory).Concat(new[] { 7, 12, 3, 13, 1, 5, 2 }))
            {
                string when = $"act {act}";
                session.GoToAct(act);
                if (story) AssertStandsAt(act, when);
                Assert.AreEqual(kept, Kept(), $"{when}: nothing is given or taken");
                string before = Story();
                session.TickContent(1.1f);
                Assert.AreEqual(kept, Kept(), $"{when}: and nothing comes a moment later");
                Reload();
                Quests.TakeNext();
                if (story) AssertStandsAt(act, when + ", loaded");
                if (act < 12) Assert.AreEqual(before, Story(), $"{when}: the same after saving and loading");
            }
        }

        [Test]
        public void ResetIsTheStoryOfANewGame()
        {
            string fresh = Story();
            session.GoToAct(9);
            foreach (var page in session.Fire.All.Where(session.Fire.HasCome).ToList()) session.Fire.Saw(page);
            foreach (var person in session.People.Met) session.People.Read(person);
            Assert.IsTrue(session.Titles.Choose("feat.act_4") == false && session.Fire.NightsSeen > 0);
            session.ResetStory();
            Assert.AreEqual(fresh, Story());
            Assert.IsFalse(session.People.HasAnyNews && !StorySwitch.IsOn);
        }

        [Test]
        public void WhatStandsForTheEndComesDownWhenTheStoryStartsAgain()
        {
            session.GoToAct(GameSession.EndOfTheStory);
            Assert.IsTrue(session.Titles.Choose("feat.act_4"));
            var lamp = session.Trophies.Catalog.Find("feat.act_4");
            Assert.IsTrue(session.Trophies.Put(0, lamp));
            session.GoToAct(4);
            Assert.IsNull(session.Titles.Chosen);
            Assert.IsNull(session.Trophies.At(0));
        }

        [Test]
        public void FinishingQuestAfterQuestIsTheWholeStoryWithItsRewards()
        {
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, 0); // no level holds the tool up
            session.ResetStory();
            var ended = new List<int>();
            long gold = session.Gold, pay = 0;
            for (int i = 0; !Quests.IsAllDone; i++)
            {
                Assert.Less(i, 200);
                if (Quests.LastActWaits) { Assert.IsFalse(session.FinishQuestNow()); Quests.BeginLastAct(); }
                var quest = Quests.Current;
                int more = TownBonuses.QuestGoldPercent(session.Town); // the Town Hall stands from the end of act 1 on
                Assert.IsTrue(session.FinishQuestNow(), $"{quest.Id}: {Quests.LastMessage}");
                Assert.IsTrue(Quests.GetProgress(quest.Id).claimed);
                foreach (long gift in new[] { quest.GoldReward, quest.IsActFinal ? quest.ActGoldReward : 0 }) pay += gift + gift * more / 100;
                if (Quests.ActNews > 0) { ended.Add(Quests.ActNews); Quests.ActSeen(); }
                if (i % 9 == 0) { Reload(); Quests.TakeNext(); }
                foreach (string item in session.Inventory.Slots.ToList()) session.Inventory.Set(item, 0);
            }
            CollectionAssert.AreEqual(Enumerable.Range(1, 12), ended, "every act tells its end");
            Assert.AreEqual(pay, session.Gold - gold);
            Assert.IsFalse(session.FinishQuestNow(), "nothing is left");
        }

        [Test]
        public void ThePresentOfActOneComesAgainAndNobodyLeaves()
        {
            void FinishActOne() { while (!Quests.IsActFinished(1)) Assert.IsTrue(session.FinishQuestNow(), Quests.LastMessage); session.TickContent(1.1f); }
            session.ResetStory();
            FinishActOne();
            Assert.AreEqual(1, session.Companions.FoundCount);
            session.ResetStory();
            Assert.AreEqual(1, session.Companions.FoundCount, "a friend stays");
            FinishActOne();
            Assert.AreEqual(2, session.Companions.FoundCount);
            session.GoToAct(6);
            session.TickContent(1.1f);
            Assert.AreEqual(2, session.Companions.FoundCount, "an act that was passed over gives nothing");
        }
    }

    /// <summary>The same tools in the debug menu.</summary>
    public class StoryToolsMenuTests : PageTests
    {
        private GameSession session;
        [SetUp] public void Begin() { session = Play(60, false); Set("bankRow", null); }
        [TearDown] public void StoryOn() => StorySwitch.IsOn = true;

        private VisualElement Window => root.Q("act-ending");

        [Test]
        public void TheMenuHasThemAndAJumpShowsTheBoardAndTheBeginningOfTheAct()
        {
            foreach (string name in new[] { "debug-story-finish", "debug-story-reset", "debug-story-act", "debug-story-go" }) Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(GameSession.EndOfTheStory, root.Q<DropdownField>("debug-story-act").choices.Count);
            Call("GoToActNow", 7);
            var first = session.Quests.Definitions.First(q => q.ActNumber == 7);
            Assert.AreEqual(first.ActTitle, Window.Q<Label>(className: "modal__title").text);
            Assert.AreEqual(first.Title, root.Q("quest-tab-story").Q<Label>(className: "quest-story-tab__quest").text);
            for (int i = 0; Window != null; i++) { Assert.Less(i, 5); Call("CloseActEnding"); }
            Assert.IsNull(session.Fire.Waiting, "the page at the beginning of the act was in it");
            Call("GoToActNow", GameSession.EndOfTheStory);
            Assert.IsNull(Window);
            Call("GoToActNow", 1);
            Call("ShowPrologue");
            Assert.IsNotNull(Window, "as in a new game");
        }

        [Test]
        public void FinishGoesThroughAnActAndShowsItsEnd()
        {
            Call("GoToActNow", 11);
            while (Window != null) Call("CloseActEnding");
            for (int i = 0; !session.Quests.IsActFinished(11); i++) { Assert.Less(i, 20); Call("FinishStoryQuest"); }
            Call("FinishStoryQuest");
            Assert.IsNotNull(Window, "the end of the act first");
            while (Window != null) Call("CloseActEnding");
            Assert.IsTrue(session.Quests.LastActWaits);
            Call("FinishStoryQuest");
            Assert.IsNotNull(Window, "then the sign of the last act");
            while (Window != null) Call("CloseActEnding");
            Assert.AreEqual(12, session.Quests.Current.ActNumber);
        }
    }
}
