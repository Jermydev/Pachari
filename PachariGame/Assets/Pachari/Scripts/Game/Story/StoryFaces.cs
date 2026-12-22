using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>The people of the story who have a painted face.</summary>
    public enum StoryPerson { Wren, Bramble, Ashe, Ansel }

    /// <summary>
    /// Whose face stands beside a text of StoryTexts: the one of the four who speaks in it. Whoever is only spoken of has no face there, and
    /// most texts have none. Ansel is not seen after act 8. Ashe has a second picture, with her helmet on, for the quests that are a fight;
    /// before the end of act 6 nobody has seen that helmet, so nobody is shown it.
    /// </summary>
    internal static class StoryFaces
    {
        private const StoryPerson Wren = StoryPerson.Wren, Bramble = StoryPerson.Bramble, Ashe = StoryPerson.Ashe, Ansel = StoryPerson.Ansel;

        public static readonly IReadOnlyDictionary<string, StoryPerson> Quests = new Dictionary<string, StoryPerson>
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = Ashe,
            ["quest.mining.first-vein"] = Wren,
            ["quest.fishing.cast-and-catch"] = Bramble,
            ["quest.act1.scout-hoods"] = Ansel,
            ["quest.act1.medics-shelf"] = Wren,
            ["quest.act1.three-ways"] = Wren,
            // Act 2
            ["quest.act2.clear-the-highway"] = Wren,
            ["quest.act2.palisade"] = Ashe,
            ["quest.act2.winter-coats"] = Wren,
            ["quest.act2.marsh-wings"] = Bramble,
            ["quest.act2.hot-meal"] = Ansel,
            ["quest.act2.dam-wolves"] = Ashe,
            // Act 3
            ["quest.act2.road-kits"] = Ansel,
            ["quest.act2.ridge-watch"] = Ashe,
            ["quest.act2.forge-armor"] = Bramble,
            ["quest.act2.reed-lurkers"] = Wren,
            // Act 4
            ["quest.act2.steel-and-silk"] = Ashe,
            ["quest.act3.deep-provisions"] = Ansel,
            // Act 5
            ["quest.act3.water-through-fire"] = Wren,
            ["quest.act3.reef-watch"] = Bramble,
            ["quest.act5.black-riders"] = Ashe,
            ["quest.act5.short-days"] = Ansel,
            // Act 6
            ["quest.act3.hollow-lanterns"] = Ansel,
            ["quest.act6.black-line"] = Ashe,
            ["quest.act6.light-in-jars"] = Wren,
            ["quest.act6.moonlit-herd"] = Wren,
            ["quest.act3.antler_saint"] = Ashe,
            // Act 7
            ["quest.act7.black-glass"] = Ashe,
            ["quest.act7.last-camp"] = Wren,
            ["quest.act7.gargoyles"] = Wren,
            ["quest.act3.winter_king"] = Ashe,
            // Act 8
            ["quest.act8.marching-supper"] = Ansel,
            ["quest.act8.blackguards"] = Ashe,
            ["quest.act8.light-for-the-lost"] = Wren,
            ["quest.act8.wraiths"] = Wren,
            // Act 10
            ["quest.act10.magus"] = Wren,
            ["quest.act10.wells"] = Wren,
            ["quest.act10.night-drakes"] = Bramble,
            // Act 11
            ["quest.act4.ridge-fires"] = Wren,
            ["quest.act11.weavers"] = Bramble,
            ["quest.act4.ward-cloth"] = Wren,
            ["quest.act4.cold-stars"] = Bramble,
            // Act 12
            ["quest.act12.tyrants"] = Ashe,
            ["quest.act12.ruby-road"] = Bramble,
            ["quest.act4.every-weapon"] = Ashe,
        };

        /// <summary>How an act begins, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Openings = new Dictionary<int, StoryPerson> { [2] = Wren, [3] = Bramble, [4] = Bramble, [5] = Ashe, [6] = Wren, [7] = Ashe, [8] = Wren, [9] = Bramble, [10] = Bramble, [11] = Ashe, [12] = Wren };

        /// <summary>How an act ends, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Endings = new Dictionary<int, StoryPerson> { [1] = Wren, [2] = Wren, [4] = Bramble, [5] = Ashe, [6] = Wren, [7] = Wren, [8] = Wren, [9] = Bramble, [10] = Ashe, [11] = Ashe, [12] = Wren };

        public static StoryPerson? Of(string questId) => Find(Quests, questId);
        private const int HelmetIsKnown = 7;
        /// <summary>Ashe wears her helmet only to fight: the quest asks for wins, by its enemy or in one of its parts.</summary>
        public static bool WearsHelmet(QuestDefinition quest) => Of(quest.Id) == Ashe && quest.ActNumber >= HelmetIsKnown
            && (!string.IsNullOrEmpty(quest.TargetEnemyId) || quest.Parts.Any(p => p.Kind == QuestPartKind.Defeat));

        /// <summary>After the end of this act Ashe has a crystal behind the hole in her armor: another picture, also on her page and at the fire.</summary>
        private const int HeartIsKnown = 11;
        public const string Heart = "_heart", Helmet = "_helmet";

        /// <summary>Which picture of the person on the card: "" for the usual one.</summary>
        public static string Look(QuestDefinition quest) => Of(quest.Id) != Ashe ? "" : quest.ActNumber > HeartIsKnown ? Heart : WearsHelmet(quest) ? Helmet : "";

        public static StoryPerson? OfOpening(int act) => Find(Openings, act);
        public static StoryPerson? OfEnding(int act) => Find(Endings, act);

        private static StoryPerson? Find<T>(IReadOnlyDictionary<T, StoryPerson> faces, T key) => faces.TryGetValue(key, out var person) ? person : null;
    }
}
