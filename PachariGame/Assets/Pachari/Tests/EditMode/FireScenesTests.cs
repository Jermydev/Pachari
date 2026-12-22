using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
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
            Assert.AreEqual("One Is Missing", After("This Is Not Forgiveness"));
            Assert.AreEqual("What Is Left", After("The First Fire"));
            CollectionAssert.AreEqual(new[] { "Who Lights the Lamp?", "At Least Now", "What Is Left", "The First Fire" }, StoryPlaces.Pages().Where(p => p.IsAtEnd).Select(p => p.Title));
        }

        [Test]
        public void APageIsNotTooLongAndEveryParagraphIsWhole()
        {
            foreach (var scene in FireScenes.All)
            {
                Assert.That(Words(scene.text), Is.InRange(300, 570), scene.title);
                foreach (string paragraph in scene.text.Split(new[] { "\n\n" }, StringSplitOptions.None))
                {
                    Assert.AreEqual(paragraph.Trim(), paragraph, scene.title);
                    StringAssert.IsMatch(@"^[A-Z“*].*[.!?…]”?\*?$", paragraph, scene.title);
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
            StringAssert.Contains("take your father’s flint out of your pocket", StoryTexts.Acts[1].opening);
            string Page(string title) => FireScenes.All.Single(s => s.title == title).text;
            StringAssert.Contains("All in one night.", Page("Three People Who Do Not Sleep"));
            StringAssert.Contains("You have never liked knocking", Page("The Last Clean Well"));
            StringAssert.Contains("We had knocked.", Page("We Had Knocked"));
            StringAssert.Contains("One of them is lying over there", StoryTexts.Acts[7].opening);
            StringAssert.Contains("“Come in,” she says. “It is cold.”", StoryTexts.Acts[8].opening);
            StringAssert.Contains("“Come in,” you say. “It is cold.”", Page("The First Fire"));
        }
    }
}
