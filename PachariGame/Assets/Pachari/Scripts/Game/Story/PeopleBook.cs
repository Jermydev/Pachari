using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>A person in the journal, with the paragraphs that are open now. Name and portrait are those of the newest one.</summary>
    public sealed class PersonPage
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>The first one; a page about two people has another (see Portraits).</summary>
        public string Portrait { get; internal set; }
        public IReadOnlyList<string> Portraits { get; internal set; } = Array.Empty<string>();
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
        private readonly List<string[]> pieces; // of each person, all of the table

        public PeopleBook(QuestJournal quests, IReadOnlyList<(string id, string name, string portrait, int afterAct, string text)> pages = null, string playerName = null)
        {
            (this.quests, this.playerName) = (quests, playerName);
            this.pages = pages ?? PeoplePages.All;
            pieces = this.pages.GroupBy(p => p.id).Select(g => g.Select(p => ReadId(p.id, p.afterAct)).ToArray()).ToList();
        }

        // By act and not by place in the list, so that a paragraph put in later does not make the others new again.
        private static string ReadId(string person, int act) => $"{person}.{act}";

        // What an act tells about somebody waits until its end was read, or the journal would give it away.
        private bool IsOpen(string person, int afterAct) => afterAct > 0 ? quests.IsActFinished(afterAct) && quests.ActNews != afterAct : IsMet(person);

        // Ashe changes her armor in the middle of an act, and her picture with it.
        private string PortraitOf(string person, string ofPage) => person == "ashe" && ReferenceEquals(pages, PeoplePages.All) ? StoryFaces.AsheNow(quests) : ofPage;

        // ---- Met one by one ----

        // By what name somebody turns up in the texts. Who is not here is met with the first page about them. The town is there from the first evening.
        private static readonly Dictionary<string, string> Names = new()
        {
            ["wren"] = "Wren", ["bramble"] = "Bramble", ["ashe"] = "Ashe", ["town"] = "Pachari", ["tobin"] = "Tobin", ["marla"] = "Marla", ["bram"] = "Oakes",
            ["idda"] = "Idda", ["ysolde"] = "Ysolde", ["hale"] = "Hale", ["ansel"] = "Ansel",
        };
        private readonly HashSet<string> met = new(StringComparer.Ordinal);

        /// <summary>The player has read how the story begins. Before that nobody was met.</summary>
        internal Func<bool> HasBegun = () => true;

        /// <summary>The player has seen their name: in a quest that is open or done, in the beginning of an act, or on a visit in the town.</summary>
        public bool IsMet(string person)
        {
            if (met.Contains(person) || !Names.TryGetValue(person, out string name)) return true;
            if (!HasBegun()) return false;
            bool Named(string text) => Regex.IsMatch(text ?? "", $@"\b{name}\b");
            bool seen = quests.Definitions.Any(q => (quests.IsUnlocked(q) || quests.HasHappened(q.Id)) && (Named(q.ToldDescription) || Named(q.Title) || Named(q.ToldGiver))
                || (q.ActNumber == 1 || quests.IsActFinished(q.ActNumber - 1)) && Named(q.ToldOpening))
                || pages.Any(p => p.id == person && p.afterAct > 0 && quests.IsActFinished(p.afterAct));
            if (seen) met.Add(person);
            return seen;
        }

        /// <summary>The player stands in front of them, in a building of the town.</summary>
        public void Meet(string person) { if (Names.ContainsKey(person ?? "")) met.Add(person); }

        /// <summary>Everyone the player has met, in the order of the table. What an act tells about somebody comes with its end, their first page when they are met.</summary>
        public IReadOnlyList<PersonPage> Met => pages.Where(p => IsOpen(p.id, p.afterAct)).GroupBy(p => p.id).Select(p => new PersonPage
        {
            Id = p.Key, Name = StoryName.Put(p.Last().name, playerName), Portrait = PortraitOf(p.Key, p.Last().portrait).Split(',')[0], Portraits = PortraitOf(p.Key, p.Last().portrait).Split(','), Texts = p.Select(row => row.text).ToList(), ReadIds = p.Select(row => ReadId(row.id, row.afterAct)).ToList(),
        }).ToList();

        public bool HasNews(PersonPage person) => !person.ReadIds.All(read.Contains);
        public bool HasAnyNews => StorySwitch.IsOn && pages.Any(p => IsOpen(p.id, p.afterAct) && !read.Contains(ReadId(p.id, p.afterAct)));
        public void Read(PersonPage person)
        {
            read.UnionWith(person.ReadIds);
            CountRead();
        }

        /// <summary>How many different people the table has. Each is met in the end: the pieces open with the acts of the story.</summary>
        public int PeopleCount => pieces.Count;
        /// <summary>The people of whom the player has read every piece of the table. The achievement asks every second, so it is counted only when something was read.</summary>
        public int FullyReadCount { get; private set; }
        private void CountRead() => FullyReadCount = pieces.Count(p => p.All(read.Contains));

        /// <summary>Developer tool, after the quests: whoever the story has not come to is a stranger again, and what is closed now was never read.</summary>
        internal void PutAtAct(int act)
        {
            met.Clear();
            if (act <= 1) read.Clear();
            read.IntersectWith(Met.SelectMany(p => p.ReadIds).ToList());
            CountRead();
        }

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.peopleRead = read.OrderBy(id => id, StringComparer.Ordinal).ToList();
            data.peopleMet = met.OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        public void Restore(SaveData data)
        {
            read.Clear();
            met.Clear();
            // Everybody was in the journal from the first day once, and whoever was there stays.
            met.UnionWith(data != null && data.version < SaveData.NewStoryVersion ? Names.Keys : data?.peopleMet ?? new List<string>());
            // The pages about the people were written anew with the story: in a save from before that nobody has read them yet.
            if (data != null && data.version >= SaveData.NewStoryVersion) read.UnionWith(data.peopleRead ?? new List<string>());
            CountRead();
        }
    }
}
