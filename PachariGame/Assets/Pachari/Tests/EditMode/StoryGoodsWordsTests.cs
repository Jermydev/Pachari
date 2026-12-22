using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Where a text of the story asks for goods ("Bring ...", "Sew ..."), it names nothing that the quest does not want. It need not name
    /// all of them: each has its own line on the card. Only the words after the asking are looked at, since the rest tells the story.
    /// </summary>
    public class StoryGoodsWordsTests
    {
        private const string Asking = @"\b(?:[Bb]ring|Sew|Brew|Send|Fill|Plant|Cook|(?:watch|He|She|Oakes|Bram|Idda) needs)\b(.*)";

        // What the texts call goods by, when it is no word of their name: the ids it can mean.
        private static readonly Dictionary<string, string> Means = new()
        {
            ["hides"] = "_leather$", ["coats"] = "_body$|_robe$", ["coat"] = "_body$", ["trousers"] = "_chaps$|_leggings$", ["wood"] = "_logs$", ["planks"] = "_logs$",
            ["staves"] = "_staff$", ["pies"] = "_pie$|handpie$|pasty$", ["supper"] = "_supper$|_platter$|_stew$", ["tools"] = "_tool_kit$", ["awls"] = "leatherworking_tool_kit$",
            ["fish"] = "_fillet$|^raw_", ["hot"] = "_supper$", ["stone"] = "^obsidian$", ["boots"] = "_boots$|_shoes$", ["reed"] = "^moonreed$",
        };

        // Words that are also part of the name of some item, but ask for nothing where the texts use them.
        private static readonly HashSet<string> NoGoods = new()
        {
            "the", "for", "two", "watch", "scouts", "line", "long", "last", "living", "tea", "wind", "pot", "lamps", "road", "black", "sun", "many", "pendulum",
            "bramble", "idda", "tobin", "ysolde", "water", "first", "can", "field", "saws", "thorns", "eyes", "arrows",
        };

        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private static IEnumerable<string> WordsOf(string text) => Regex.Matches(text.ToLowerInvariant(), "[a-z]+").Select(m => m.Value).Where(w => w.Length > 2);

        // "bars" is the bar of the name, "berries" its berry.
        private static IEnumerable<string> Forms(string word) => new[] { word, word + "s", Regex.Replace(word, "s$", ""), Regex.Replace(word, "ies$", "y") };

        private HashSet<string> WordsOfAllGoods() => database.AllItems.Where(i => i != null).SelectMany(i => WordsOf(i.DisplayName)).ToHashSet();

        /// <summary>The words in the asking part of a text that mean goods which are not among these.</summary>
        private List<string> WrongWords(string text, IReadOnlyList<string> itemIds, HashSet<string> allGoods)
        {
            var wanted = itemIds.SelectMany(id => WordsOf(database.FindItem(id).DisplayName)).ToHashSet();
            var wrong = new List<string>();
            foreach (string sentence in Regex.Split(text.Replace("“", "").Replace("”", ""), @"(?<=[.!?])\s+"))
                foreach (string word in WordsOf(Regex.Match(sentence, Asking).Groups[1].Value))
                {
                    bool right = Forms(word).Any(wanted.Contains) || Means.TryGetValue(word, out string ids) && itemIds.Any(id => Regex.IsMatch(id, ids));
                    if (!right && !NoGoods.Contains(word) && (Means.ContainsKey(word) || Forms(word).Any(allGoods.Contains))) wrong.Add(word);
                }
            return wrong;
        }

        [Test]
        public void NoTextAsksForGoodsThatItsQuestDoesNotWant()
        {
            var goods = WordsOfAllGoods();
            var wrong = new List<string>();
            int asking = 0;
            foreach (var quest in StoryQuests.Build())
            {
                var ids = quest.Parts.Where(p => p.Kind == QuestPartKind.Bring).Select(p => p.TargetId).ToList();
                if (ids.Count == 0) continue;
                if (Regex.IsMatch(quest.Description, Asking)) asking++;
                wrong.AddRange(WrongWords(quest.Description, ids, goods).Select(w => $"{quest.Id}: \"{w}\", but it wants {string.Join(", ", ids)}"));
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.Greater(asking, 35, "most quests for goods ask for some of them in words");
        }

        [Test]
        public void TheCheckFindsOtherGoods()
        {
            var goods = WordsOfAllGoods();
            List<string> Wrong(string text, params string[] ids) => WrongWords(text, ids, goods);
            CollectionAssert.AreEqual(new[] { "trout" }, Wrong("Bring pies and trout.", "forgefire_pie", "raw_eel"), "the fish of act 4 was changed once");
            CollectionAssert.AreEqual(new[] { "coats" }, Wrong("It is cold. Bring coats, and bear for the pot.", "bear_supper"));
            CollectionAssert.AreEqual(new[] { "chamomile" }, Wrong("Brew potions, and bring chamomile.", "small_health_potion"));
            Assert.IsEmpty(Wrong("The trout smells. Bring hides and boots.", "cow_leather", "stormweave_cloth_shoes"), "only what is asked for counts");
        }

        [Test]
        public void ANumberInTheAskingIsTheNumberTheQuestWants()
        {
            foreach (var quest in StoryQuests.Build().Where(q => q.Parts.Any(p => p.Kind == QuestPartKind.Bring)))
                foreach (string sentence in Regex.Split(quest.Description.Replace("“", "").Replace("”", ""), @"(?<=[.!?])\s+"))
                    foreach (Match number in Regex.Matches(Regex.Match(sentence, Asking).Groups[1].Value, @"\d+"))
                        Assert.IsTrue(quest.Parts.Any(p => p.Count == int.Parse(number.Value)), $"{quest.Id}: {number.Value}");
        }

        [Test]
        public void EveryFightAndEveryJobSaysItsNumber()
        {
            foreach (var quest in StoryQuests.Build().Where(q => q.Parts.Count == 0 && q.Goal > 1))
                StringAssert.IsMatch(quest.Goal == 3 ? "three times" : $@"\b{quest.Goal}\b", quest.Description, quest.Id);
        }
    }
}
