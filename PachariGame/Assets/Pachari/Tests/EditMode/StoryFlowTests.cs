using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The twelve acts are one story: each begins with something the one before it left behind, the hunter and the clock are felt in every
    /// act, and who Ashe was is told in one place and nowhere before it.
    /// </summary>
    public class StoryFlowTests
    {
        private const int Reveal = 69; // the ending of act 6; act 4 begins at 40, its quests follow by their number, and it ends at 49

        private static IEnumerable<(string name, double place, string text)> MainStory()
        {
            foreach (var act in StoryTexts.Acts)
            {
                yield return ($"opening {act.Key}", act.Key * 10, act.Value.opening);
                yield return ($"ending {act.Key}", act.Key * 10 + 9, act.Value.ending);
            }
            foreach (var scene in FireScenes.All) yield return ($"scene {scene.act}", scene.act * 10 + StoryQuests.Build().Single(q => q.Id == scene.afterQuestId).Step / 2.0 + .25, scene.title + " " + scene.text);
            foreach (var quest in StoryQuests.Build()) yield return (quest.Id, quest.ActNumber * 10 + quest.Step / 2.0, quest.Title + " " + quest.Description);
            foreach (var page in PeoplePages.All) yield return ($"page {page.id} {page.afterAct}", page.afterAct * 10 + 9.5, page.text);
            foreach (var later in LaterTexts.All) yield return ($"later {later.id}", later.act * 10 + 9.5, later.text);
        }

        /// <summary>Everything a player may read at any time, so also in act 1.</summary>
        private static IEnumerable<(string name, string text)> AlwaysOpen()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            return database.AllItems.Select(i => (i.Id, i.DisplayName + " " + i.Description))
                .Concat(MonsterTexts.Ids.Select(id => (id, MonsterTexts.Of(id))))
                .Concat(database.CombatAreas.Select(a => (a.Id, a.DisplayName + " " + a.Description)))
                .Concat(database.Dungeons.Select(d => (d.Id, d.DisplayName + " " + d.Description)))
                .Concat(RaidCatalog.Bosses.Select(b => (b.Id, b.Description)))
                .Concat(CompanionCatalog.All.Select(p => (p.Id, p.Blurb)))
                .Concat(Stories.All.SelectMany(s => s.Pages).Select(p => (p.Id, p.Hint + " " + p.Text)));
        }

        private static string WholeAct(int act) => string.Join("\n", MainStory().Where(t => t.place >= act * 10 && t.place <= act * 10 + 9).Select(t => t.text));

        // ---- One part leads into the next ----

        // What stands at the end of the act before and at the beginning of this one.
        [TestCase(2, "letter")]
        [TestCase(3, "book")]
        [TestCase(3, "outpost|river|water")]
        [TestCase(4, "bells")]
        [TestCase(5, "rider")]
        [TestCase(6, "Spiritwood")]
        [TestCase(6, "quickly")]
        [TestCase(7, "knife|knives")]
        [TestCase(7, "snow\\w*")]
        [TestCase(8, "windows?")]
        [TestCase(9, "lamps?")]
        [TestCase(10, "gold")]
        [TestCase(11, "light")]
        [TestCase(12, "bowl")]
        public void AnActBeginsWithWhatTheLastOneLeftBehind(int act, string thing)
        {
            StringAssert.IsMatch($@"\b({thing})\b", StoryTexts.Acts[act - 1].ending, $"the end of act {act - 1}");
            StringAssert.IsMatch($@"\b({thing})\b", StoryTexts.Acts[act].opening, $"the beginning of act {act}");
        }

        [Test]
        public void TheBookOfTheWardenNamesTheRoadsAhead()
        {
            foreach (string road in new[] { "Karn, to his forge in the crater", "Maris, home to the bay", "Thorn, to Spiritwood", "Veyra, north", "The fifth line is washed out" })
                StringAssert.Contains(road, StoryTexts.Acts[2].ending);
            StringAssert.Contains("Karn, to his forge in the crater", StoryTexts.Acts[3].opening);
            StringAssert.Contains("Maris, home to the bay", StoryTexts.Acts[4].opening);
            StringAssert.Contains("the third name in the book", StoryTexts.Acts[5].opening);
            StringAssert.Contains("The fourth line in the book says north.", StoryTexts.Acts[7].opening);
            StringAssert.Contains("The fifth name in the book was Orla.", StoryTexts.Quests["quest.act3.astral_hydra"].text);
        }

        [Test]
        public void TheQueenIsFeltInEveryActUntilSheFalls()
        {
            for (int act = 1; act <= 8; act++) StringAssert.IsMatch(@"\b(Veyra|[Tt]he queen|riders?)\b", WholeAct(act), $"act {act}");
        }

        [Test]
        public void TheLampsAreLitEarlierInEveryAct()
        {
            string[] hours = { "at eight", "at seven", "at six", "at five", "at four", "at three", "at noon", "does not put out the lamps at all" };
            for (int act = 1; act <= hours.Length; act++)
            {
                string text = WholeAct(act);
                StringAssert.IsMatch($@"\blamps?\b[^.]*{hours[act - 1]}|He lights them {hours[act - 1]}|{hours[act - 1]}", text, $"act {act}");
                foreach (string other in hours.Where(h => h != hours[act - 1])) StringAssert.DoesNotContain("lamps " + other, text, $"act {act}");
            }
        }

        [Test]
        public void AFarPlaceIsNamedBeforeTheRoadGoesThere()
        {
            foreach (var (place, act) in new[] { ("Tock", 5), ("Spiritwood", 6), (@"[Tt]he pass|That is the pass", 7), (@"queen in the desert", 10), (@"for the summit", 11) })
                Assert.IsTrue(MainStory().Any(t => t.place < act * 10 && Regex.IsMatch(t.text, place)), $"{place} before act {act}");
        }

        // ---- The two gates ----

        [Test]
        public void EveryGateHasItsName()
        {
            foreach (var (name, _, text) in MainStory().Where(t => Regex.IsMatch(t.text, @"\b[Gg]ates?\b")))
                StringAssert.IsMatch("North Gate|King’s Gate", text, name + ": which gate?");
        }

        [Test]
        public void BothGatesAreExplained()
        {
            StringAssert.Contains("The one that never opens.", StoryTexts.Acts[1].opening);
            StringAssert.Contains("Whoever came up the pass got a bowl", FireScenes.All.Single(s => s.act == 2).text);
            StringAssert.Contains("the only way through the wall: the North Gate", StoryTexts.Acts[8].opening);
            StringAssert.Contains("“The North Gate was for him,” she says. “Only for him.", StoryTexts.Acts[8].ending);
            StringAssert.Contains("across the only path to the last seal", StoryTexts.Acts[9].ending);
            StringAssert.Contains("There are no bridges", StoryTexts.Acts[9].ending);
            foreach (int act in new[] { 3, 4, 6 })
                Assert.IsTrue(StoryQuests.Build().Any(q => q.ActNumber == act && Regex.IsMatch(q.Description, "[Ff]or the bridges")), $"goods for the bridges in act {act}");
            foreach (string text in new[] { StoryTexts.Acts[10].opening, StoryTexts.Acts[11].opening, StoryTexts.Acts[11].ending, FireScenes.All.Single(s => s.act == 11).text })
            {
                StringAssert.Contains("North Gate", text);
                StringAssert.Contains("King’s Gate", text);
            }
        }

        // ---- The commander ----

        [Test]
        public void NobodyIsToldBeforeTheRevealWhatAsheWas()
        {
            foreach (var (name, _, text) in MainStory().Where(t => t.place < Reveal)) StringAssert.DoesNotMatch(@"(?i)\bcommand\w*", text, name);
            foreach (var (name, text) in AlwaysOpen()) StringAssert.DoesNotMatch(@"(?i)\bcommand\w*", text ?? "", name);
        }

        [Test]
        public void TheRevealIsOneWordAndWrensQuestion()
        {
            string ending = StoryTexts.Acts[6].ending;
            int word = ending.IndexOf("“Commander,” he says.", StringComparison.Ordinal), question = ending.IndexOf("“You were their commander?” says Wren.", StringComparison.Ordinal);
            Assert.Greater(word, 0);
            Assert.Greater(question, word);
            StringAssert.Contains("Bramble has Wren, with both arms", ending);
            StringAssert.EndsWith("One is missing.", ending);
        }

        [Test]
        public void TheCluesLieBeforeTheReveal()
        {
            StringAssert.Contains("There is one more line.", StoryTexts.Acts[1].ending);
            StringAssert.Contains("Ashe shakes her head", StoryTexts.Quests["quest.combat.goblins-at-the-gate"].text);
            StringAssert.Contains("You only stood at the North Gate", StoryTexts.Acts[5].ending);
            StringAssert.Contains("In that letter. What was it?", StoryTexts.Acts[6].ending.Replace("“", "").Replace("”", ""));
        }

        [Test]
        public void InTheNightOnlyTheTwoAreAwakeAndNobodyIsForgiven()
        {
            string night = StoryTexts.Acts[7].opening;
            StringAssert.Contains("Nobody else is awake, not even you.", night);
            StringAssert.Contains("Bramble sleeps", night);
            StringAssert.Contains("She does not reach for it.", night);
            StringAssert.Contains("I have not finished with you", night);
            StringAssert.DoesNotMatch(@"\b[Ww]e\b", string.Concat(Regex.Matches(night, "“[^”]*”").Select(m => m.Value)), "tonight she says I");
            StringAssert.DoesNotMatch(@"(?i)forgiv|sorry", night);
            int words = Regex.Matches(night, @"\S+").Count;
            foreach (var act in StoryTexts.Acts)
                foreach (string other in new[] { act.Value.opening, act.Value.ending }.Where(t => t != night)) Assert.Greater(words, Regex.Matches(other, @"\S+").Count, "the longest scene of the story");
        }

        [Test]
        public void WhatWrenSaysInTheNightIsAnsweredInTheCitadel()
        {
            StringAssert.Contains("There was a stove in the maids’ room", StoryTexts.Acts[7].opening);
            StringAssert.Contains("One stove for the maids’ room, to be paid from the commander’s wages.", StoryTexts.Quests["quest.act8.light-for-the-lost"].text);
        }

        [Test]
        public void WrenIsSurprisedByTheOneUnderTheArmor()
        {
            string opening = StoryTexts.Acts[5].opening;
            StringAssert.Contains("a blue dress that Idda has lent her", opening);
            StringAssert.Contains("“We are twenty-six,” says Ashe", opening);
            foreach (var (name, _, text) in MainStory().Where(t => t.place < 50)) StringAssert.DoesNotMatch(@"\bAshe\b[^.]*\btwenty-six\b", text, name);
        }

        // ---- The queen ----

        [Test]
        public void TheQueenIsPoliteUntilTheHollowComesOutOfHerAndThenSheIsHerself()
        {
            StringAssert.Contains("in its light her shadow has wings", StoryTexts.Quests["quest.act3.eclipse_queen"].text);
            string ending = StoryTexts.Acts[8].ending;
            var order = new[] { "the Hollow comes out of her", "a human eye", "When the sun breaks", "only a tired woman", "“It was not you,”", "He took it." }.Select(s => ending.IndexOf(s, StringComparison.Ordinal)).ToList();
            Assert.That(order, Is.Ordered);
            Assert.Greater(order[0], 0);
        }

        [Test]
        public void OnlyAnselAndIddaAreOldAmongThePeopleOfTheCamp()
        {
            foreach (var page in PeoplePages.All.Where(p => p.id is "marla" or "tobin" or "hale" or "bram" or "ysolde" or "pell"))
                StringAssert.DoesNotMatch(@"(?i)past fifty|\b(he|she) is (very )?old\b|old (woman|man|knee)|gr[ae]y (hair|beard)", page.text, $"{page.id} {page.afterAct}");
        }
    }
}
