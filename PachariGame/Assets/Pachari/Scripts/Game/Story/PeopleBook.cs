using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>A person in the journal, with the paragraphs that are open now. Name and portrait are those of the newest one.</summary>
    public sealed class PersonPage
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Portrait { get; internal set; }
        public IReadOnlyList<string> Texts { get; internal set; }
        internal IReadOnlyList<string> ReadIds { get; set; }

        /// <summary>For the frame of someone without a picture.</summary>
        public string FirstLetter => StringInfo.GetNextTextElement(Name).ToUpperInvariant();
    }

    /// <summary>The people of the story as the journal shows them (see <see cref="PeoplePages"/>), and which of their paragraphs were read.</summary>
    public sealed class PeopleBook
    {
        private readonly QuestJournal quests;
        private readonly string playerName;
        private readonly IReadOnlyList<(string id, string name, string portrait, int afterAct, string text)> pages;
        private readonly HashSet<string> read = new(StringComparer.Ordinal);

        public PeopleBook(QuestJournal quests, IReadOnlyList<(string id, string name, string portrait, int afterAct, string text)> pages = null, string playerName = null)
        {
            (this.quests, this.playerName) = (quests, playerName);
            this.pages = pages ?? PeoplePages.All;
        }

        // By act and not by place in the list, so that a paragraph put in later does not make the others new again.
        private static string ReadId(string person, int act) => $"{person}.{act}";

        private bool IsOpen(int afterAct) => afterAct <= 0 || quests.IsActFinished(afterAct);

        /// <summary>Everyone the player has met, in the order of the table.</summary>
        public IReadOnlyList<PersonPage> Met => pages.Where(p => IsOpen(p.afterAct)).GroupBy(p => p.id).Select(p => new PersonPage
        {
            Id = p.Key, Name = StoryName.Put(p.Last().name, playerName), Portrait = p.Last().portrait, Texts = p.Select(row => row.text).ToList(), ReadIds = p.Select(row => ReadId(row.id, row.afterAct)).ToList(),
        }).ToList();

        public bool HasNews(PersonPage person) => !person.ReadIds.All(read.Contains);
        public bool HasAnyNews => pages.Any(p => IsOpen(p.afterAct) && !read.Contains(ReadId(p.id, p.afterAct)));
        public void Read(PersonPage person) => read.UnionWith(person.ReadIds);

        /// <summary>How many different people the table has. Each is met in the end: the pieces open with the acts of the story.</summary>
        public int PeopleCount => pages.Select(p => p.id).Distinct().Count();
        /// <summary>The people of whom the player has read every piece of the table.</summary>
        public int FullyReadCount => pages.GroupBy(p => p.id).Count(g => g.All(p => read.Contains(ReadId(p.id, p.afterAct))));

        // ---- Saving ----

        public void Save(SaveData data) => data.peopleRead = read.OrderBy(id => id, StringComparer.Ordinal).ToList();

        public void Restore(SaveData data)
        {
            read.Clear();
            read.UnionWith(data?.peopleRead ?? new List<string>());
        }
    }
}
