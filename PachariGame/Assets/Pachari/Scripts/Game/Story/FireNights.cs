using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>One page of the story beside the quests: a night at the fire, or a page about somebody (see <see cref="FireScenes"/>).</summary>
    public sealed class FireScene
    {
        public int Act { get; internal set; }
        /// <summary>The quest it comes with: the one it waits for, or the last one of its step or act. For a page after another page the one of that.</summary>
        public string AfterQuestId { get; internal set; }
        /// <summary>The page that it follows directly; null when it waits for something else.</summary>
        public FireScene AfterPage { get; internal set; }
        /// <summary>It belongs to the end of an act, or to the beginning, and is shown in one go with that.</summary>
        public bool IsAtEnd { get; internal set; }
        public bool IsAtBeginning { get; internal set; }
        public string Title { get; internal set; }
        public string Text { get; internal set; }
        /// <summary>Whom the page is about; empty for a night at the fire.</summary>
        public string About { get; internal set; }
        public IReadOnlyList<string> Portraits { get; internal set; }
        /// <summary>For the search and the save.</summary>
        public string Id { get; internal set; }

        public bool IsNight => About.Length == 0;
        public string Kind => IsNight ? "A night at the fire" : About == FireScenes.Last ? "The last page" : $"A page about {About}";
        /// <summary>Whether what it waits for has happened.</summary>
        internal Func<bool> Came { get; set; }
    }

    /// <summary>
    /// The pages beside the quests: which have come, and which the player has seen. They stand in one fixed order, the order in which they are
    /// told. One that has come waits until it is opened. Nothing in the story waits for it.
    /// </summary>
    public sealed class FireNights
    {
        public const int MostPortraits = 3;
        // How a page says when it comes (the second column of FireScenes).
        public const string Quest = "quest:", Step = "step:", After = "after:", End = "end:", Start = "start:";

        private const string FirstBeginning = "fire.start:1", Prologue = "fire.prologue";

        /// <summary>Pages that came at another moment once. The id is made of that moment, so they keep the one that the saves know.</summary>
        private static readonly Dictionary<string, string> FirstIds = new()
        {
            ["Lucky Twice"] = "fire.quest.act5.short-days", ["The Best Evening"] = "fire.quest.act6.moonlit-herd", ["The Only One Who Cried"] = "fire.quest.act8.wraiths",
            ["The Throne Hall"] = "fire.step:8.3", ["What Will You Do?"] = "fire.quest.act4.ward-bars",
        };

        private readonly QuestJournal quests;
        private readonly HashSet<string> seen = new(StringComparer.Ordinal), passed = new(StringComparer.Ordinal), known = new(StringComparer.Ordinal);

        /// <summary>A page has just come: what it waited for happened this moment.</summary>
        public event Action<FireScene> Came;

        /// <summary>In the order of the story, whatever the order of the table: an act can have none or several.</summary>
        public IReadOnlyList<FireScene> All { get; }

        public FireNights(QuestJournal quests, IReadOnlyList<(int act, string when, string about, string title, string portraits, string text)> scenes = null)
        {
            this.quests = quests;
            var pages = new List<(FireScene scene, double place)>();
            foreach (var (act, when, about, title, portraits, text) in scenes ?? FireScenes.All)
            {
                var scene = new FireScene
                {
                    Act = act, Title = title, Text = text, About = about ?? "",
                    Portraits = (portraits ?? "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0 && p != PeoplePages.NoPortrait).Take(MostPortraits).ToList(),
                };
                pages.Add((scene, Place(scene, when, pages)));
            }
            All = pages.OrderBy(p => p.place).Select(p => p.scene).ToList();
            NightCount = All.Count(s => s.IsNight);
            Remember();
            quests.Changed += Look;
        }

        // Reads when the page comes, and says where in the story that is: the number of the quest, and a little behind it.
        private double Place(FireScene scene, string when, IReadOnlyList<(FireScene scene, double place)> before)
        {
            var all = quests.Definitions.ToList();
            string rest = when.Substring(when.IndexOf(':') + 1);
            scene.Id = FirstIds.TryGetValue(scene.Title, out string first) ? first : "fire." + (when.StartsWith(Quest) ? rest : when);
            if (when.StartsWith(After))
            {
                // Its page stands above it in the table.
                var (parent, place) = before.First(p => p.scene.Title == rest);
                (scene.AfterPage, scene.AfterQuestId, scene.IsAtEnd, scene.IsAtBeginning, scene.Came) = (parent, parent.AfterQuestId, parent.IsAtEnd, parent.IsAtBeginning, parent.Came);
                return place + .01;
            }
            if (when.StartsWith(Start))
            {
                int number = int.Parse(rest);
                scene.IsAtBeginning = true;
                scene.Came = () => quests.IsActFinished(number - 1);
                return all.FindIndex(q => q.ActNumber == number) - .5;
            }
            var waitsFor = when.StartsWith(Step) ? OfStep(all, rest) : when.StartsWith(End) ? all.Where(q => q.ActNumber == int.Parse(rest) && q.IsActFinal).ToList() : all.Where(q => q.Id == rest).ToList();
            scene.IsAtEnd = when.StartsWith(End);
            scene.AfterQuestId = waitsFor.LastOrDefault()?.Id ?? rest;
            scene.Came = () => waitsFor.Count > 0 && waitsFor.All(q => quests.HasHappened(q.Id));
            return waitsFor.Select(q => all.IndexOf(q)).DefaultIfEmpty(all.Count).Max() + .1;
        }

        // "3.1" is the first step of act 3: the quests of the stop with which it begins.
        private static List<QuestDefinition> OfStep(IReadOnlyList<QuestDefinition> all, string step)
        {
            var parts = step.Split('.').Select(int.Parse).ToArray();
            int stop = all.First(q => q.ActNumber == parts[0]).Stop + parts[1] - 1;
            return all.Where(q => q.Stop == stop).ToList();
        }

        public bool HasCome(FireScene scene) => scene.Came();
        /// <summary>The first one that waits, in the order of the story; null for none. While an act has just ended its window comes first and brings these pages along.</summary>
        public FireScene Waiting => !StorySwitch.IsOn || quests.ActNews > 0 ? null : All.FirstOrDefault(s => !IsBehind(s) && HasCome(s));
        /// <summary>It does not come by itself any more: it was read, or the player of an older save was past it when the story was written anew.</summary>
        public bool IsBehind(FireScene scene) => seen.Contains(scene.Id) || passed.Contains(scene.Id);
        public FireScene Find(string id) => All.FirstOrDefault(s => s.Id == id);
        /// <summary>The page that follows directly on this one, in the same window; null for none.</summary>
        public FireScene Following(FireScene scene) => All.FirstOrDefault(s => s.AfterPage == scene);
        /// <summary>What was told before an act ended and has not been read: it comes before the end, or the story would run backwards.</summary>
        public IEnumerable<FireScene> UnreadBeforeEndOf(int act) => All.Where(s => s.Act <= act && !(s.IsAtEnd && s.Act == act) && !IsBehind(s) && HasCome(s)).ToList();
        public IEnumerable<FireScene> AtEndOf(int act) => All.Where(s => s.IsAtEnd && s.Act == act).ToList();
        public IEnumerable<FireScene> AtBeginningOf(int act) => All.Where(s => s.IsAtBeginning && s.Act == act).ToList();
        /// <summary>The player really read it, in its window or in the journal.</summary>
        public bool WasSeen(FireScene scene) => seen.Contains(scene.Id);
        public void Saw(FireScene scene)
        {
            if (!seen.Add(scene.Id)) return;
            passed.Remove(scene.Id);
            CountNights();
        }

        /// <summary>A new game: how the story begins is told once by itself, at the first look at the Quest Board.</summary>
        public bool BeginningWaits => StorySwitch.IsOn && !seen.Contains(FirstBeginning) && !quests.IsActFinished(1);
        public void SawBeginning() => seen.Add(FirstBeginning);
        /// <summary>A new game that has just been made: the prologue opens before everything else. Read or skipped, it does not come again.</summary>
        public bool PrologueWaits => !seen.Contains(Prologue) && BeginningWaits;
        public void SawPrologue() => seen.Add(Prologue);

        public int NightCount { get; }
        /// <summary>The achievement asks every second, so the nights are counted only when one was seen.</summary>
        public int NightsSeen { get; private set; }
        private void CountNights() => NightsSeen = All.Count(s => s.IsNight && seen.Contains(s.Id));

        private void Remember()
        {
            known.Clear();
            known.UnionWith(All.Where(HasCome).Select(s => s.Id));
        }

        private void Look()
        {
            foreach (var scene in All)
                if (!known.Contains(scene.Id) && HasCome(scene))
                {
                    known.Add(scene.Id);
                    if (StorySwitch.IsOn && !IsBehind(scene)) Came?.Invoke(scene);
                }
        }

        /// <summary>Developer tool, after the quests: the pages from before this act are in the journal and do not wait, those from here on were never read.</summary>
        internal void PutAtAct(int act)
        {
            if (act <= 1) { seen.Clear(); passed.Clear(); }
            else { SawPrologue(); SawBeginning(); }
            foreach (var scene in All)
                if (scene.Act >= act) { seen.Remove(scene.Id); passed.Remove(scene.Id); }
                else if (!seen.Contains(scene.Id)) passed.Add(scene.Id);
            Remember();
            CountNights();
        }

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.fireSeen = seen.OrderBy(id => id, StringComparer.Ordinal).ToList();
            data.firePassed = passed.OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Needs the quests. In a save from before the story was written anew, the pages that would have come already are in the journal and do
        /// not wait. They do not count as read. Returns whether there is something to read again for its player.
        /// </summary>
        public bool Restore(SaveData data)
        {
            seen.Clear();
            seen.UnionWith(data?.fireSeen ?? new List<string>());
            passed.Clear();
            passed.UnionWith(data?.firePassed ?? new List<string>());
            Remember();
            bool isOld = data != null && data.version < SaveData.NewStoryVersion;
            if (isOld)
            {
                passed.UnionWith(known.Where(id => !seen.Contains(id)));
                SawBeginning();
                SawPrologue();
                // The end of an act that was not read yet comes with its pages, for this player like for everybody.
                if (quests.ActNews > 0) foreach (var page in AtEndOf(quests.ActNews).Concat(AtBeginningOf(quests.ActNews + 1))) { seen.Remove(page.Id); passed.Remove(page.Id); }
            }
            CountNights();
            return isOld && quests.GetCompleted().Any();
        }
    }
}
