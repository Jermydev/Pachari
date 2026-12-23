using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>The people of the story who have a painted face.</summary>
    public enum StoryPerson { Wren, Bramble, Ashe, Ansel }

    /// <summary>
    /// Whose face stands beside a text of StoryTexts. A quest has the face of the one who asks for it, on the board and in the journal. The beginning
    /// and the end of an act have one of the four who speaks in it. Ansel is not seen after act 8. Ashe has a second picture, with her helmet on, for
    /// the quests that are a fight; before the end of act 6 nobody has seen that helmet, so nobody is shown it.
    /// </summary>
    internal static class StoryFaces
    {
        private const StoryPerson Wren = StoryPerson.Wren, Bramble = StoryPerson.Bramble, Ashe = StoryPerson.Ashe, Ansel = StoryPerson.Ansel;

        /// <summary>How an act begins, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Openings = new Dictionary<int, StoryPerson> { [2] = Wren, [3] = Bramble, [4] = Bramble, [5] = Ashe, [6] = Wren, [7] = Ashe, [8] = Wren, [9] = Bramble, [10] = Bramble, [11] = Ashe, [12] = Wren };

        /// <summary>How an act ends, by its number.</summary>
        public static readonly IReadOnlyDictionary<int, StoryPerson> Endings = new Dictionary<int, StoryPerson> { [1] = Wren, [2] = Wren, [4] = Bramble, [5] = Ashe, [6] = Wren, [7] = Wren, [8] = Wren, [9] = Bramble, [10] = Ashe, [11] = Ashe, [12] = Wren };

        private const int HelmetIsKnown = 7;
        /// <summary>After the end of this act Ashe has a crystal behind the hole in her armor: another picture, also on her page and at the fire. Marla’s last armor, from act 12 on, leaves the crystal open.</summary>
        private const int HeartIsKnown = 11;
        public const string Heart = "_heart", Helmet = "_helmet", NewArmor = "_new";

        /// <summary>Ashe wears her helmet only to fight: the quest asks for wins, by its enemy or in one of its parts.</summary>
        public static bool WearsHelmet(QuestDefinition quest) => TownPeople.IdOf(quest.Giver) == "ashe" && quest.ActNumber is >= HelmetIsKnown and <= HeartIsKnown
            && (!string.IsNullOrEmpty(quest.TargetEnemyId) || quest.Parts.Any(p => p.Kind == QuestPartKind.Defeat));

        /// <summary>The picture of whoever asks for the quest, as they look in that act (the end of the name of a portrait); empty for somebody without one.</summary>
        public static string OfQuest(QuestDefinition quest)
        {
            if (quest.Giver is "Hild" or "Joren") return quest.Giver.ToLowerInvariant(); // they share one page
            string id = TownPeople.IdOf(quest.Giver);
            var pages = PeoplePages.All.Where(p => p.id == id).ToList();
            string portrait = pages.LastOrDefault(p => p.afterAct < quest.ActNumber).portrait ?? pages.FirstOrDefault().portrait;
            if (portrait == "ashe_plain") portrait = "ashe"; // by the time she asks for something again, Marla has made her new armor
            if (portrait == "ashe" + Heart && quest.ActNumber > HeartIsKnown) portrait = "ashe" + NewArmor; // Marla unwraps it at the beginning of act 12
            return portrait is null or PeoplePages.NoPortrait ? "" : WearsHelmet(quest) ? portrait + Helmet : portrait;
        }

        /// <summary>At the beginning of act 5 Ashe's armor lies at the bottom of the bay (the end of the name of a portrait).</summary>
        public static string LookAtOpening(int act) => act == 5 ? "_plain" : "";
        public static StoryPerson? OfOpening(int act) => Find(Openings, act);
        public static StoryPerson? OfEnding(int act) => Find(Endings, act);

        private static StoryPerson? Find<T>(IReadOnlyDictionary<T, StoryPerson> faces, T key) => faces.TryGetValue(key, out var person) ? person : null;
    }
}
