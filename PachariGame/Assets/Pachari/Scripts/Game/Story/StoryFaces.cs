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
        public static readonly IReadOnlyDictionary<int, StoryPerson> Openings = new Dictionary<int, StoryPerson> { [2] = Wren, [3] = Bramble, [4] = Bramble, [5] = Ashe, [6] = Wren, [7] = Ashe, [8] = Wren, [9] = Bramble, [10] = Bramble, [11] = Ashe, [12] = Ashe };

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

        /// <summary>At the beginning of act 5 Ashe's armor lies at the bottom of the bay, at that of act 12 it is still burst open (the end of the name of a portrait).</summary>
        public static string LookAtOpening(int act) => act == 5 ? "_plain" : act == 12 ? Heart : "";

        /// <summary>
        /// The pages in the middle of which somebody looks different all at once: the page (as AddStoryPage names it), who it is, how the
        /// paragraph begins with which it happens, and the picture from there on. Whoever has not read so far does not see it.
        /// </summary>
        public static readonly IReadOnlyList<(string page, string person, string from, string portrait)> Changes = new[]
        {
            ("At Least Now", "ashe", "Then there is a light under her hand.", "ashe" + Heart),
            ("start:12", "ashe", "Ashe takes off the old one.", "ashe" + NewArmor),
        };

        private const string InHerArmorAgain = "quest.act5.black-riders"; // at the ford she wears what Marla has made her

        /// <summary>How Ashe looks now, for the journal and for the town. An act counts when its end was read, and with it how the next one begins.</summary>
        public static string AsheNow(QuestJournal quests)
        {
            bool WasRead(int act) => quests.IsActFinished(act) && quests.ActNews != act;
            if (WasRead(HeartIsKnown)) return "ashe" + (quests.LastActWaits ? Heart : NewArmor); // she takes the old one off where the last act begins
            return WasRead(4) && !quests.IsActFinished(5) && !quests.HasComeTo(InHerArmorAgain) ? "ashe_plain" : "ashe";
        }
        public static StoryPerson? OfOpening(int act) => Find(Openings, act);
        public static StoryPerson? OfEnding(int act) => Find(Endings, act);

        private static StoryPerson? Find<T>(IReadOnlyDictionary<T, StoryPerson> faces, T key) => faces.TryGetValue(key, out var person) ? person : null;
    }
}
