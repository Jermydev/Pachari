using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>A face stands only beside a text in which that person speaks or asks, and nobody is seen where the story has them gone.</summary>
    public class StoryFacesTests
    {
        // Where a text stands: act 4 begins at 40, its quests follow by their number in the act, and it ends at 49.
        private static IEnumerable<(string name, int act, double place, string text, StoryPerson person)> All()
        {
            var quests = StoryQuests.Build();
            foreach (var face in StoryFaces.Quests)
            {
                var quest = quests.Single(q => q.Id == face.Key);
                yield return (face.Key, quest.ActNumber, quest.ActNumber * 10 + quest.Step / 2.0, quest.Description, face.Value);
            }
            foreach (var face in StoryFaces.Openings) yield return ($"opening {face.Key}", face.Key, face.Key * 10, StoryTexts.Acts[face.Key].opening, face.Value);
            foreach (var face in StoryFaces.Endings) yield return ($"ending {face.Key}", face.Key, face.Key * 10 + 9, StoryTexts.Acts[face.Key].ending, face.Value);
        }

        [Test]
        public void WhoeverIsShownSpeaksOrAsksInTheText()
        {
            foreach (var (name, _, _, text, person) in All())
            {
                StringAssert.IsMatch($@"\b{person}\b", text, name);
                Assert.IsTrue(text.Contains('“') || Regex.IsMatch(text, $@"\b{person}\b.*(says|asks|wants|tells|thanks|reads)\b|\bsays {person}\b|\bShe (thinks|reads)\b|\bHe thanks\b"), $"{name}: {person} is only spoken of");
            }
        }

        [Test]
        public void WrenHasAFaceInEveryAct()
        {
            var acts = All().Where(f => f.person == StoryPerson.Wren).Select(f => f.act).Distinct().ToList();
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 12), acts, "she is with the others from the first act to the last");
        }

        [Test]
        public void AfterActEightAnselIsSeenOnlyWhereHeSpeaksHimself()
        {
            var late = All().Where(f => f.person == StoryPerson.Ansel && f.act > 8).ToList();
            CollectionAssert.AreEquivalent(new[] { "quest.act4.hollow-throne", "ending 11", "ending 12" }, late.Select(f => f.name));
            foreach (var (name, _, _, text, _) in late) StringAssert.IsMatch("” (he says|says Ansel)|(he says|says Ansel)[.,] “|” he asks", text, name);
        }

        [Test]
        public void EachOfTheFourIsSeenOftenAndMostQuestsHaveNoFace()
        {
            foreach (StoryPerson person in Enum.GetValues(typeof(StoryPerson)))
                Assert.GreaterOrEqual(StoryFaces.Quests.Count(f => f.Value == person), 5, person.ToString());
            Assert.Less(StoryFaces.Quests.Count, StoryTexts.Quests.Count / 2);
            Assert.IsNull(StoryFaces.Of("quest.act1.last-stand"), "Tobin and Ghelbak have no picture, so there is no frame either");
        }

        [Test]
        public void AsheWearsHerHelmetOnlyInFights()
        {
            var ashe = StoryQuests.Build().Where(q => StoryFaces.Of(q.Id) == StoryPerson.Ashe).ToList();
            var fights = new[] { "quest.act3.harpy-cliff", "quest.act5.black-riders", "quest.act6.black-line", "quest.act7.black-glass", "quest.act8.blackguards", "quest.act10.magus", "quest.act4.every-weapon" };
            CollectionAssert.AreEquivalent(fights, ashe.Where(StoryFaces.WearsHelmet).Select(q => q.Id));
            foreach (var quest in ashe.Where(q => !StoryFaces.WearsHelmet(q))) StringAssert.DoesNotContain("helmet", quest.Description, quest.Id);
            foreach (var quest in StoryQuests.Build().Where(q => StoryFaces.Of(q.Id) != StoryPerson.Ashe)) Assert.IsFalse(StoryFaces.WearsHelmet(quest), quest.Id);
        }

        [Test]
        public void EveryPersonHasAPortrait()
        {
            foreach (StoryPerson person in Enum.GetValues(typeof(StoryPerson)))
                Assert.IsNotNull(MainScreenController.StoryPortrait(person), person.ToString());
            var helmet = MainScreenController.StoryPortrait(StoryPerson.Ashe, helmet: true);
            Assert.IsNotNull(helmet, "Ashe in her helmet");
            Assert.AreNotSame(MainScreenController.StoryPortrait(StoryPerson.Ashe), helmet);
        }

        [Test]
        public void WrenAndBrambleKeepTheirFaces()
        {
            string[] Of(StoryPerson person) => StoryFaces.Quests.Where(f => f.Value == person).Select(f => f.Key).ToArray();
            CollectionAssert.AreEquivalent(new[]
            {
                "quest.mining.first-vein", "quest.act1.scout-hoods", "quest.act2.reed-lurkers", "quest.act3.deep-provisions", "quest.act6.moonlit-herd",
                "quest.act7.last-camp", "quest.act9.rift-watchers", "quest.act4.ridge-fires", "quest.act12.tyrants",
            }, Of(StoryPerson.Wren));
            CollectionAssert.AreEquivalent(new[]
            {
                "quest.fishing.cast-and-catch", "quest.act2.watch-bows", "quest.act3.reef-watch",
                "quest.act10.wells", "quest.act10.night-drakes", "quest.act4.cold-stars", "quest.act12.ruby-road",
            }, Of(StoryPerson.Bramble));
            foreach (int act in new[] { 2, 5 }) Assert.AreEqual(StoryPerson.Wren, StoryFaces.OfOpening(act));
            foreach (int act in new[] { 6, 8, 10 }) Assert.AreEqual(StoryPerson.Wren, StoryFaces.OfEnding(act));
            Assert.AreEqual(StoryPerson.Bramble, StoryFaces.OfEnding(4));
            Assert.AreEqual(StoryPerson.Ashe, StoryFaces.OfOpening(7), "the night is told by her");
            Assert.AreEqual(StoryPerson.Bramble, StoryFaces.OfOpening(9));
            Assert.AreNotSame(MainScreenController.StoryPortrait(StoryPerson.Wren), MainScreenController.StoryPortrait(StoryPerson.Bramble));
        }
    }
}
