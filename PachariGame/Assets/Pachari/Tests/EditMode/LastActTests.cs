using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Act 12 waits on the Quest Board until the player opens it. Nothing else waits for it, and nobody who was in it already is sent back.</summary>
    public class LastActTests : PageTests
    {
        private GameSession session;
        private QuestJournal Quests => session.Quests;
        private QuestDefinition Boss => Quests.Definitions.Single(q => q.ActNumber == 11 && q.IsActFinal);
        private IEnumerable<QuestDefinition> Act12 => Quests.Definitions.Where(q => q.ActNumber == 12);
        private Button Sign => root.Q<Button>("quest-fire");
        private VisualElement Window => root.Q("act-ending");
        private string Title => Window?.Q<Label>(className: "modal__title")?.text;

        private void Take(GameSession taken)
        {
            session = taken;
            Call("Bind", session);
            Set("bankRow", null); // nothing is laid out, see EveryPageTests
        }

        private static QuestProgressEntry Done(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };

        /// <summary>Everything before the boss of act 11 is done, its pages were read, and the reward of the boss is claimed now.</summary>
        private void EndActEleven()
        {
            Take(Play(99, false));
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < Boss.Stop).Select(Done), 0);
            foreach (var page in session.Fire.All.Where(session.Fire.HasCome)) session.Fire.Saw(page);
            session.Fire.SawBeginning(); session.Fire.SawPrologue();
            Quests.TakeNext();
            Quests.RecordEnemyDefeat(Boss.TargetEnemyId);
            Assert.IsTrue(Quests.TryClaim(Boss.Id), Quests.LastMessage);
        }

        private void ReadTheEnd()
        {
            Call("ShowQuests");
            Call("ShowActEnding");
            var read = new List<string>();
            for (int i = 0; Window != null; i++) { Assert.Less(i, 10); read.Add(Title); Call("CloseActEnding"); }
            CollectionAssert.AreEqual(new[] { "The Gate", "At Least Now" }, read);
        }

        private SaveData Saved() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
        private void Reload(Action<SaveData> change = null)
        {
            var data = Saved();
            change?.Invoke(data);
            Take(GameSession.FromSave(0, data, database));
            Quests.TakeNext();
        }

        private void AssertWaits(string when)
        {
            Assert.IsTrue(Quests.LastActWaits, when);
            Assert.IsEmpty(Quests.GetActiveOrAvailable(), when);
            Assert.IsEmpty(Quests.Shown.Where(q => q.ActNumber == 12), when);
            Assert.IsTrue(Act12.All(q => Quests.GetProgress(q.Id) == null), when);
            Assert.AreEqual(11, Quests.CurrentActNumber, when);
            foreach (string place in TownCatalog.Buildings.Select(b => b.Id).Append(StoryGivers.Fire)) Assert.AreEqual(QuestMark.None, Quests.MarkAt(place), $"{when} {place}");
        }

        [Test]
        public void TheActWaitsBehindASignUntilItIsOpened()
        {
            EndActEleven();
            AssertWaits("at once");
            Assert.AreEqual("ashe", StoryFaces.AsheNow(Quests), "nobody has read it yet");
            ReadTheEnd();
            AssertWaits("after the end was read");
            Assert.AreEqual("ashe_heart", StoryFaces.AsheNow(Quests));
            for (int i = 0; i < 3; i++) { Call("ShowActEnding"); Call("ShowBeginning"); Call("ShowQuests"); }
            Assert.IsNull(Window, "nothing opens by itself");
            Assert.AreEqual(DisplayStyle.Flex, Sign.style.display.value);
            Assert.AreEqual("Act 12: The Top Button", Sign.Q<Label>(className: "fire-sign__title").text);
            Assert.AreEqual("Begin the last act", Sign.Q<Label>(className: "fire-sign__hint").text);
            Assert.AreEqual("The last act waits for you", root.Q("quest-tab-story").Q<Label>(className: "quest-story-tab__quest").text);

            Call("OpenFireSign");
            Assert.AreEqual("The Top Button", Title);
            Assert.IsTrue(Quests.LastActWaits, "it begins when it was read");
            Call("CloseActEnding");
            Assert.IsNull(Window);
            Assert.IsFalse(Quests.LastActWaits);
            Assert.AreEqual(DisplayStyle.None, Sign.style.display.value);
            Assert.AreEqual(12, Quests.CurrentActNumber);
            CollectionAssert.AreEquivalent(new[] { "quest.act4.long-dark", "quest.act12.tyrants" }, Quests.GetActiveOrAvailable().Select(q => q.Id));
            Assert.IsTrue(Quests.GetActiveOrAvailable().All(q => Quests.GetProgress(q.Id)?.accepted == true));
            Assert.AreEqual("ashe_new", StoryFaces.AsheNow(Quests));
        }

        [Test]
        public void TheLastButtonSaysThatItGoesBackToTheFire()
        {
            EndActEleven();
            Call("ShowQuests"); Call("ShowActEnding");
            Call("CloseActEnding");
            Assert.AreEqual("At Least Now", Title);
            Assert.AreEqual("Back to the fire", Window.Q<Button>("act-ending-close").text);
        }

        [Test]
        public void TheHintLeadsToTheSignAndTheButtonHasADot()
        {
            EndActEleven();
            ReadTheEnd();
            var step = NextSteps.For(session, database).Single(s => s.Id == "lastact");
            StringAssert.Contains("Act 12: The Top Button", step.Detail);
            Assert.AreEqual(SearchGroup.Pages, step.Link.Group);
            Assert.AreEqual("quests", step.Link.Id);
            Call("OpenFireSign"); Call("CloseActEnding");
            Assert.IsFalse(NextSteps.For(session, database).Any(s => s.Id == "lastact"));
        }

        [Test]
        public void ItSurvivesSavingAndLoading()
        {
            EndActEleven();
            Reload();
            Assert.AreEqual(11, Quests.ActNews, "closed before the end was read");
            AssertWaits("loaded before the end was read");
            ReadTheEnd();
            Reload();
            AssertWaits("loaded at the sign");
            Assert.AreEqual(0, Quests.ActNews);
            Call("ShowQuests"); Call("ShowActEnding"); Call("ShowBeginning");
            Assert.IsNull(Window);
            Call("OpenFireSign");
            Reload(); // the game was closed in the middle of the page
            AssertWaits("the page was not turned");
            Call("ShowQuests"); Call("OpenFireSign"); Call("CloseActEnding");
            Reload();
            Assert.IsFalse(Quests.LastActWaits);
            Assert.AreEqual(2, Quests.GetActiveOrAvailable().Count());
        }

        // As the game saved it before: the quests of act 12 had begun with the claim, and the save knows nothing of an act that waits.
        private void AsBefore(SaveData data, int actNews, Action<List<QuestProgressEntry>> done = null)
        {
            var first = Act12.Where(q => q.Stop == Act12.First().Stop).Select(q => new QuestProgressEntry { id = q.Id, accepted = true }).ToList();
            done?.Invoke(first);
            data.quests.RemoveAll(q => first.Any(f => f.id == q.id));
            data.quests.AddRange(first);
            (data.lastActWaits, data.actNews) = (false, actNews);
        }

        [Test]
        public void AnOlderSaveFromBetweenTheTwoPagesComesBackAtTheSign()
        {
            EndActEleven();
            Reload(data => AsBefore(data, 11));
            AssertWaits("an older save, nothing read yet");
            ReadTheEnd();
            AssertWaits("and then the sign");
        }

        [Test]
        public void WhoeverHasBegunActTwelveGoesOnThere([Values(0, 11)] int actNews)
        {
            EndActEleven();
            Reload(data => AsBefore(data, actNews, quests => quests.Single(q => q.id == "quest.act12.tyrants").progress = 7));
            Assert.IsFalse(Quests.LastActWaits);
            Assert.AreEqual(7, Quests.GetProgress("quest.act12.tyrants").progress);
            Assert.AreEqual(12, Quests.CurrentActNumber);
            if (actNews == 0) { Assert.AreEqual("ashe_new", StoryFaces.AsheNow(Quests)); return; }
            Call("ShowQuests"); Call("ShowActEnding");
            var read = new List<string>();
            for (int i = 0; Window != null && i < 10; i++) { read.Add(Title); Call("CloseActEnding"); }
            CollectionAssert.AreEqual(new[] { "The Gate", "At Least Now", "The Top Button" }, read, "the pages as they were told then: nothing is left out");
        }

        [Test]
        public void GoodsThatWereGivenAreNeverLost()
        {
            EndActEleven();
            Reload(data => AsBefore(data, 11, quests => quests.Single(q => q.id == "quest.act4.long-dark").parts.Add(new QuestPartEntry { key = "bring:voidlotus", count = 400 })));
            Assert.IsFalse(Quests.LastActWaits);
            var quest = Quests.Definitions.Single(q => q.Id == "quest.act4.long-dark");
            Assert.AreEqual(400, Quests.DoneOf(quest, quest.Parts.Single(p => p.TargetId == "voidlotus")));
        }

        [Test]
        public void AnOlderSaveThatHadReadItAlreadyGoesOnAsWellAsOneAtTheEnd()
        {
            EndActEleven();
            Reload(data => AsBefore(data, 0));
            Assert.IsFalse(Quests.LastActWaits, "it read how the act begins");
            Assert.AreEqual(2, Quests.GetActiveOrAvailable().Count());
            Reload(data => { AsBefore(data, 0); data.quests = Quests.Definitions.Select(Done).ToList(); });
            Assert.IsFalse(Quests.LastActWaits);
            Assert.IsTrue(Quests.IsAllDone);
            Reload(data => { data.quests = Quests.Definitions.Where(q => q.ActNumber < 6).Select(Done).ToList(); data.lastActWaits = true; });
            Assert.IsFalse(Quests.LastActWaits, "nonsense in a save holds nobody up");
            Assert.AreEqual(6, Quests.CurrentActNumber);
        }

        [Test]
        public void EverythingElseGoesOnWhileItWaits()
        {
            EndActEleven();
            ReadTheEnd();
            var bounties = session.Bounties.Today;
            Assert.IsNotNull(bounties);
            session.Combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], "melee");
            Assert.IsTrue(session.Combat.IsActive);
            session.Skills.AddXp("woodcutting", 1000);
            Quests.RecordEnemyDefeat("star_tyrant");
            Quests.OnLevelUp();
            Assert.IsNull(Quests.TakeNext());
            AssertWaits("fights and levels do not open it");
            Assert.AreEqual("", session.Combat.Gate("starfall_summit"), "the summit was opened by act 11");
            StringAssert.Contains("Quest Board", Quests.UnlockReason(Act12.First()));
        }
    }
}
