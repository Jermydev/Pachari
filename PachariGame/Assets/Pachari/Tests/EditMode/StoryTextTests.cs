using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The story's texts on goods, monsters and places: all there, short enough, and none tells the story too early.</summary>
    public class StoryTextTests
    {
        private const int LongestItem = 140, LongestArea = 150, LongestRaid = 120;
        // Goods whose text stands in a generator of their own, and not in ItemTexts.txt.
        private static readonly string[] InGenerators =
        {
            "old_coin", "silver_locket", "message_in_a_bottle", "sunken_crown", "gold_doubloon", "captains_compass", "jeweled_goblet", "starfall_idol",
            "old_boot", "ghost_pike", "drowned_miners_lamp", "tidecaller_ring", "sunken_captains_hat", "mossback_cloak", "apprentice_spell_book",
            "tome_of_the_deep_tide", "book_of_thorns", "voidbound_grimoire", "frostbound_tome", "cloak_of_the_night_king", "soldier_tag_necklace",
            "traveler_wool_cloak", "weavers_honey_cakes", "drowned_bell", "lantern_shawl", "starlit_geode", "night_watch_pie", "stargazer_tea",
            "old_road_boots", "hollow_hart_flute", "ashkeepers_tongs", "eclipse_coat", "heart_of_amber", "crown_of_the_white_stag",
        };

        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private IEnumerable<CombatEnemyDefinition> Enemies => database.CombatAreas.SelectMany(a => a.Enemies)
            .Concat(database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy)).Where(e => e != null);

        private static void IsReadable(string text, int longest, string what)
        {
            Assert.That(text.Trim().Length, Is.InRange(15, longest), what);
            foreach (string wrong in new[] { "—", "–", " - ", "  ", "*", "`", "TODO", "Users" }) StringAssert.DoesNotContain(wrong, text, what);
            Assert.IsTrue(".!?\"”".Contains(text[^1]), what + " ends like a sentence");
        }

        [Test]
        public void TheListAndTheGoodsSayTheSame()
        {
            var list = ItemTexts.Read();
            Assert.AreEqual(51, list.Count);
            CollectionAssert.AllItemsAreUnique(list.Select(t => t.Id));
            foreach (var (id, isArea, text) in list)
            {
                IsReadable(text, isArea ? LongestArea : LongestItem, id);
                string now = isArea ? database.CombatAreas.SingleOrDefault(a => a.Id == id)?.Description : database.FindItem(id)?.Description;
                Assert.AreEqual(text, now, id);
            }
        }

        [Test]
        public void TheGeneratorsWriteTheTextTheGoodsHave()
        {
            string sources = string.Concat(new[] { "FishingContentGenerator.cs", "MageGearGenerator.cs", "SecretRecipeGenerator.cs", "WorkGearGenerator.cs", "WorkGear.txt" }
                .Select(f => File.ReadAllText(Path.GetFullPath("Assets/Pachari/Editor/" + f))));
            foreach (string id in InGenerators)
            {
                string text = database.FindItem(id)?.Description;
                Assert.IsNotNull(text, id);
                IsReadable(text, LongestItem, id);
                Assert.IsTrue(sources.Contains(text) || sources.Contains(text.Replace("\"", "\\\"")), $"{id}: the next run would bring another text");
            }
        }

        [Test]
        public void EveryMonsterHasATextAndNoTextIsWithoutAMonster()
        {
            CollectionAssert.AreEquivalent(Enemies.Select(e => e.Id).Distinct(), MonsterTexts.Ids);
            foreach (string id in MonsterTexts.Ids) IsReadable(MonsterTexts.Of(id), MonsterTexts.Longest, id);
            CollectionAssert.AllItemsAreUnique(MonsterTexts.Ids.Select(id => MonsterTexts.Of(id)));
            Assert.IsEmpty(MonsterTexts.Of("nobody"));
            Assert.IsEmpty(MonsterTexts.Of(null));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant)) IsReadable(boss.Description, LongestRaid, boss.Id);
        }

        [Test]
        public void NobodyIsNamedAsTheKing()
        {
            var texts = database.AllItems.Select(i => i.Description).Concat(MonsterTexts.Ids.Select(id => MonsterTexts.Of(id)))
                .Concat(database.CombatAreas.Select(a => a.Description)).Concat(RaidCatalog.Bosses.Select(b => b.Description))
                .Concat(CompanionCatalog.All.Select(p => p.Blurb));
            foreach (string text in texts) Assert.IsFalse(text.Contains("Ansel") || text.Contains("ANS"), text);
            foreach (string id in new[] { "old_coin", "moonpetal_roast", "sealkeepers_lantern", "dawnfruit" })
                Assert.AreNotEqual(LaterTexts.All.Single(t => t.id == id).text, database.FindItem(id).Description, id);
        }

        [Test]
        public void TheSecondTextsAreFewAndEachBelongsToSomething()
        {
            Assert.LessOrEqual(LaterTexts.All.Count, 15);
            CollectionAssert.AllItemsAreUnique(LaterTexts.All.Select(t => t.id));
            foreach (var (id, act, text) in LaterTexts.All)
            {
                bool known = id is LaterTexts.Garrick or LaterTexts.Peddler || id == RaidCatalog.Giant.Id || MonsterTexts.Ids.Contains(id) || database.FindItem(id) != null;
                Assert.IsTrue(known, id);
                Assert.That(act, Is.InRange(1, 12), id);
                IsReadable(text, LongestItem, id);
            }
        }

        [Test]
        public void ASecondTextIsReadOnceItsActIsFinished()
        {
            var session = GameSession.CreateNew(0, "Story", DateTime.UtcNow, database);
            const string id = "forgefire_pie";
            var (_, act, later) = LaterTexts.All.Single(t => t.id == id);
            Assert.AreEqual("first", LaterTexts.Or(id, "first", null));
            Assert.AreEqual("first", LaterTexts.Or(id, "first", session.Quests));
            session.Quests.Restore(session.Quests.Definitions.Where(q => q.ActNumber <= act)
                .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            Assert.AreEqual(later, LaterTexts.Or(id, "first", session.Quests));
            Assert.AreEqual("first", LaterTexts.Or("quartz", "first", session.Quests), "most things have only one text");
        }

        [Test]
        public void ThePeopleOfTheStoryKeepTheirNames()
        {
            foreach (string name in new[] { "Wren", "Ash", "Ashe", "Bram", "Bramble", "Ansel", "Tobin", "Marla", "Idda", "Garrick" })
            {
                CollectionAssert.DoesNotContain(HeroNames.All, name);
                CollectionAssert.DoesNotContain(TestParty.Names, name);
            }
            CollectionAssert.AllItemsAreUnique(TestParty.Names);
        }

        [Test]
        public void TheShardOfTheTowerTellsWhatItIs()
        {
            var trophy = TrophyCatalog.For(database).Find("tower.20");
            StringAssert.Contains("table for six", trophy.Told);
            StringAssert.DoesNotContain("table for six", trophy.How);
        }

        // Texts are read sentence by sentence; a sentence may end inside a speech.
        private static IEnumerable<string> Sentences(string text) => Regex.Split(text, @"(?<=[.!?][”""]?)\s+");

        // Every text of the main story with its place: act 4 begins at 40, its quests follow by their number, and it ends at 49. A page
        // about a person that comes after act 4 is read after that.
        private static IEnumerable<(string name, double place, string text)> MainStory()
        {
            foreach (var act in StoryTexts.Acts)
            {
                yield return ($"opening {act.Key}", act.Key * 10, act.Value.opening);
                yield return ($"ending {act.Key}", act.Key * 10 + 9, act.Value.ending);
            }
            foreach (var scene in FireScenes.All) yield return ($"scene {scene.act}", scene.act * 10 + StoryQuests.Build().Single(q => q.Id == scene.afterQuestId).Step / 2.0 + .25, scene.title + " " + scene.text);
            foreach (var quest in StoryQuests.Build()) yield return (quest.Id, quest.ActNumber * 10 + quest.Step / 2.0, quest.Description);
            foreach (var page in PeoplePages.All) yield return ($"page {page.id} {page.afterAct}", page.afterAct * 10 + 9.5, page.text);
        }

        [Test]
        public void AsheIsAKnightAndTheWoodIsBramsWork()
        {
            foreach (var (name, _, text) in MainStory())
                foreach (string sentence in Sentences(text).Where(s => s.Contains("Ashe")))
                    StringAssert.DoesNotMatch(@"(?i)\b(carpent\w*|bowyer|chisels?|saws?|planes?|planks?|pencils?|beams?|nails?|hammers?)\b", sentence, name);
            string first = StoryTexts.Quests["quest.woodcutting.first-chips"].text;
            StringAssert.Contains("Ashe sweeps them away. She was a knight at the North Gate", first);
            StringAssert.Contains("Bram Oakes, the carpenter", first);
            foreach (var item in database.AllItems) StringAssert.DoesNotMatch(@"\bAshe\b", item.DisplayName + " " + item.Description, item.Id);
            Assert.AreEqual("Bram's Whisperwood Chisel", database.FindItem("woodworking_tool_kit").DisplayName);
        }

        [Test]
        public void TheGateAsheOpenedIsExplainedAtTheEndOfActEightAndNotBefore()
        {
            foreach (var (name, _, text) in MainStory().Where(t => t.place < 89))
            {
                StringAssert.DoesNotMatch(@"Anselm|freezing|recogni[sz]e|sent away", text, name);
                if (text.Contains("opened the North Gate")) StringAssert.DoesNotMatch(@"Ansel|\blamps?\b|\bold man\b", text, name);
            }
            StringAssert.Contains("I opened the North Gate once", StoryTexts.Quests["quest.act6.goblin-guests"].text);
            StringAssert.Contains("Only now do Wren and Ashe recognize his lamp.", StoryTexts.Acts[8].ending);
            StringAssert.Contains("I would do it again.", StoryTexts.Acts[12].ending);
        }

        [Test]
        public void NobodySaysThatBrambleHasASoftHeart()
        {
            var texts = MainStory().Select(t => (t.name, t.text)).Concat(database.AllItems.Select(i => (name: i.Id, text: i.Description)))
                .Concat(LaterTexts.All.Select(t => (name: t.id, t.text))).Where(t => t.text != null && Regex.IsMatch(t.text, @"\bBramble\b")).ToList();
            Assert.Greater(texts.Count, 20);
            foreach (var (name, text) in texts)
                StringAssert.DoesNotMatch(@"(?i)\b(gentle|gently|gentleness|kind|kindness|nice|nicely|friendly|soft|softy|softly|good-hearted|cares?)\b", text, name);
        }

        [Test]
        public void BrambleIsScaryToLookAtAndSaysLittle()
        {
            StringAssert.Contains("huge and full of scars. Strangers go silent and step aside.", StoryTexts.Quests["quest.fishing.cast-and-catch"].text);
            foreach (var (name, _, text) in MainStory().Where(t => Regex.IsMatch(t.text, @"\bBramble\b")))
                StringAssert.DoesNotMatch(@"(?i)\b(growl|grumbl|grump|complain|threat)\w*", text, name);
        }

        [Test]
        public void TheThreeAreNeverApart()
        {
            // The owner: Wren, Bramble and Ashe stay together in the story, nobody runs off or is lost.
            var texts = MainStory().Select(t => (t.name, t.text)).Concat(LaterTexts.All.Select(t => (name: t.id, t.text)))
                .Concat(Stories.All.SelectMany(s => s.Pages).Select(p => (name: p.Id, text: p.Text)))
                .Concat(database.AllItems.Where(i => i.Description != null).Select(i => (name: i.Id, text: i.Description)));
            foreach (var (name, text) in texts)
            {
                foreach (string sentence in Sentences(text).Where(s => Regex.IsMatch(s, @"\b(Wren|Bramble|Ashe)\b")))
                    StringAssert.DoesNotMatch(@"(?i)\b(lost|missing|gone|drowned|disappear\w*|vanish\w*|runs off|does not come|(comes?|came) back|empty bowl)\b", sentence, name);
                StringAssert.DoesNotContain("four boats", text, name);
            }
            StringAssert.Contains("there are five boats on the beach and three people in one blanket", StoryTexts.Acts[4].ending);
            StringAssert.Contains("sit at the fire, for the first time in the same row", StoryTexts.Acts[9].opening);
        }

        [Test]
        public void TheScarIsSeenEarlyAndTheQueenDidItHerself()
        {
            StringAssert.Contains("A small star is burnt into her cheek, the same star as on Ashe’s armor.", StoryTexts.Quests["quest.mining.first-vein"].text);
            StringAssert.Contains("She did this herself, with her own hand.", StoryTexts.Quests["quest.act3.tidal-boat"].text);
            StringAssert.Contains("The queen did it with her own hand.", StoryTexts.Quests["quest.act9.pell"].text);
            StringAssert.Contains("With my own hand", Stories.FindPage("five_keepers.4").Text);
        }

        [Test]
        public void NobodySaysBeforeTheEndOfActEightWhatWasStolenAndByWhom()
        {
            foreach (var (name, _, text) in MainStory().Where(t => t.place < 89))
            {
                StringAssert.DoesNotMatch(@"(?i)\b(thief|stolen|stole)\b.*\b(lamp|Ansel|old man)\b|\bhis lamp was\b", text, name);
                foreach (string paragraph in text.Split("\n\n").Where(p => Regex.IsMatch(p, @"\bcheek\b"))) StringAssert.DoesNotMatch(@"\bAnsel\b|\blamps?\b|\bold man\b", paragraph, name);
            }
            StringAssert.Contains("One winter night it was taken from the queen’s room, and Wren was called a thief.", StoryTexts.Acts[8].ending);
        }

        [Test]
        public void ThatTheStarWasHeldIsFirstUnderstoodAtTheEndOfActTen()
        {
            foreach (var (name, _, text) in MainStory().Where(t => t.place < 109))
                StringAssert.DoesNotMatch(@"(?i)let (it|the star) go\b|he held it|sang to a star|going out, and he|hungry winter", text, name);
            StringAssert.Contains("It wanted to go on, like every other star, and he held it.", StoryTexts.Acts[10].ending);
            StringAssert.Contains("We let it go.", StoryTexts.Acts[10].ending);
        }

        [Test]
        public void SomeThingsAreFirstExplainedInTheirAct()
        {
            // What is met here for the first time, and the place in the story from which it may be named.
            foreach (var (word, from) in new[] { (@"\bPell\b", 90.0), (@"\bOrla\b", 110), (@"\bVeyra\b", 10), ("(?i)table for six", 99), (@"\bthe knot into his silk|bad knot\b", 110), (@"\bNeferis\b", 100) })
                foreach (var (name, _, text) in MainStory().Where(t => t.place < from)) StringAssert.DoesNotMatch(word, text, name);
        }

        [Test]
        public void ThePastOfWrenAndBrambleIsToldEarly()
        {
            StringAssert.Contains("Wren is twenty. She was a street thief once", StoryTexts.Quests["quest.mining.first-vein"].text);
            StringAssert.Contains("He used to fight in the pits.", StoryTexts.Quests["quest.fishing.cast-and-catch"].text);
            foreach (var (name, _, text) in MainStory()) StringAssert.DoesNotContain("seventeen", text, name);
        }
    }
}
