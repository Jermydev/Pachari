using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>The people of the story who have a painted face.</summary>
    public enum StoryPerson { Wren, Bramble, Ashe, Ansel }

    /// <summary>
    /// Whose face stands beside a text of StoryTexts: the one of the four who speaks or asks in it. Whoever is only spoken of has no face
    /// there, and most texts have none. Nobody may be seen where the story has them gone: Wren from the end of act 4 until she comes back
    /// at the end of act 8, and Ansel after it, but for the few places where he speaks himself.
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
            ["quest.cooking.first-supper"] = Ansel,
            ["quest.act1.scout-hoods"] = Wren,
            // Act 2
            ["quest.act2.deep-veins"] = Ashe,
            ["quest.act2.palisade"] = Ashe,
            ["quest.act2.hot-meal"] = Ansel,
            // Act 3
            ["quest.act2.watch-bows"] = Bramble,
            ["quest.act2.road-kits"] = Ansel,
            ["quest.act2.reed-lurkers"] = Wren,
            ["quest.act3.ash-cloaks"] = Ansel,
            // Act 4
            ["quest.act3.tidal-boat"] = Ashe,
            ["quest.act3.deep-provisions"] = Wren,
            // Act 5
            ["quest.act3.reef-watch"] = Bramble,
            ["quest.act5.short-days"] = Ansel,
            // Act 6
            ["quest.act6.thorns"] = Ashe,
            ["quest.act6.black-line"] = Ashe,
            ["quest.act6.light-in-jars"] = Ansel,
            // Act 7
            ["quest.act7.ash-road"] = Ashe,
            ["quest.act7.fever"] = Ansel,
            ["quest.act7.last-camp"] = Bramble,
            // Act 9
            ["quest.act9.rift-watchers"] = Wren,
            ["quest.act3.summit-ropes"] = Ashe,
            // Act 10
            ["quest.act10.wells"] = Bramble,
            ["quest.act10.night-drakes"] = Bramble,
            // Act 11
            ["quest.act4.ridge-fires"] = Wren,
            ["quest.act4.cold-stars"] = Bramble,
            ["quest.act4.ward-bars"] = Ashe,
            // Act 12
            ["quest.act12.ruby-road"] = Bramble,
            ["quest.act4.hollow-throne"] = Ansel,
        };

        /// <summary>How an act begins, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Openings = new Dictionary<int, StoryPerson> { [2] = Wren, [9] = Wren };

        /// <summary>How an act ends, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Endings = new Dictionary<int, StoryPerson> { [3] = Ansel, [8] = Wren, [10] = Wren, [11] = Ansel, [12] = Ansel };

        public static StoryPerson? Of(string questId) => Find(Quests, questId);
        public static StoryPerson? OfOpening(int act) => Find(Openings, act);
        public static StoryPerson? OfEnding(int act) => Find(Endings, act);

        private static StoryPerson? Find<T>(IReadOnlyDictionary<T, StoryPerson> faces, T key) => faces.TryGetValue(key, out var person) ? person : null;
    }
}
