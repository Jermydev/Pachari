using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>Somebody whom the player meets in a building of the town, with the quests they have now.</summary>
    public sealed class TownPerson
    {
        /// <summary>The id of their page in the journal; null for somebody without one.</summary>
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>As on their page in the journal; PeoplePages.NoPortrait for a frame with the first letter.</summary>
        public string Portrait { get; internal set; }
        /// <summary>What they say, when that is written (see TownPeople.Lines); else null.</summary>
        public string Line { get; internal set; }
        /// <summary>The newest page about them, for the time until then.</summary>
        public string About { get; internal set; }
        public IReadOnlyList<QuestDefinition> Quests { get; internal set; }
        public QuestMark Mark { get; internal set; }
    }

    /// <summary>
    /// Who is in which building of the town, and in which acts. Whoever has a quest there is always there; the table is for the days without one.
    /// </summary>
    public static class TownPeople
    {
        /// <summary>The act of a player whose story is over.</summary>
        private const int After = 13;

        // The id of the page about them (PeoplePages), the building, and the acts in which they are at home. In act 4 two of them are at the bay to help, in act 8
        // most of the town walks to the castle; at the end of act 10 the queen has fetched them all, and they are back when the story is over.
        private static readonly (string person, string building, int[] acts)[] Homes =
        {
            ("tobin", "inn", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("marla", "blacksmith", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("ysolde", "apothecary", new[] { 1, 2, 3, 5, 6, 7, 9, 10, After }),
            ("hale", "watchtower", new[] { 1, 2, 3, 4, 5, After }),
            ("bram", "market", new[] { 1, 2, 3, 5, 6, 7, 9, 10, After }),
            ("idda", "market", new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }),
            ("pell", "library", new[] { 10, After }),
            ("perrin", "bakery", new[] { After }),
        };

        // In these steps of an act they are somewhere else, as the quests say it: Oakes lays the road over the pass and builds ladders in the tower, Idda keeps your
        // fire burning, Tobin walks to his brother, and Pell is in the desert, but for the step in which he comes home with you to look for the temple.
        private static readonly (string person, int act, int from, int to)[] Away =
            { ("bram", 7, 3, 4), ("bram", 9, 3, 4), ("idda", 9, 3, 4), ("tobin", 10, 1, 1), ("pell", 10, 1, 2), ("pell", 10, 4, 4) };

        /// <summary>At home, also without a quest. Whoever asks you for something outside the town now is out there.</summary>
        private static bool IsAtHome(string person, string building, QuestJournal quests)
        {
            int act = ActOf(quests), step = quests.CurrentStop - (quests.Definitions.FirstOrDefault(q => q.ActNumber == act)?.Stop ?? 0) + 1;
            return Homes.Any(h => h.person == person && h.building == building && h.acts.Contains(act))
                && !Away.Any(a => a.person == person && a.act == act && step >= a.from && step <= a.to)
                && !quests.At(StoryGivers.Fire).Any(q => IdOf(q.Giver) == person);
        }

        private static int ActOf(QuestJournal quests) => quests.IsActFinished(After - 1) ? After : quests.CurrentActNumber;

        /// <summary>Whoever gave this quest is in their building now.</summary>
        public static bool IsThere(QuestDefinition quest, QuestJournal quests) =>
            quest?.Building is { } building && (quests.At(building.Id).Any(q => q.Giver == quest.Giver) || IsAtHome(IdOf(quest.Giver), building.Id, quests));

        /// <summary>
        /// What stands below somebody's name in their building: their page, from which act on, and one sentence of their pages, word for word. It never comes
        /// before the page that it is from.
        /// </summary>
        public static readonly IReadOnlyList<(string person, int fromAct, string line)> Lines = new[]
        {
            ("tobin", 1, "He never forgets a birthday."),
            ("tobin", 2, "In the hungry winter he was nineteen and stood in line at the castle for soup."),
            ("tobin", 6, "The pot is washed when the last one is back."),
            ("tobin", 8, "“What do you write after ten years?” he asked."),
            ("tobin", 10, "The pot is washed when the last one is back."),
            ("tobin", After, "But every evening he fills one bowl too many."),
            ("marla", 1, "In the evening she counts her hammers."),
            ("marla", 4, "If she says something is too thin, make it again."),
            ("marla", After, "“Farther back,” says Marla. “You’re holding it too far forward.”"),
            ("bram", 1, "He asks every tree if it minds, and waits for the answer."),
            ("bram", 5, "His father went north eight years ago to build a tower."),
            ("bram", 10, "Oakes hasn’t touched any wood since then."),
            ("bram", After, "He builds bridges now, real ones, over real rivers."),
            ("idda", 1, "She’s eighty-two and nearly blind, and she knows everybody by their steps."),
            ("idda", 3, "“Then I went blind,” says Idda. She threads a needle while she says it, on the first try."),
            ("idda", 6, "She hums while she weaves."),
            ("idda", 8, "“Bad work,” she said, a little hoarse, as always. “No heart in it.”"),
            ("ysolde", 1, "She asks how you are and really wants to know."),
            ("ysolde", 5, "She keeps an empty bottle on her shelf and never fills it."),
            ("ysolde", After, "The empty bottle is on the windowsill, with a flower in it."),
            ("hale", 1, "She calls every one of her mules Captain, so that for once an officer does what she says."),
            ("hale", 2, "“It’s for the mules,” says Hale, if anybody asks. “They like music.”"),
            ("hale", 3, "“You learn to be quiet on a wall,” says Hale, much too loudly."),
            ("hale", After, "She’s been to every post in the north, two hundred and eleven of them."),
            ("pell", 10, "He’s trying to have an opinion. So far he’s against stairs."),
            ("pell", After, "He has the library, and he teaches anybody who asks how to read."),
            ("perrin", After, "There’s a street between them, and you can hear them arguing anyway."),
        };

        /// <summary>Everybody in this building, those with a quest first.</summary>
        public static IReadOnlyList<TownPerson> At(string building, QuestJournal quests)
        {
            if (quests == null || !StorySwitch.IsOn) return Array.Empty<TownPerson>();
            int act = ActOf(quests);
            var here = quests.At(building).ToList();
            var people = here.Where(q => q.Giver.Length > 0).GroupBy(q => q.Giver).Select(g => Person(g.Key, IdOf(g.Key), g.ToList(), quests, act)).ToList();
            foreach (var (id, home, _) in Homes)
                if (home == building && IsAtHome(id, building, quests) && NameOf(id) is { } name && people.All(p => p.Name != name)) people.Add(Person(name, id, Array.Empty<QuestDefinition>(), quests, act));
            return people.OrderByDescending(p => p.Mark).ToList();
        }

        private static TownPerson Person(string name, string id, IReadOnlyList<QuestDefinition> quests, QuestJournal journal, int act)
        {
            var page = PagesOf(id).LastOrDefault(p => p.afterAct <= 0 || journal.IsActFinished(p.afterAct));
            var line = Lines.LastOrDefault(l => l.person == id && l.fromAct <= act).line;
            return new TownPerson
            {
                Id = id, Name = name, Portrait = id == "ashe" ? StoryFaces.AsheNow(journal) : page.portrait ?? PeoplePages.NoPortrait, Quests = quests, Mark = quests.Select(journal.MarkOf).DefaultIfEmpty(QuestMark.None).Max(),
                Line = line, About = page.text ?? "",
            };
        }

        private static IEnumerable<(string id, string name, string portrait, int afterAct, string text)> PagesOf(string id) => PeoplePages.All.Where(p => p.id == id);
        private static string NameOf(string id) => PagesOf(id).FirstOrDefault().name;
        // The brother of Tobin Reed is Perrin on his page and Perrin Reed on a quest.
        internal static string IdOf(string giver) => string.IsNullOrEmpty(giver) ? null : PeoplePages.All.FirstOrDefault(p => p.name == giver || giver.StartsWith(p.name + " ")).id;
    }
}
