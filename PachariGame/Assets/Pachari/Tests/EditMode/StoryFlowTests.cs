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
    /// The twelve acts are one story: what is laid down early is paid later, the numbers stay the same from the first act to the last, and
    /// what the player learns is told at its place and nowhere before it.
    /// </summary>
    public class StoryFlowTests
    {
        private static double PlaceOf(string title) => StoryPlaces.All().Single(t => t.name == title).place;
        private static IEnumerable<string> Paragraphs(string text) => text.Split("\n\n");

        /// <summary>Everything a player may read at any time, so also in act 1.</summary>
        private static IEnumerable<(string name, string text)> AlwaysOpen()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            return database.AllItems.Where(i => i.Id != LastAct.LanternId).Select(i => (i.Id, i.DisplayName + " " + i.Description))
                .Concat(MonsterTexts.Ids.Select(id => (id, MonsterTexts.Of(id))))
                .Concat(database.CombatAreas.Select(a => (a.Id, a.DisplayName + " " + a.Description)))
                .Concat(database.Dungeons.Select(d => (d.Id, d.DisplayName + " " + d.Description)))
                .Concat(RaidCatalog.Bosses.Select(b => (b.Id, b.Description)))
                .Concat(CompanionCatalog.All.Select(p => (p.Id, p.Blurb)))
                .Concat(Stories.All.SelectMany(s => s.Pages).Select(p => (p.Id, p.Hint + " " + p.Text)));
        }

        // ---- What is laid down is paid ----

        [Test] public void WhatIsLaidDownComesBack() => Cases.Run(this);
        [Case("matchbox", 1, 4, 8, 9)]
        [Case("\\bcup\\b", 1, 2, 5, 7, 10)]
        [Case("lamp", 1, 2, 3, 5, 6, 8, 9)]
        [Case("top button", 2, 12)]
        [Case("\\bwash", 1, 5, 8, 12)]
        [Case("\\bknots?\\b", 5, 11)]
        [Case("[Ss]top", 5, 12)]
        [Case("whistle", 5, 6)]
        [Case("gray socks", 3, 12)]
        [Case("[Ff]orty-one", 3, 10, 12)]
        [Case("Hold still", 2, 10, 12)]
        [Case("at that hour|at the hour", 10, 12)]
        [Case("Lise", 8, 10)]
        [Case("It was not you", 10, 11, 12)] // she says it in the end. The names of Oswin and Marten went with the old last scene
        [Case("short", 2, 9)]
        [Case("horse", 2, 5, 10)]
        private void WhatIsLaidDownComesBack(string thing, params int[] acts)
        {
            foreach (int act in acts) StringAssert.IsMatch(thing, StoryPlaces.Act(act), $"{thing} in act {act}");
        }

        [Test]
        public void TheQueenIsFeltInEveryAct()
        {
            for (int act = 1; act <= 12; act++) StringAssert.IsMatch(@"\b(Veyra|[Tt]he queen|riders?)\b", StoryPlaces.Act(act), $"act {act}");
        }

        [Test]
        public void TheNumbersStayTheSame()
        {
            StringAssert.Contains("I count four bowls", StoryTexts.Acts[1].ending);
            StringAssert.Contains("There are nineteen names.", StoryPlaces.All().Single(t => t.name == "The Morning").text);
            foreach (var (name, _, text) in StoryPlaces.All())
            {
                foreach (Match days in Regex.Matches(text, @"(\w+) days (?:down there|in the cellar)")) Assert.AreEqual("eleven", days.Groups[1].Value, name);
                if (name != "quest.combat.goblins-at-the-gate") foreach (Match goblins in Regex.Matches(text, @"\b(\w+) goblins\b(?! (?:do|go|have))")) StringAssert.DoesNotMatch("(?i)^(ten|twenty|thirty|fifty)$", goblins.Groups[1].Value, name);
            }
        }

        // ---- What is told where ----

        [Test]
        public void ThatAsheWasTheCommanderIsReadFirstAtTheCrossroads()
        {
            double crossroads = PlaceOf("The Crossroads");
            foreach (var (name, place, text) in StoryPlaces.All().Where(t => t.place < crossroads))
                foreach (string paragraph in Paragraphs(text)) StringAssert.DoesNotMatch(@"(?s)\bAshe\b.*\b[Cc]ommander|\b[Cc]ommander.*\bAshe\b", paragraph, name);
            foreach (var (name, text) in AlwaysOpen()) StringAssert.DoesNotMatch(@"(?i)\bcommander", text ?? "", name);
            StringAssert.Contains("Ashe looks up.", FireScenes.All.Single(s => s.title == "The Crossroads").text);
        }

        [Test]
        public void WhoAnselIsStaysHiddenUntilTheThroneHall()
        {
            double hall = PlaceOf("The Throne Hall");
            foreach (var (name, _, text) in StoryPlaces.All().Where(t => t.place < hall))
                foreach (string paragraph in Paragraphs(text)) StringAssert.DoesNotMatch(@"(?s)\bAnsel\b.*\bVeyra\b|\bVeyra\b.*\bAnsel\b", paragraph, name);
            foreach (var (name, text) in AlwaysOpen()) StringAssert.DoesNotMatch(@"\bAnsel\b", text ?? "", name);
            foreach (var later in LaterTexts.All.Where(t => t.act < 8)) StringAssert.DoesNotMatch(@"\bAnsel\b", later.text, later.id);
        }

        [Test]
        public void SomeThingsAreFirstNamedInTheirAct()
        {
            foreach (var (word, from) in new[] { (@"\bPell\b", 90.0), (@"\bNeferis\b", 100), (@"\bKester\b", 50), (@"\bWenna\b", 40), (@"\bHroth\b", 70), (@"\bSalt\b(?! of)", 90), (@"\bPerrin\b", 59) })
                foreach (var (name, _, text) in StoryPlaces.All().Where(t => t.place < from)) StringAssert.DoesNotMatch(word, text, name);
        }

        [Test]
        public void TheNightWithTheKnifeIsTheBeginningOfActSeven()
        {
            StringAssert.StartsWith("Late that night, Wren kneels in the snow beside Ashe and holds a knife to her throat.", StoryTexts.Acts[7].opening);
            StringAssert.EndsWith("“I’m not done with you,” she says.", StoryTexts.Acts[7].opening);
            StringAssert.EndsWith("One is missing.", StoryTexts.Acts[6].ending);
            var morning = StoryPlaces.Pages().Single(p => p.Title == "The Morning");
            Assert.IsTrue(morning.IsAtBeginning && morning.Act == 7);
        }

        [Test]
        public void ThePageOfTheThroneHallComesAfterTheThreeStepsAndBeforeTheFight()
        {
            var quests = StoryQuests.Build();
            foreach (string title in new[] { "The Throne Hall", "Which Way?" })
            {
                var page = StoryPlaces.Pages().Single(p => p.Title == title);
                var after = quests.Single(q => q.Id == page.AfterQuestId);
                var last = quests.Single(q => q.ActNumber == page.Act && q.IsActFinal);
                Assert.AreEqual(last.Stop - 1, after.Stop, title);
            }
            var list = StoryPlaces.Pages().Single(p => p.Title == "The List");
            Assert.AreEqual(quests.First(q => q.ActNumber == 3).Stop, quests.Single(q => q.Id == list.AfterQuestId).Stop);
        }

        // ---- The old story is gone ----

        [Test]
        public void NothingOfTheOldStoryIsLeftInTheTextsOfTheActs()
        {
            foreach (var (name, _, text) in StoryPlaces.All())
                StringAssert.DoesNotMatch(@"(?i)\bseals?\b|\bkeepers?\b|Anselm|\bOrla\b|(?-i:\bThorn\b)(?! Treants)|King’s Gate|star stood|the hollow comes", text, name);
        }
    }
}
