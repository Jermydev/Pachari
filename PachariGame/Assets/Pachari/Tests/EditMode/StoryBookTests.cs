using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>The acts read like a book: told and spoken in turn, each speaker in a paragraph of their own. And the pages about the people.</summary>
    public class StoryBookTests
    {
        private static readonly string[] Paragraph = { "\n\n" };

        private static IEnumerable<(string name, string text)> ActTexts() =>
            StoryTexts.Acts.SelectMany(a => new[] { ($"opening {a.Key}", a.Value.opening), ($"ending {a.Key}", a.Value.ending) });

        private static IEnumerable<(string name, string text)> AllTexts() => ActTexts()
            .Concat(StoryTexts.Quests.Select(q => (q.Key, q.Value.text)))
            .Concat(FireScenes.All.Select(s => ($"scene {s.act}", s.text)))
            .Concat(LaterTexts.All.Select(t => (t.id, t.text)))
            .Concat(Stories.All.SelectMany(s => s.Pages).Select(p => (p.Id, p.Text)))
            .Concat(PeoplePages.All.Select(p => ($"page {p.id} {p.afterAct}", p.text)));

        private static int Words(string text) => Regex.Matches(text, @"\S+").Count;

        [Test]
        public void NoTextIsLongerThanOneSitting()
        {
            Assert.AreEqual(12, StoryTexts.Acts.Count);
            foreach (var (name, text) in ActTexts()) Assert.That(Words(text), Is.InRange(130, name == "opening 1" ? 850 : 700), name); // the first evening has two scenes and the flint between them
            foreach (var quest in StoryTexts.Quests) Assert.That(Words(quest.Value.text), Is.InRange(25, quest.Key == "quest.act4.deep-ore" ? 200 : quest.Key == TownHallEndsActOne.QuestId ? 260 : 145), quest.Key); // that one also tells how the fight before it ended
        }

        [Test]
        public void EveryParagraphIsWhole()
        {
            foreach (var (name, text) in ActTexts())
                foreach (string paragraph in text.Split(Paragraph, StringSplitOptions.None))
                {
                    Assert.AreEqual(paragraph.Trim(), paragraph, name);
                    if (paragraph.StartsWith("### ")) continue; // a small heading
                    StringAssert.IsMatch(@"^[A-Z“*].*[.!?:]”?\*?$", paragraph, name);
                    StringAssert.DoesNotMatch(@"\n|  |—|–| - ", paragraph, name);
                }
        }

        [Test]
        public void QuotationMarksAreCurlyAndComeInPairs()
        {
            foreach (var (name, text) in AllTexts())
            {
                StringAssert.DoesNotMatch("[\"']", text, name);
                foreach (string paragraph in text.Split(Paragraph, StringSplitOptions.None))
                {
                    string marks = string.Concat(paragraph.Where(c => c is '“' or '”'));
                    Assert.AreEqual(string.Concat(Enumerable.Repeat("“”", marks.Length / 2)), marks, $"{name}: {paragraph}");
                    StringAssert.DoesNotMatch(@"\w“|“\s|\s”|”\w|“”", paragraph, name);
                }
            }
        }

        [Test]
        public void EveryActIsTalkedInAndEachSpeakerHasAParagraph()
        {
            foreach (var (name, text) in ActTexts().Concat(FireScenes.All.Select(s => (s.title, s.text))))
            {
                StringAssert.Contains("“", text, name);
                foreach (string paragraph in text.Split(Paragraph, StringSplitOptions.None))
                {
                    var speakers = Regex.Matches(paragraph, @"” (?:says|asks) ([A-Z]\w+|the \w+ ?\w*)").Select(m => m.Groups[1].Value).Distinct().ToList();
                    Assert.LessOrEqual(speakers.Count, 1, $"{name}: {string.Join(", ", speakers)} speak in one paragraph");
                }
            }
        }

        // ---- The pages about the people ----

        // The four and the people of the town have a last page; of the others there is only what is told where they belong.
        private static readonly string[] Camp = { "wren", "bramble", "ashe", "ansel", "you", "tobin", "marla", "bram", "idda", "ysolde", "hale", "ghelbak", "veyra", "pell", "town" };
        private static readonly string[] Others = { "kester", "perrin", "hild", "breathless" };

        [Test]
        public void EveryPersonHasPagesThatGrow()
        {
            var people = PeoplePages.All.GroupBy(p => p.id).ToList();
            CollectionAssert.AreEquivalent(Camp.Concat(Others), people.Select(p => p.Key));
            foreach (var person in people)
            {
                Assert.AreEqual(1, person.Select(p => p.name).Distinct().Count(), person.Key);
                Assert.That(person.Select(p => p.afterAct), Is.Ordered.And.Unique, person.Key);
                if (Camp.Contains(person.Key)) Assert.AreEqual(12, person.Last().afterAct, $"{person.Key}: what becomes of them");
                foreach (var page in person)
                {
                    Assert.That(page.afterAct, Is.InRange(0, 12), page.id);
                    Assert.That(Words(page.text), Is.InRange(25, 115), $"{page.id} {page.afterAct}");
                    StringAssert.DoesNotContain("\n", page.text, page.id);
                }
            }
            CollectionAssert.AreEqual(people.SelectMany(p => p), PeoplePages.All, "the pages of one person stand together");
        }

        [Test]
        public void EverybodyHasTheirOwnPortraitAndTheFreedQueenNotTheOldOne()
        {
            foreach (var page in PeoplePages.All.Where(p => p.portrait != PeoplePages.NoPortrait)) StringAssert.StartsWith(page.id, page.portrait);
            Assert.AreEqual("veyra_before", PeoplePages.All.Last(p => p.id == "veyra").portrait, "she is no longer that queen");
            foreach (string id in Camp.Except(new[] { "you", "town" })) Assert.AreNotEqual(PeoplePages.NoPortrait, PeoplePages.All.First(p => p.id == id).portrait, id);
        }

        [Test]
        public void TheFirstSentenceOfAnActStandsAloneOnTheBoard()
        {
            foreach (var act in StoryTexts.Acts)
            {
                string first = BookText.FirstSentence(act.Value.opening);
                Assert.That(first.Length, Is.InRange(10, 200), $"act {act.Key}: {first}");
            }
        }

        [Test]
        public void NobodyIsShownBeforeTheyAreMet()
        {
            int First(string id) => PeoplePages.All.Where(p => p.id == id).Min(p => p.afterAct);
            Assert.AreEqual((1, 1, 1, 9, 6, 11), (First("you"), First("ghelbak"), First("veyra"), First("pell"), First("kester"), First("perrin")));
            Assert.AreEqual((3, 3), (First("hild"), First("breathless")));
            foreach (string id in new[] { "wren", "bramble", "ashe", "ansel", "tobin", "marla", "bram", "idda", "ysolde", "hale", "town" }) Assert.AreEqual(0, First(id), id);
        }
    }
}
