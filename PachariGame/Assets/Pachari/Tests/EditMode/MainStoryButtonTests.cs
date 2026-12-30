using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The main story button of the Quest Board: the act, the quest of now and how many are done. No quest has a number that a player can read.</summary>
    public class MainStoryButtonTests : PageTests
    {
        private static readonly Regex Numbered = new(@"\bquest\s+#?\d", RegexOptions.IgnoreCase);
        private GameSession session;
        private QuestJournal Quests => session.Quests;
        private Button Story => root.Q<Button>("quest-tab-story");
        private string On(string part) => Story.Q<Label>(className: "quest-story-tab__" + part).text;

        [SetUp] public void Begin() => session = Play(99, false);
        [TearDown] public void StoryOn() => StorySwitch.IsOn = true;

        private static QuestProgressEntry Done(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };

        // Every quest before this stop is done, and those of the stop have begun.
        private void ComeTo(int stop)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop).Select(Done), 0);
            Quests.TakeNext();
            Call("ShowQuests");
            Call("RefreshQuestView");
        }

        [Test]
        public void EveryStepSaysTheActTheQuestAndHowManyAreDone([Values(true, false)] bool story)
        {
            StorySwitch.IsOn = story;
            foreach (int stop in Quests.Definitions.Select(q => q.Stop).Distinct().ToList())
            {
                ComeTo(stop);
                int act = Quests.CurrentActNumber;
                var ofAct = Quests.Definitions.Where(q => q.ActNumber == act).ToList();
                StringAssert.EndsWith($"ACT {act}: {ofAct[0].ActTitle.ToUpperInvariant()}", On("act"));
                Assert.AreEqual($"{ofAct.Count(q => Quests.GetProgress(q.Id)?.claimed == true)} of {ofAct.Count} quests done", On("count"));
                // On a computer the button only says "Quests"; the act and the count stand at the right of the same line.
                Assert.AreEqual(QuestBoardWords.ActName(Quests, act), root.Q<Label>("quest-act-banner").text);
                Assert.AreEqual($"{ofAct.Count(q => Quests.GetProgress(q.Id)?.claimed == true)} of {ofAct.Count}", root.Q<Label>("quest-count").text);
                Assert.AreEqual(Quests.Definitions.First(q => q.Stop == stop).Title, On("quest"));
                Assert.AreEqual(1, root.Q("quest-list").Query(className: "quest-card").ToList().Count, $"{stop}: one quest at a time");
                foreach (var later in Quests.Definitions.Where(q => Quests.IsAhead(q) && !On("quest").Contains(q.Title)))
                    Assert.IsFalse(Story.Query<Label>().ToList().Any(l => Regex.IsMatch(l.text, $@"(?<!\w){Regex.Escape(later.Title)}(?!\w)")), $"{stop} gives away {later.Title}");
                foreach (var label in root.Q("quest-view").Query<TextElement>().ToList()) Assert.IsFalse(Numbered.IsMatch(label.text ?? ""), $"{stop}: {label.text}");
            }
        }

        [Test]
        public void ItSaysWhenTheQuestCanBeClaimed()
        {
            ComeTo(2);
            Assert.AreEqual("", On("beside"));
            var quest = Quests.Current;
            Quests.Restore(Quests.AllProgress.Where(p => p.id != quest.Id).Append(new QuestProgressEntry
                { id = quest.Id, accepted = true, progress = quest.Goal, parts = quest.Parts.Select(p => new QuestPartEntry { key = p.Key, count = p.Count }).ToList() }), 0);
            Call("RefreshQuestView");
            Assert.AreEqual((quest.Title, "Done! Claim your reward"), (On("quest"), On("beside")));
        }

        [Test]
        public void TheEndOfTheStoryHasItsOwnWords()
        {
            Quests.Restore(Quests.Definitions.Select(Done), 0);
            Call("ShowQuests");
            Assert.AreEqual("The story is finished", On("quest"));
            StringAssert.IsMatch(@"^(\d+) of \1 quests done$", On("count"));
            StorySwitch.IsOn = false;
            Call("RefreshQuestView");
            Assert.AreEqual("Every quest is done", On("quest"));
            // A quest from before the place of an older save is still open.
            StorySwitch.IsOn = true;
            Quests.Restore(Quests.Definitions.Skip(1).Select(Done), Quests.Definitions[^1].Stop);
            Call("RefreshQuestView");
            Assert.AreEqual("The story is finished", On("quest"));
            Assert.AreEqual("1 optional quest from earlier", On("beside"));
        }

        [Test]
        public void ItStandsOnEveryTabAndLeadsBackToTheQuests()
        {
            Call("ShowQuests");
            foreach (string tab in new[] { "Bounties", "Companions", "Achievements" })
            {
                Call("SetBoardTab", Enum.Parse(typeof(MainScreenController).GetNestedType("BoardTab", Hidden), tab));
                Assert.IsFalse(Story.ClassListContains("quest-story-tab--selected"), tab);
                Assert.IsNotEmpty(On("quest"), tab);
                Assert.AreEqual(DisplayStyle.None, root.Q("quest-tab-active").style.display.value, tab);
                Assert.AreEqual(DisplayStyle.None, root.Q("quest-act-banner").style.display.value, tab);
                using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = Story; Story.SendEvent(submit); }
                Assert.IsTrue(Story.ClassListContains("quest-story-tab--selected"), tab);
                Assert.AreEqual(DisplayStyle.Flex, root.Q("quest-act-banner").style.display.value, tab);
            }
        }

        [Test]
        public void TheJournalSaysTheSame()
        {
            ComeTo(Quests.Definitions.First(q => q.ActNumber == 2).Stop + 1);
            var type = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            Set("storyShown", "main-story");
            Call("ShowJournal", Enum.Parse(type, "Stories"));
            var page = root.Q("act-2");
            Assert.AreEqual(On("quest"), page.Q<Label>(className: "act-progress__quest").text);
            Assert.AreEqual(On("count"), page.Q<Label>(className: "act-progress__count").text);
            Set("storyAct", 1);
            Call("DrawJournal");
            Assert.IsNull(root.Q("act-1").Q(className: "act-progress__quest"), "an act that is over has no quest of now");
            StringAssert.IsMatch(@"^(\d+) of \1 quests done$", root.Q("act-1").Q<Label>(className: "act-progress__count").text);
        }
    }
}
