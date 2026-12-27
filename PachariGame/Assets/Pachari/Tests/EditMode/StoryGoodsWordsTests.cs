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
        private const string Asking = @"\b(?:[Bb]ring|Sew|Brew|Send|Fill|Plant|Cook|(?:watch|He|She|Oakes|Bram|Idda) needs|(?:I|[Ww]e|[Tt]hey|[Yy]ou) need)\b(.*)";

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
            "the", "and", "for", "two", "watch", "scouts", "line", "long", "last", "living", "tea", "wind", "pot", "lamps", "road", "black", "sun", "many", "pendulum",
            "bramble", "idda", "tobin", "ysolde", "water", "first", "can", "field", "saws", "thorns", "eyes", "arrows", "four", "soup", "cauldron", "empty", "gold", "river", "stones", "thread", "rope", "iron", "marla", "thousand",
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
            Assert.Greater(asking, 25, "most quests for goods ask for some of them in words");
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
                Assert.IsTrue(Says(quest.Description, quest.Goal), $"{quest.Id}: {quest.Goal}");
        }

        [Test]
        public void EveryQuestSaysHowManyOfEachThingItWants()
        {
            // The owner: "I need 20 of this type of wood", so that everybody knows what is needed and what for.
            foreach (var quest in StoryQuests.Build())
                foreach (var part in quest.Parts.Where(p => p.Kind is QuestPartKind.Bring or QuestPartKind.Defeat))
                    Assert.IsTrue(Says(quest.Description, part.Count), $"{quest.Id}: {part.Count} {part.TargetId}");
            Assert.IsTrue(Says("A hundred and fifty of them, and fifteen hundred logs.", 150) && Says("fifteen hundred logs", 1500) && Says("Two thousand", 2000) && Says("1,000 of it", 1000));
            Assert.IsFalse(Says("twenty-five", 20) || Says("two hundred", 2000));
        }

        private static readonly string[] Ones = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" },
            Tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

        private static string InWords(int n) => n < 20 ? Ones[n] : n < 100 ? Tens[n / 10] + (n % 10 > 0 ? "-" + Ones[n % 10] : "")
            : n < 1000 ? (n < 200 ? "(?:a |one )?" : Ones[n / 100] + " ") + "hundred" + (n % 100 > 0 ? " and " + InWords(n % 100) : "")
            : n % 1000 == 0 ? (n == 1000 ? "(?:a |one )?" : InWords(n / 1000) + " ") + "thousand" : InWords(n / 100) + " hundred";

        // In words, as people talk, or in digits.
        private static bool Says(string text, int number) => Regex.IsMatch(text, $@"(?i)(?<![\w-])(?:{InWords(number)}|{number}|{number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)})(?![\w-])");
    }
}
