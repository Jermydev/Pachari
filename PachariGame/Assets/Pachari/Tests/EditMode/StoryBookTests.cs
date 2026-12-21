using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>The acts read like a book: two or three told paragraphs, the rest is talk, each speaker in a paragraph of their own. And the pages about the people.</summary>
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
        public void EveryActHasTwoToFourToldParagraphsAndIsNotTooLong()
        {
            Assert.AreEqual(12, StoryTexts.Acts.Count);
            foreach (var (number, act) in StoryTexts.Acts.Select(a => (a.Key, a.Value)))
            {
                // A short beat between two speeches ("Nobody moves.") is part of the talk, not a told paragraph.
                var told = new[] { act.opening, act.ending }.SelectMany(t => t.Split(Paragraph, StringSplitOptions.None)).Where(p => !p.Contains('“') && Words(p) > 30).ToList();
                Assert.That(told.Count, Is.InRange(2, 4), $"act {number}: told paragraphs");
                Assert.That(told.Sum(Words), Is.InRange(100, 240), $"act {number}: told words");
                Assert.That(Words(act.opening) + Words(act.ending), Is.InRange(200, LongestAct(number)), $"act {number}: all words");
            }
        }

        // The first act brings everybody together, the sixth has the reveal and the seventh the night: these three may be longer.
        private static int LongestAct(int number) => number switch { 1 or 8 => 560, 5 or 6 => 530, 7 => 640, _ => 460 };

        [Test]
        public void EveryParagraphIsWhole()
        {
            foreach (var (name, text) in ActTexts())
                foreach (string paragraph in text.Split(Paragraph, StringSplitOptions.None))
                {
                    Assert.AreEqual(paragraph.Trim(), paragraph, name);
                    StringAssert.IsMatch(@"^[A-Z“].*[.!?]”?$", paragraph, name);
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
            foreach (var (name, text) in ActTexts())
            {
                StringAssert.Contains("“", text, name);
                foreach (string paragraph in text.Split(Paragraph, StringSplitOptions.None))
                {
                    var speakers = Regex.Matches(paragraph, @"” (?:says|asks) ([A-Z]\w+|the \w+ ?\w*)").Select(m => m.Groups[1].Value).Distinct().ToList();
                    Assert.LessOrEqual(speakers.Count, 1, $"{name}: {string.Join(", ", speakers)} speak in one paragraph");
                }
            }
        }

        [Test]
        public void TheOpeningsStillNameTheRoadAheadAndTheThree()
        {
            foreach (string person in new[] { "Wren", "Bramble", "Ashe" })
                foreach (var act in StoryTexts.Acts)
                    StringAssert.IsMatch($@"\b{person}\b", act.Value.opening + act.Value.ending + string.Concat(StoryQuests.Build().Where(q => q.ActNumber == act.Key).Select(q => q.Description)), $"act {act.Key}");
        }

        // ---- The pages about the people ----

        [Test]
        public void EveryPersonHasPagesThatGrow()
        {
            var people = PeoplePages.All.GroupBy(p => p.id).ToList();
            CollectionAssert.AreEquivalent(new[] { "wren", "bramble", "ashe", "ansel", "you", "tobin", "marla", "bram", "idda", "ysolde", "hale", "ghelbak", "veyra", "veyra_before", "pell", "keepers" }, people.Select(p => p.Key));
            foreach (var person in people)
            {
                if (person.Key != "veyra") Assert.AreEqual(1, person.Select(p => p.portrait).Distinct().Count(), person.Key);
                if (person.Key != "ansel") Assert.AreEqual(1, person.Select(p => p.name).Distinct().Count(), person.Key);
                Assert.That(person.Select(p => p.afterAct), Is.Ordered.And.Unique, person.Key);
                Assert.GreaterOrEqual(person.Count(), person.Key == "veyra_before" ? 2 : 3, person.Key);
                Assert.AreEqual(12, person.Last().afterAct, $"{person.Key}: what becomes of them");
                foreach (var page in person)
                {
                    Assert.That(page.afterAct, Is.InRange(0, 12), page.id);
                    Assert.That(Words(page.text), Is.InRange(30, 75), $"{page.id} {page.afterAct}");
                    StringAssert.DoesNotContain("\n", page.text, page.id);
                }
            }
            CollectionAssert.AreEqual(people.SelectMany(p => p), PeoplePages.All, "the pages of one person stand together");
        }

        [Test]
        public void EverybodyHasTheirOwnPortraitAndTheFreedQueenNotTheOldOne()
        {
            var faces = Enum.GetNames(typeof(StoryPerson)).Select(n => n.ToLowerInvariant()).ToList();
            foreach (var page in PeoplePages.All.Where(p => p.id != "veyra" || p.afterAct < 8)) Assert.AreEqual(page.id is "keepers" or "you" ? PeoplePages.NoPortrait : page.id, page.portrait, page.id);
            foreach (var page in PeoplePages.All.Where(p => p.id == "veyra" && p.afterAct >= 8)) Assert.AreNotEqual("veyra", page.portrait, "she is no longer that queen");
            CollectionAssert.IsSubsetOf(faces, PeoplePages.All.Select(p => p.id));
        }

        [Test]
        public void AnselIsCalledKingOnlyAfterActEightAndInTheEndHeHasHisOwnNameAgain()
        {
            CollectionAssert.AreEqual(new[] { (0, "Ansel Wick"), (3, "Ansel Wick"), (5, "Ansel Wick"), (8, "King Anselm"), (10, "King Anselm"), (12, "Ansel Wick") },
                PeoplePages.All.Where(p => p.id == "ansel").Select(p => (p.afterAct, p.name)));
        }

        [Test]
        public void TheFirstSentenceOfAnActStandsAloneOnTheBoard()
        {
            foreach (var act in StoryTexts.Acts)
            {
                string first = BookText.FirstSentence(act.Value.opening);
                Assert.That(first.Length, Is.InRange(10, 200), $"act {act.Key}: {first}");
                StringAssert.DoesNotContain("“", first, $"act {act.Key}");
            }
        }

        [Test]
        public void NobodyIsShownBeforeTheyAreMet()
        {
            int First(string id) => PeoplePages.All.Where(p => p.id == id).Min(p => p.afterAct);
            Assert.AreEqual((1, 1, 8, 9, 3), (First("ghelbak"), First("veyra"), First("veyra_before"), First("pell"), First("keepers")));
            foreach (string id in new[] { "wren", "bramble", "ashe", "ansel", "tobin", "marla", "bram", "idda", "ysolde", "hale" }) Assert.AreEqual(0, First(id), id);
        }
    }
}
