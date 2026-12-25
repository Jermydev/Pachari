using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The nights at the fire and the other pages: twelve nights, one for each act, and the player is somebody in them who says little.</summary>
    public class FireScenesTests
    {
        private static int Words(string text) => Regex.Matches(text, @"\S+").Count;

        [Test]
        public void EveryActHasItsNightAndTheSeventhBeginsWithIt()
        {
            var pages = StoryPlaces.Pages();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 }, pages.Where(s => s.IsNight).Select(s => s.Act));
            Assert.AreEqual(25, pages.Count);
            Assert.AreEqual("The First Fire", pages[^1].Title);
            Assert.AreEqual("The last page", pages[^1].Kind);
        }

        [Test]
        public void EachPageFollowsWhereTheWriterPutIt()
        {
            string After(string title) => StoryPlaces.Pages().Single(p => p.Title == title).AfterPage?.Title;
            Assert.AreEqual("Lucky Twice", After("The Crossroads"));
            Assert.AreEqual("The Best Evening", After("We Had Knocked"));
            Assert.AreEqual("The Only One Who Cried", After("The Throne Hall"));
            Assert.AreEqual("One Is Missing", After("This Is Not Forgiveness"));
            Assert.AreEqual("What Is Left", After("The First Fire"));
            CollectionAssert.AreEqual(new[] { "Who Lights the Lamp?", "At Least Now", "What Is Left", "The First Fire" }, StoryPlaces.Pages().Where(p => p.IsAtEnd).Select(p => p.Title));
        }

        [Test] public void TheEveningBeforeAFightComesWhenNothingElseIsLeftToDo() => Cases.Run(this);
        [Case("Lucky Twice", "Tomorrow night")]
        [Case("The Best Evening", "If the knights come")]
        [Case("The Only One Who Cried", "The others are asleep")]
        [Case("What Will You Do?", "Tomorrow. Everybody knows it")]
        private void TheEveningBeforeAFightComesWhenNothingElseIsLeftToDo(string title, string words)
        {
            StringAssert.Contains(words, StoryPlaces.Pages().Single(p => p.Title == title).Text);
            var quests = new QuestJournal(new PlayerSkills(), null, null, null);
            int act = StoryPlaces.Pages().Single(p => p.Title == title).Act;
            var before = quests.Definitions.Where(q => q.Stop == quests.Definitions.Single(f => f.ActNumber == act && f.IsActFinal).Stop - 1).ToList();
            Assert.Greater(before.Count, 1, "several quests lie side by side");
            QuestProgressEntry Done(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };
            foreach (var open in before)
            {
                quests.Restore(quests.Definitions.Where(q => q.Stop <= open.Stop && q != open).Select(Done), 0);
                var fire = new FireNights(quests);
                Assert.IsFalse(fire.HasCome(fire.All.Single(p => p.Title == title)), $"{open.Title} is not done yet");
            }
            quests.Restore(quests.Definitions.Where(q => q.Stop <= before[0].Stop).Select(Done), 0);
            var all = new FireNights(quests);
            Assert.IsTrue(all.HasCome(all.All.Single(p => p.Title == title)));
        }

        [Test]
        public void APageThatCameAtAnotherMomentOnceKeepsItsPlaceInTheSaves()
        {
            string Id(string title) => StoryPlaces.Pages().Single(p => p.Title == title).Id;
            Assert.AreEqual("fire.quest.act5.short-days", Id("Lucky Twice"));
            Assert.AreEqual("fire.quest.act6.moonlit-herd", Id("The Best Evening"));
            Assert.AreEqual("fire.quest.act8.wraiths", Id("The Only One Who Cried"));
            Assert.AreEqual("fire.step:8.3", Id("The Throne Hall"));
            Assert.AreEqual("fire.quest.act4.ward-bars", Id("What Will You Do?"));
            CollectionAssert.AllItemsAreUnique(StoryPlaces.Pages().Select(p => p.Id));
        }

        [Test]
        public void APageIsNotTooLongAndEveryParagraphIsWhole()
        {
            foreach (var scene in FireScenes.All)
            {
                Assert.That(Words(scene.text), Is.InRange(300, 620), scene.title);
                foreach (string paragraph in scene.text.Split(new[] { "\n\n" }, StringSplitOptions.None))
                {
                    Assert.AreEqual(paragraph.Trim(), paragraph, scene.title);
                    StringAssert.IsMatch(@"^[A-Z“*].*[.!?…]\*?’?”?\*?$", paragraph, scene.title);
                }
            }
        }

        [Test]
        public void ThePicturesAreThereAndTheyAreInTheScene()
        {
            foreach (var scene in StoryPlaces.Pages())
            {
                Assert.LessOrEqual(scene.Portraits.Count, FireNights.MostPortraits, scene.Title);
                if (scene.Title != "The First Fire") Assert.IsNotEmpty(scene.Portraits, scene.Title); // the last page belongs to everybody
                foreach (string id in scene.Portraits)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + id), id);
                    string name = id.Split('_')[0]; // ashe_plain is Ashe
                    StringAssert.IsMatch(name == "veyra" ? @"\bVeyra\b|\bqueen\b" : $@"(?i)\b{name}\b", scene.Text, scene.Title);
                }
            }
        }

        [Test]
        public void ThePlayerSaysLittleAndHasNoAge()
        {
            foreach (var scene in FireScenes.All)
                foreach (Match said in Regex.Matches(scene.text, "“([^”]*)”,? you (?:say|ask|tell)")) Assert.LessOrEqual(Words(said.Groups[1].Value), 10, scene.title + ": " + said.Value);
            foreach (var page in PeoplePages.All.Where(p => p.id == "you")) StringAssert.DoesNotMatch(@"years old|\bage\b", page.text, $"you {page.afterAct}");
        }

        [Test]
        public void TheNameSparkIsGivenOnTheFirstNight()
        {
            StringAssert.DoesNotContain("Spark", StoryTexts.Acts[1].opening);
            StringAssert.Contains("“Good night, Spark,” says Wren.", FireScenes.All[0].text);
            Assert.GreaterOrEqual(Enumerable.Range(1, 12).Count(act => Regex.IsMatch(StoryPlaces.Act(act), @"(?i)\bSpark\b")), 9, "they go on calling you that");
        }

        [Test]
        public void ThePastOfThePlayerIsLaidEarlyAndToldBeforeTheKnife()
        {
            StringAssert.Contains("your father’s flint", StoryTexts.Acts[1].opening);
            string Page(string title) => FireScenes.All.Single(s => s.title == title).text;
            StringAssert.Contains("All in one night.", Page("Three People Who Do Not Sleep"));
            StringAssert.Contains("You’ve never liked knocking", Page("The Last Clean Well"));
            StringAssert.Contains("We had knocked.", Page("We Had Knocked"));
            StringAssert.Contains("One of them is lying over there", StoryTexts.Acts[7].opening);
            StringAssert.Contains("“Come in,” she says. “It is cold.”", StoryTexts.Acts[8].opening);
            StringAssert.Contains("“Come in,” you say. “It is cold.”", Page("The First Fire"));
        }
    }
}
