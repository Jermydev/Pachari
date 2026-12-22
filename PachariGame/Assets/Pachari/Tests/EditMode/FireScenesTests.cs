using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The nights at the fire: one in the middle of each act (and a short one before it in act 5), short enough, mostly talk, and the player is somebody in them who says little.</summary>
    public class FireScenesTests
    {
        private const string Name = "{name}";
        private static int Words(string text) => Regex.Matches(text, @"\S+").Count;
        private const string Laces = "The Laces";
        // The one in the middle; act 5 has a short one before it.
        private static string Scene(int act) => FireScenes.All.Last(s => s.act == act).text;

        [Test]
        public void EveryActHasOneSceneAndTheSeventhHasItsNight()
        {
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 }, FireScenes.All.Where(s => s.title != Laces).Select(s => s.act));
            Assert.AreEqual(5, FireScenes.All.Single(s => s.title == Laces).act);
            CollectionAssert.AllItemsAreUnique(FireScenes.All.Select(s => s.afterQuestId));
            StringAssert.StartsWith("Late that night Wren kneels in the snow beside Ashe, with a knife at her throat.", StoryTexts.Acts[7].opening);
            CollectionAssert.AllItemsAreUnique(FireScenes.All.Select(s => s.title));
        }

        [Test]
        public void ASceneStandsInTheMiddleOfItsAct()
        {
            var quests = StoryQuests.Build();
            foreach (var scene in FireScenes.All)
            {
                var after = quests.Single(q => q.Id == scene.afterQuestId);
                Assert.AreEqual(scene.act, after.ActNumber, scene.title);
                var stops = quests.Where(q => q.ActNumber == scene.act).Select(q => q.Stop).Distinct().OrderBy(s => s).ToList();
                Assert.AreNotEqual(stops.Last(), after.Stop, scene.title + ": the act ends there");
                if (scene.title != Laces) Assert.AreNotEqual(stops.First(), after.Stop, scene.title + ": the act has only begun");
            }
        }

        [Test]
        public void ASceneIsShortAndEachSpeakerHasAParagraph()
        {
            foreach (var scene in FireScenes.All)
            {
                Assert.That(Words(scene.text), Is.InRange(200, 510), scene.title);
                foreach (string paragraph in scene.text.Split(new[] { "\n\n" }, StringSplitOptions.None))
                {
                    Assert.AreEqual(paragraph.Trim(), paragraph, scene.title);
                    StringAssert.IsMatch(@"^[A-Z“].*[.!?]”?$", paragraph, scene.title);
                    StringAssert.DoesNotMatch(@"\n|  |—|–| - ", paragraph, scene.title);
                    Assert.LessOrEqual(Regex.Matches(paragraph, @"” (?:says|asks) ([A-Z]\w+)").Select(m => m.Groups[1].Value).Distinct().Count(), 1, paragraph);
                }
            }
        }

        [Test]
        public void ThePicturesAreThereAndTheyAreInTheScene()
        {
            foreach (var scene in FireScenes.All)
            {
                var ids = scene.portraits.Split(',');
                Assert.That(ids.Length, Is.InRange(1, 3), scene.title);
                foreach (string id in ids)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + id), id);
                    StringAssert.IsMatch($@"(?i)\b{id.Split('_')[0]}\b", scene.text, scene.title); // ashe_plain is Ashe
                }
            }
        }

        // ---- The player ----

        [Test]
        public void ThePlayerIsThereSaysLittleAndHasNoAge()
        {
            foreach (var scene in FireScenes.All)
            {
                StringAssert.IsMatch(@"\b[Yy]ou\b", Regex.Replace(scene.text, "“[^”]*”", ""), scene.title);
                var said = Regex.Matches(scene.text, "“([^”]*)”,? you (?:say|ask|tell)").Select(m => m.Groups[1].Value).ToList();
                Assert.LessOrEqual(said.Count, 3, scene.title);
                foreach (string words in said) Assert.LessOrEqual(Words(words), 8, scene.title + ": " + words);
            }
            foreach (var page in PeoplePages.All.Where(p => p.id == "you")) StringAssert.DoesNotMatch(@"years old|\bage\b|\bSpark (is|has|was)\b", page.text, $"you {page.afterAct}");
        }

        [Test]
        public void EverybodySaysSparkFromTheFirstActToTheLast()
        {
            foreach (var act in StoryTexts.Acts)
            {
                string all = act.Value.opening + act.Value.ending + string.Concat(StoryQuests.Build().Where(q => q.ActNumber == act.Key).Select(q => q.Description))
                    + string.Concat(FireScenes.All.Where(s => s.act == act.Key).Select(s => s.text));
                StringAssert.IsMatch(@"\bSpark\b", all, $"act {act.Key}");
            }
            StringAssert.DoesNotContain("Spark", StoryTexts.Acts[1].opening, "the name comes in the first scene");
        }

        [Test]
        public void TheOwnNameIsSaidInOneSceneOnly()
        {
            foreach (var scene in FireScenes.All) Assert.AreEqual(scene.act == 11, scene.text.Contains(Name), scene.title);
            var others = StoryTexts.Acts.SelectMany(a => new[] { a.Value.opening, a.Value.ending }).Concat(StoryTexts.Quests.Values.Select(q => q.text))
                .Concat(PeoplePages.All.Select(p => p.text)).Concat(Stories.All.SelectMany(s => s.Pages).Select(p => p.Text));
            foreach (string text in others) StringAssert.DoesNotContain("{", text);
        }

        [Test]
        public void ThePastOfThePlayerIsLaidEarlyAndToldAtTheGate()
        {
            StringAssert.Contains("take an old flint out of your pocket", StoryTexts.Acts[1].opening);
            StringAssert.Contains("All in one night.", Scene(1));
            StringAssert.Contains("You have never liked knocking", Scene(3));
            StringAssert.Contains("You look at your own boots.", StoryTexts.Acts[7].ending);
            StringAssert.Contains("It was taller then.", StoryTexts.Acts[8].opening);
            StringAssert.Contains("We had knocked first.", Scene(11));
            StringAssert.Contains("You hold out the old flint", StoryTexts.Acts[12].ending);
            foreach (var scene in FireScenes.All.Where(s => s.act < 11)) StringAssert.DoesNotContain("knocked first", scene.text, scene.title);
        }

        // ---- Bramble ----

        [Test]
        public void SaltIsPerrinAndNobodySaysSoBeforeActTen()
        {
            StringAssert.Contains("One I cannot say.", Scene(3));
            StringAssert.Contains("Do you remember Salt, too?", Scene(5));
            StringAssert.Contains("They called him Salt", Scene(10));
            var before = FireScenes.All.Where(s => s.act < 10).Select(s => (s.title, s.text)).Concat(PeoplePages.All.Where(p => p.afterAct < 10).Select(p => (title: $"{p.id} {p.afterAct}", p.text)));
            foreach (var (title, text) in before.Where(t => t.text.Contains("Perrin"))) StringAssert.DoesNotMatch(@"\bBramble\b|\bpits?\b|\bSalt\b|\bbaker\b", text, title);
            StringAssert.Contains("daisy", Scene(3));
            StringAssert.Contains("daisy", StoryTexts.Acts[12].ending);
        }
    }
}
