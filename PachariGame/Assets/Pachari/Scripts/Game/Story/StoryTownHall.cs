using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>The Town Hall in the story, beside its quest in StoryTexts: what the list of Tobin asks for, and one line for the act after which each later level opens (see TownConditions).</summary>
    public static class StoryTownHall
    {
        /// <summary>By act: told when the level opens, not when it is built, for whoever says it may be gone by then.</summary>
        public static readonly IReadOnlyDictionary<int, string> WhenALevelOpens = new Dictionary<int, string>
        {
            [3] = "“The hall needs a bigger cellar,” says Tobin. “For turnips.” Something coughs under the floor. “They’re damp,” he says.",
            [5] = "“Twelve people were in there last night, all talking at once,” says Idda. “They decided to meet again.”",
            [7] = "“There’s a meeting in the hall tonight,” says Marla. “Everybody’s bringing boots and a blanket.”",
            [10] = "Bramble has pulled out all the chairs in the hall again. “They’ll want to sit down,” he says. “When they’re back.”",
        };

        /// <summary>The level of the Town Hall that opens with the end of this act, or 0.</summary>
        public static int LevelAfter(int act)
        {
            for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                if (TownConditions.For(TownConditions.Hall, level).Any(c => c.Kind == TownConditionKind.Act && c.Count == act)) return level;
            return 0;
        }

        /// <summary>What the first level costs, as somebody would write it: "Forty pine logs, thirty hazel sticks and four hundred gold." Always what it really costs.</summary>
        internal static string List()
        {
            var needs = TownNeeds.For(TownConditions.Hall, 1).OrderBy(n => n.IsGold).Select(n => $"{InWords(n.Count)} {(n.IsGold ? "gold" : n.ItemId.Replace('_', ' '))}").ToList();
            string list = needs.Count < 2 ? string.Concat(needs) : $"{string.Join(", ", needs.Take(needs.Count - 1))} and {needs[^1]}";
            return list.Length == 0 ? "" : char.ToUpperInvariant(list[0]) + list.Substring(1) + ".";
        }

        private static readonly string[] Small = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
        private static readonly string[] Tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

        // Up to a hundred and round hundreds and thousands in words, everything else in figures.
        internal static string InWords(long number)
        {
            if (number is >= 0 and < 20) return Small[number];
            if (number is >= 20 and < 100) return Tens[number / 10] + (number % 10 > 0 ? "-" + Small[number % 10] : "");
            if (number % 1000 == 0 && number / 1000 is > 0 and < 20) return Small[number / 1000] + " thousand";
            if (number % 100 == 0 && number / 100 is > 0 and < 10) return Small[number / 100] + " hundred";
            return number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
