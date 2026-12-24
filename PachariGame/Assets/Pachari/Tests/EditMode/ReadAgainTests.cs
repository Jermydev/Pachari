using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The story can be read again: each quest from its card, and a whole act as one text in the journal. Nothing of what comes later is shown.</summary>
    public class ReadAgainTests : PageTests
    {
        private GameSession session;
        private QuestJournal Quests => session.Quests;
        private VisualElement Window => root.Q("act-ending");
        private static QuestProgressEntry Done(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };

        [SetUp] public void Begin() => session = Play(99, false);
        [TearDown] public void StoryOn() => StorySwitch.IsOn = true;

        private void ComeTo(int stop)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop).Select(Done), 0);
            Quests.TakeNext();
        }

        private static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static List<string> TextsOf(VisualElement place, string style) => place.Query<Label>(className: style).ToList().Select(l => l.text).ToList();
        private List<string> Written(string text, string style) => TextsOf(BookText.Page(text, style, session.ProfileName), style);

        private VisualElement ShowAct(int act)
        {
            Set("storyShown", "main-story");
            Set("storyAct", act);
            Call("ShowJournal", Enum.Parse(typeof(MainScreenController).GetNestedType("JournalTab", Hidden), "Stories"));
            return root.Q("story-pages");
        }

        [Test]
        public void EveryQuestIsReadAgainFromItsCardWhileItRunsAndAfterwards()
        {
            foreach (var quest in Quests.Definitions.ToList())
                foreach (bool done in new[] { false, true })
                {
                    Quests.Restore(Quests.Definitions.TakeWhile(q => q != quest).Concat(done ? new[] { quest } : new QuestDefinition[0]).Select(Done), 0);
                    Quests.TakeNext();
                    if (Quests.LastActWaits) Quests.BeginLastAct();
                    Call("ShowQuests");
                    Call("SetQuestView", done ? QuestJournalView.Completed : QuestJournalView.Active);
                    var button = root.Q("quest-list").Q<Button>("read-" + quest.Id);
                    Assert.IsNotNull(button, $"{quest.Id} {done}");
                    Click(button);
                    Assert.AreEqual(quest.Title, Window.Q<Label>(className: "modal__title").text);
                    CollectionAssert.AreEqual(Written(quest.Description, "act-ending__text"), TextsOf(Window, "act-ending__text"), quest.Id);
                    Call("CloseActEnding");
                    Assert.IsNull(Window, quest.Id);
                }
        }

        [Test]
        public void ReadingAgainChangesNothing()
        {
            ComeTo(5);
            string before = string.Join(",", Quests.AllProgress.Select(p => $"{p.id} {p.progress} {p.claimed}"));
            string news = Quests.LastMessage;
            Call("ReadQuest", Quests.Definitions[0], null);
            Call("CloseActEnding");
            Assert.AreEqual(before, string.Join(",", Quests.AllProgress.Select(p => $"{p.id} {p.progress} {p.claimed}")));
            Assert.AreEqual(news, Quests.LastMessage);
            Assert.IsTrue(session.Fire.BeginningWaits, "how the story begins still comes by itself");
        }

        [Test]
        public void WithoutTheStoryThereIsNothingToRead()
        {
            StorySwitch.IsOn = false;
            ComeTo(3);
            Call("ShowQuests");
            Assert.IsEmpty(root.Q("quest-list").Query<Button>(className: "quest-card__read").ToList());
            Call("ReadQuest", Quests.Definitions[0], null);
            Assert.IsNull(Window);
        }

        [Test]
        public void AnActIsOneTextInItsOrder()
        {
            Quests.Restore(Quests.Definitions.Select(Done), 0);
            for (int act = 1; act <= QuestJournal.LastActNumber; act++)
            {
                var ofAct = Quests.Definitions.Where(q => q.ActNumber == act).ToList();
                var fires = session.Fire.All.Where(f => f.Act == act).ToList();
                var expected = act == 1 ? StoryTexts.Prologue.SelectMany(p => Written(p.text, "stories__text")).Append(StoryTexts.PrologueEnd).ToList() : new List<string>();
                expected.AddRange(Written(ofAct[0].ActOpening, "stories__text"));
                expected.AddRange(fires.Where(f => f.IsAtBeginning).SelectMany(f => Written(f.Text, "stories__text")));
                foreach (var quest in ofAct)
                {
                    expected.AddRange(Written(quest.Description, "stories__text"));
                    expected.AddRange(fires.Where(f => f.AfterQuestId == quest.Id && !f.IsAtEnd && !f.IsAtBeginning).SelectMany(f => Written(f.Text, "stories__text")));
                }
                expected.AddRange(Written(ofAct[^1].ActEnding.Replace($"{ofAct[^1].ActTitle} complete! ", ""), "stories__text"));
                expected.AddRange(fires.Where(f => f.IsAtEnd).SelectMany(f => Written(f.Text, "stories__text")));
                CollectionAssert.AreEqual(expected, TextsOf(ShowAct(act).Q("act-" + act), "stories__text"), $"act {act}");
            }
        }

        [Test]
        public void TheActOfNowEndsWhereThePlayerIsAndLaterOnesAreNotThere()
        {
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop).ToList())
            {
                ComeTo(stop.Key);
                int now = Quests.CurrentActNumber;
                var page = ShowAct(0);
                Assert.IsNotNull(page.Q("act-" + now), $"{stop.Key}: the act of now is open");
                var places = TextsOf(page, "stories__place");
                foreach (var quest in Quests.Definitions.Where(q => q.ActNumber == now))
                    Assert.AreEqual(Quests.HasComeTo(quest.Id), places.Contains(quest.Title), $"{stop.Key}: {quest.Title}");
                var acts = root.Q("story-list").Query<Button>().ToList().Where(b => b.name.StartsWith("story-act-")).ToList();
                CollectionAssert.AreEqual(Enumerable.Range(1, now).Select(a => "story-act-" + a), acts.Select(b => b.name));
                foreach (var later in Quests.Definitions.Where(q => q.ActNumber > now && q.IsActFinal))
                    Assert.IsFalse(root.Q("story-list").Query<Label>().ToList().Any(l => l.text.Contains(later.ActTitle)), later.ActTitle);
            }
        }

        [Test]
        public void TheBoardLeadsToTheActInTheJournal()
        {
            ComeTo(Quests.Definitions.First(q => q.ActNumber == 3).Stop);
            Set("storyAct", 1);
            Call("ShowQuests");
            Click(root.Q<Button>("quest-act-read"));
            Assert.IsNotNull(root.Q("act-3"));
            Click(root.Q("story-list").Q<Button>("story-act-2"));
            Assert.IsNotNull(root.Q("act-2"));
            Click(root.Q<Button>("story-next-act"));
            Assert.IsNotNull(root.Q("act-3"));
            Assert.IsNull(root.Q("act-2"), "one at a time");
        }
    }
}
