using System.Collections.Generic;
using System.Linq;
using Pachari.Localization;

namespace Pachari.Game
{
    /// <summary>
    /// A few things that read differently once an act is finished, because before it they would give the story away or say
    /// nothing yet. This is the only list of them: an item, a monster, a raid boss or somebody who talks, the act, the second text.
    /// </summary>
    public static class LaterTexts
    {
        public const string Garrick = "garrick", Peddler = "peddler";

        public static readonly IReadOnlyList<(string id, int act, string text)> All = new[]
        {
            ("forgefire_pie", 4, "Baked for the boats. All five came back, and three people shared the last one."),
            ("lavender", 6, "It did not heal the stag. It slept a little better."),
            ("old_coin", 8, "A worn coin of the old king, with a young head on it. You can still read three letters: ANS."),
            ("moonpetal_roast", 8, "The first supper after he had gone. Tobin made far too much."),
            ("blackguard", 8, "They took an oath to keep one man out. You are not that man. You brought him along."),
            ("eclipse_queen", 8, "The sun is broken, and she is herself again. She remembers everything. That is the hard part."),
            ("miners_handpie", 8, "Wren holds the record: nine in one shift."),
            ("basilisk_supper", 11, "Pell offered it to something with many heads. It asked for seconds."),
            ("dawnfruit", 12, "The first new fruit since the sky came back."),
            ("sealkeepers_lantern", 12, "It was never lit by the one who carried it. Now it goes out whenever you want to see the stars."),
            ("hollow_sovereign", 12, "There was an old man under the crowns, in a coat that was too big. The chair is empty now."),
            ("weekend_giant", 12, "He is a hill, and he wants to sleep. He snores better since the sky is free."),
            (Garrick, 6, "My grandfather had a flute. He was a terrible shot. Pick one, there is no hurry."),
            (Peddler, 8, "“You never asked,” he says. “I would have charged you.” His wares are different every time, and some are rare."),
        };

        /// <summary>The second text when its act is finished, else the first one.</summary>
        public static string Or(string id, string first, QuestJournal quests)
        {
            if (quests == null) return first;
            var later = All.FirstOrDefault(t => t.id == id);
            return later.id != null && quests.IsActFinished(later.act) ? PachariLocalization.Get($"later.{id}", later.text) : first;
        }
    }
}
