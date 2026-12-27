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

        private static bool IsMaul(string id) => id.EndsWith("_maul");

        [Test]
        public void TheListAndTheGoodsSayTheSame()
        {
            var list = ItemTexts.Read();
            Assert.AreEqual((51, 30, 5), (list.Count(t => !SecondWeaponsTests.Has(t.Id) && !IsMaul(t.Id)), list.Count(t => SecondWeaponsTests.Has(t.Id)), list.Count(t => IsMaul(t.Id))));
            CollectionAssert.AllItemsAreUnique(list.Select(t => t.Id));
            foreach (var (id, isArea, text) in list) IsReadable(text, isArea ? LongestArea : LongestItem, id);
            foreach (var (id, isArea, text) in list)
            {
                if (IsMaul(id) && !NewMauls.IsOn) continue; // NewMaulsTests looks at those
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
        public void NobodyIsNamedBeforeTheStoryDoesIt()
        {
            var texts = database.AllItems.Where(i => i.Id != LastAct.LanternId).Select(i => i.DisplayName + " " + i.Description).Concat(MonsterTexts.Ids.Select(id => MonsterTexts.Of(id)))
                .Concat(database.CombatAreas.Select(a => a.Description)).Concat(RaidCatalog.Bosses.Select(b => b.Description))
                .Concat(CompanionCatalog.All.Select(p => p.Blurb));
            foreach (string text in texts) StringAssert.DoesNotMatch(@"\bAnsel\b|\bASHE\b|\bAshe\b", text);
            foreach (string id in new[] { "old_coin", "moonpetal_roast", "sealkeepers_lantern", "dawnfruit" })
                Assert.AreNotEqual(LaterTexts.All.Single(t => t.id == id).text, database.FindItem(id).Description, id);
        }

        [Test]
        public void NothingOutsideTheActsTellsTheOldStory()
        {
            var texts = database.AllItems.Select(i => (id: i.Id, text: i.DisplayName + ". " + i.Description)).Concat(MonsterTexts.Ids.Select(id => (id, text: MonsterTexts.Of(id))))
                .Concat(database.CombatAreas.Select(a => (id: a.Id, text: a.Description))).Concat(RaidCatalog.Bosses.Select(b => (id: b.Id, text: b.Description)))
                .Concat(LaterTexts.All.Select(t => (id: t.id, t.text))).Concat(Stories.All.SelectMany(s => s.Pages).Select(p => (id: p.Id, text: p.Hint + " " + p.Text)))
                .Concat(Stories.All.Select(s => (id: s.Id, text: s.Name + ". " + s.Title))).Concat(SecretRecipes.All.Select(r => (id: r.Id, text: r.Hint)))
                .Concat(TrophyCatalog.For(database).All.Select(t => (id: t.Id, text: t.Name + ". " + t.How + " " + t.Told)));
            foreach (var (id, text) in texts)
                StringAssert.DoesNotMatch(@"(?i)\bseal(s|keeper'?s?)?\b|five keepers|\bold king\b|star (stood|broke|went out|was shining|has stood)|the star\b(?! on)|\bfor six\b|Anselm|seventy years|the sky (went|is free|came back)", text ?? "", id);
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
            StringAssert.Contains("the tea in it was never drunk", trophy.Told);
            StringAssert.DoesNotContain("tea", trophy.How);
        }

        private static IEnumerable<(string name, double place, string text)> MainStory() => StoryPlaces.All();

        [Test]
        public void EveryTextOfTheActsIsReadable()
        {
            foreach (var (name, text) in MainStory().Select(t => (t.name, t.text)).Concat(StoryTexts.Prologue.Select(p => ("prologue " + p.title, p.text))).Append(("prologue", StoryTexts.PrologueEnd)))
            {
                foreach (string paragraph in text.Split("\n\n").Where(p => p.Contains('#'))) StringAssert.IsMatch(@"^### [A-Z][^#*]+$", paragraph, name);
                foreach (string wrong in new[] { "—", "–", " - ", "  ", "`", "TODO", "{", "<" }) StringAssert.DoesNotContain(wrong, text, name);
                Assert.AreEqual(0, text.Count(c => c == '*') % 2, name + ": every mark is closed");
            }
        }

        [Test]
        public void TheSignOfTheQueenIsTheThornRingEverywhere()
        {
            // The kingdom had a star once. The owner chose the flame in the ring of thorns instead, so the acts have no star at all any more.
            foreach (var (name, _, text) in MainStory()) StringAssert.DoesNotMatch(@"(?i)\bstars?\b|five points", text, name);
            foreach (var scene in StoryTexts.Prologue) StringAssert.DoesNotMatch(@"(?i)\bstars?\b", scene.text, scene.title);
            foreach (var text in Stories.All.SelectMany(s => s.Pages).Select(p => p.Text).Concat(database.AllItems.Select(i => i.Description ?? "")).Concat(MonsterTexts.Ids.Select(id => MonsterTexts.Of(id))))
                StringAssert.DoesNotMatch(@"(?i)\b(her|queen.s) star\b|star on (the|her|every)\b", text);
        }

        [Test]
        public void TheThreeAreNeverApart()
        {
            // The owner: Wren, Bramble and Ashe stay together in the story. In every act all three are there.
            foreach (var act in StoryTexts.Acts.Keys)
                foreach (string person in new[] { "Wren", "Bramble", "Ashe" }) StringAssert.IsMatch($@"\b{person}\b", StoryPlaces.Act(act), $"act {act}");
        }

        [Test]
        public void TheBrandOnHerCheekIsSeenOnTheFirstEvening()
        {
            StringAssert.Contains("a small flame in a ring of thorns", StoryTexts.Acts[1].opening);
            StringAssert.Contains("ring of thorns", PeoplePages.All.First(p => p.id == "wren").text);
            StringAssert.Contains("pressed a hot iron into her face", StoryTexts.Acts[1].opening);
            StringAssert.Contains("Twenty years old.", PeoplePages.All.First(p => p.id == "wren").text);
        }
    }
}
