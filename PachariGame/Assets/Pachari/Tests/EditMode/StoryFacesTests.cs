using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>A face stands only beside a text in which that person speaks, and nobody is seen where the story has them gone.</summary>
    public class StoryFacesTests
    {
        private static IEnumerable<(string name, int act, string text, StoryPerson person)> All()
        {
            foreach (var face in StoryFaces.Openings) yield return ($"opening {face.Key}", face.Key, StoryTexts.Acts[face.Key].opening, face.Value);
            foreach (var face in StoryFaces.Endings) yield return ($"ending {face.Key}", face.Key, StoryTexts.Acts[face.Key].ending, face.Value);
        }

        [Test]
        public void WhoeverIsShownSpeaksInTheText()
        {
            foreach (var (name, _, text, person) in All())
            {
                StringAssert.IsMatch($@"\b{person}\b", text, name);
                StringAssert.Contains("“", text, name);
            }
        }

        [Test]
        public void TheThreeAreSeenInEveryActAndAnselNotAfterTheEighth()
        {
            var seen = All().Select(f => (f.act, person: f.person.ToString().ToLowerInvariant())).Concat(StoryPlaces.Pages().SelectMany(p => p.Portraits.Select(face => (act: p.Act, person: face.Split('_')[0]))))
                .Concat(StoryQuests.Build().Select(q => (act: q.ActNumber, person: StoryFaces.OfQuest(q).Split('_')[0]))).ToList();
            foreach (string person in new[] { "wren", "ashe", "bramble" }) Assert.GreaterOrEqual(seen.Where(s => s.person == person).Select(s => s.act).Distinct().Count(), 9, person);
            Assert.GreaterOrEqual(seen.Where(s => s.person == "wren").Select(s => s.act).Distinct().Count(), 11, "in act 3 nobody asks you for anything in her place");
            Assert.LessOrEqual(seen.Where(s => s.person == "ansel").Max(s => s.act), 8);
        }

        private static QuestDefinition Quest(string id) => StoryQuests.Build().Single(q => q.Id == id);

        [Test]
        public void AQuestHasTheFaceOfTheOneWhoAsks()
        {
            foreach (var quest in StoryQuests.Build())
            {
                string face = StoryFaces.OfQuest(quest);
                if (face.Length == 0) CollectionAssert.Contains(new[] { "Wenna", "The Clockmaker’s daughter", "The housekeeper", "Oakes’s father" }, quest.Giver, quest.Id);
                else
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + face), face);
                    StringAssert.Contains(MainScreenController.FaceName(face), quest.Giver, quest.Id);
                }
            }
            Assert.AreEqual("bramble", StoryFaces.OfQuest(Quest("quest.woodcutting.first-chips")));
            Assert.AreEqual("marla", StoryFaces.OfQuest(Quest("quest.mining.first-vein")));
            foreach (string person in new[] { "wren", "ashe", "bramble" }) Assert.GreaterOrEqual(StoryQuests.Build().Count(q => StoryFaces.OfQuest(q).StartsWith(person)), 5, person);
        }

        [Test]
        public void AsheWearsHerHelmetOnlyInFightsAndNotBeforeEverybodyKnowsIt()
        {
            var helmets = StoryQuests.Build().Where(StoryFaces.WearsHelmet).ToList();
            Assert.IsNotEmpty(helmets);
            foreach (var quest in helmets)
            {
                Assert.AreEqual("ashe_helmet", StoryFaces.OfQuest(quest), quest.Id);
                Assert.Greater(quest.ActNumber, 6, quest.Id + ": the maids knew the commander by that helmet");
                Assert.IsTrue(!string.IsNullOrEmpty(quest.TargetEnemyId) || quest.Parts.Any(p => p.Kind == QuestPartKind.Defeat), quest.Id);
            }
        }

        [Test]
        public void AfterActElevenAsheIsShownWithTheCrystalAndThenInHerNewArmor()
        {
            Assert.IsNotNull(MainScreenController.StoryPortrait(StoryPerson.Ashe, StoryFaces.Heart));
            Assert.IsNotNull(MainScreenController.StoryPortrait(StoryPerson.Ashe, StoryFaces.NewArmor));
            foreach (var quest in StoryQuests.Build().Where(q => q.Giver == "Ashe")) Assert.AreEqual(quest.ActNumber == 12, StoryFaces.OfQuest(quest) == "ashe" + StoryFaces.NewArmor, quest.Id);
            foreach (var quest in StoryQuests.Build().Where(q => q.Giver == "Ashe")) StringAssert.DoesNotContain("plain", StoryFaces.OfQuest(quest), quest.Id);
            foreach (var page in PeoplePages.All.Where(p => p.id == "ashe")) Assert.AreEqual(page.afterAct >= 12 ? "ashe_new" : page.afterAct == 11 ? "ashe_heart" : page.afterAct == 4 ? "ashe_plain" : "ashe", page.portrait, $"after act {page.afterAct}");
            foreach (var page in StoryPlaces.Pages().Where(p => p.Act == 12)) CollectionAssert.IsNotSupersetOf(page.Portraits, new[] { "ashe" }, page.Title);
        }

        [Test]
        public void AFaceChangesAtTheParagraphInWhichItHappens()
        {
            foreach (var (page, person, from, portrait) in StoryFaces.Changes)
            {
                string text = page.StartsWith("start:") ? StoryTexts.Acts[int.Parse(page.Substring(6))].opening : FireScenes.All.Single(s => s.title == page).text;
                var lines = BookText.Paragraphs(text).ToList();
                int at = lines.FindIndex(l => l.StartsWith(from));
                Assert.Greater(at, 0, page + ": " + from);
                Assert.AreEqual(1, lines.Count(l => l.StartsWith(from)), from);
                Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + portrait), portrait);
                if (page.StartsWith("start:")) Assert.AreEqual(person, StoryFaces.Openings[int.Parse(page.Substring(6))].ToString().ToLowerInvariant());
                else StringAssert.Contains(person, FireScenes.All.Single(s => s.title == page).portraits);
            }
            Assert.IsFalse(MainScreenController.IsFaceTurnDue(line: 900, top: 100, height: 600, scrolled: 0, most: 2000, seconds: 99), "far below");
            Assert.IsTrue(MainScreenController.IsFaceTurnDue(line: 400, top: 100, height: 600, scrolled: 500, most: 2000, seconds: 1), "it is being read");
            Assert.IsTrue(MainScreenController.IsFaceTurnDue(line: 690, top: 100, height: 600, scrolled: 2000, most: 2000, seconds: 1), "the end of the page");
            Assert.IsFalse(MainScreenController.IsFaceTurnDue(line: 400, top: 100, height: 900, scrolled: 0, most: 0, seconds: 3), "all on one screen: not at once");
        }

        [Test]
        public void EveryPersonHasAPortrait()
        {
            foreach (StoryPerson person in Enum.GetValues(typeof(StoryPerson)))
                Assert.IsNotNull(MainScreenController.StoryPortrait(person), person.ToString());
            var helmet = MainScreenController.StoryPortrait(StoryPerson.Ashe, StoryFaces.Helmet);
            Assert.IsNotNull(helmet, "Ashe in her helmet");
            Assert.AreNotSame(MainScreenController.StoryPortrait(StoryPerson.Ashe), helmet);
        }
    }
}
