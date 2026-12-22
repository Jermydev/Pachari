using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>Somebody whom the player meets in a building of the town, with the quests they have now.</summary>
    public sealed class TownPerson
    {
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

        // The id of the page about them (PeoplePages), the building, and the acts in which they are at home. In act 8 most of the town walks to the castle;
        // at the end of act 10 the queen has fetched them all, and they are back when the story is over.
        private static readonly (string person, string building, int[] acts)[] Homes =
        {
            ("tobin", "inn", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("marla", "blacksmith", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("ysolde", "apothecary", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("hale", "watchtower", new[] { 1, 2, 3, 4, 5, After }),
            ("bram", "market", new[] { 1, 2, 3, 4, 5, 6, 7, 9, 10, After }),
            ("idda", "market", new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }),
            ("pell", "library", new[] { 10, After }),
            ("perrin", "bakery", new[] { After }),
        };

        /// <summary>
        /// MARKED PLACE for the writer: what somebody says when they have no quest, by the id of their page and from which act on. Empty until the lines are
        /// written; until then the first sentence of the newest page about them stands there.
        /// </summary>
        public static readonly IReadOnlyList<(string person, int fromAct, string line)> Lines = Array.Empty<(string, int, string)>();

        /// <summary>Everybody in this building, those with a quest first.</summary>
        public static IReadOnlyList<TownPerson> At(string building, QuestJournal quests)
        {
            if (quests == null) return Array.Empty<TownPerson>();
            int act = quests.IsActFinished(After - 1) ? After : quests.CurrentActNumber;
            var here = quests.At(building).ToList();
            var people = here.Where(q => q.Giver.Length > 0).GroupBy(q => q.Giver).Select(g => Person(g.Key, IdOf(g.Key), g.ToList(), quests, act)).ToList();
            foreach (var (id, home, acts) in Homes)
                if (home == building && acts.Contains(act) && NameOf(id) is { } name && people.All(p => p.Name != name)) people.Add(Person(name, id, Array.Empty<QuestDefinition>(), quests, act));
            return people.OrderByDescending(p => p.Mark).ToList();
        }

        private static TownPerson Person(string name, string id, IReadOnlyList<QuestDefinition> quests, QuestJournal journal, int act)
        {
            var page = PagesOf(id).LastOrDefault(p => p.afterAct <= 0 || journal.IsActFinished(p.afterAct));
            var line = Lines.LastOrDefault(l => l.person == id && l.fromAct <= act).line;
            return new TownPerson
            {
                Name = name, Portrait = page.portrait ?? PeoplePages.NoPortrait, Quests = quests, Mark = quests.Select(journal.MarkOf).DefaultIfEmpty(QuestMark.None).Max(),
                Line = line, About = page.text ?? "",
            };
        }

        private static IEnumerable<(string id, string name, string portrait, int afterAct, string text)> PagesOf(string id) => PeoplePages.All.Where(p => p.id == id);
        private static string NameOf(string id) => PagesOf(id).FirstOrDefault().name;
        // The brother of Tobin Reed is Perrin on his page and Perrin Reed on a quest.
        private static string IdOf(string giver) => PeoplePages.All.FirstOrDefault(p => p.name == giver || giver.StartsWith(p.name + " ")).id;
    }
}
