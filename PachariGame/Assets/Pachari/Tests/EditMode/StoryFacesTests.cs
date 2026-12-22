using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>A face stands only beside a text in which that person speaks, and nobody is seen where the story has them gone.</summary>
    public class StoryFacesTests
    {
        private static IEnumerable<(string name, int act, string text, StoryPerson person)> All()
        {
            var quests = StoryQuests.Build();
            foreach (var face in StoryFaces.Quests)
            {
                var quest = quests.Single(q => q.Id == face.Key);
                yield return (face.Key, quest.ActNumber, quest.Description, face.Value);
            }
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
            var seen = All().Select(f => (f.act, person: f.person.ToString().ToLowerInvariant())).Concat(StoryPlaces.Pages().SelectMany(p => p.Portraits.Select(face => (act: p.Act, person: face.Split('_')[0])))).ToList();
            foreach (string person in new[] { "wren", "ashe", "bramble" }) Assert.GreaterOrEqual(seen.Where(s => s.person == person).Select(s => s.act).Distinct().Count(), 9, person);
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 12), seen.Where(s => s.person == "wren").Select(s => s.act).Distinct());
            Assert.LessOrEqual(seen.Where(s => s.person == "ansel").Max(s => s.act), 8);
        }

        [Test]
        public void EachOfTheFourIsSeenOftenAndMostQuestsHaveNoFace()
        {
            foreach (StoryPerson person in Enum.GetValues(typeof(StoryPerson)))
                Assert.GreaterOrEqual(StoryFaces.Quests.Count(f => f.Value == person), 5, person.ToString());
            Assert.Less(StoryFaces.Quests.Count, StoryTexts.Quests.Count / 2);
            Assert.IsNull(StoryFaces.Of("quest.act1.last-stand"), "Tobin and Ghelbak speak, so none of the four stands there");
        }

        [Test]
        public void AsheWearsHerHelmetOnlyInFightsAndNotBeforeEverybodyKnowsIt()
        {
            var helmets = StoryQuests.Build().Where(StoryFaces.WearsHelmet).ToList();
            Assert.IsNotEmpty(helmets);
            foreach (var quest in helmets)
            {
                Assert.AreEqual(StoryPerson.Ashe, StoryFaces.Of(quest.Id));
                Assert.Greater(quest.ActNumber, 6, quest.Id + ": the maids knew the commander by that helmet");
                Assert.IsTrue(!string.IsNullOrEmpty(quest.TargetEnemyId) || quest.Parts.Any(p => p.Kind == QuestPartKind.Defeat), quest.Id);
            }
        }

        [Test]
        public void AfterActElevenAsheIsShownWithTheCrystal()
        {
            Assert.IsNotNull(MainScreenController.StoryPortrait(StoryPerson.Ashe, StoryFaces.Heart));
            foreach (var quest in StoryQuests.Build().Where(q => StoryFaces.Of(q.Id) == StoryPerson.Ashe))
                Assert.AreEqual(quest.ActNumber == 12, StoryFaces.Look(quest) == StoryFaces.Heart, quest.Id);
            foreach (var page in PeoplePages.All.Where(p => p.id == "ashe")) Assert.AreEqual(page.afterAct >= 11 ? "ashe_heart" : "ashe", page.portrait, $"after act {page.afterAct}");
            foreach (var page in StoryPlaces.Pages().Where(p => p.Act == 12)) CollectionAssert.IsNotSupersetOf(page.Portraits, new[] { "ashe" }, page.Title);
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
