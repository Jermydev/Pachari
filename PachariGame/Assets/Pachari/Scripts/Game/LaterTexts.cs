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
            ("forgefire_pie", 4, "Baked for the boats. Wren wrote a name on every one, so that nobody went to sea hungry."),
            ("lavender", 6, "It did not heal the stag. It slept a little better."),
            ("old_coin", 9, "A coin of the young king. He only wanted to sleep. On the back somebody has scratched one word: Stay."),
            ("moonpetal_roast", 8, "The first supper after he had gone. Tobin made far too much."),
            ("blackguard", 8, "Two of them wanted to go home. In the morning their boots stood on the wall, very well polished."),
            ("eclipse_queen", 8, "He lit the lamps, and he asked everybody. You are warm enough. Somebody told him so in the end."),
            ("miners_handpie", 8, "Wren holds the record: nine in one shift."),
            ("basilisk_supper", 11, "The goblins put thirty plates in front of something with nine heads. It had only one word to say: More."),
            ("dawnfruit", 12, "It ripened in the first summer without her. Wren gives one to everybody who knocks."),
            ("sealkeepers_lantern", 12, "It hangs on the old tree again. Every evening somebody else lights it. There is no list for that."),
            ("hollow_sovereign", 12, "She lies beside her father. They still sing about the queen who held the ladle, and about the other one, too."),
            ("weekend_giant", 12, "He is a hill, and he wants to sleep. He snores better since nobody builds anything."),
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
