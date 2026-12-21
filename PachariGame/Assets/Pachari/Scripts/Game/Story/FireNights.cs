using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>One night at the fire (see <see cref="FireScenes"/>).</summary>
    public sealed class FireScene
    {
        public int Act { get; internal set; }
        public string AfterQuestId { get; internal set; }
        public string Title { get; internal set; }
        public string Text { get; internal set; }
        public IReadOnlyList<string> Portraits { get; internal set; }
        /// <summary>For the search.</summary>
        public string Id => $"fire.{Act}";
    }

    /// <summary>
    /// The nights at the fire: which have come, and which the player has seen. One that has come waits until it is opened. Nothing in the
    /// story waits for it.
    /// </summary>
    public sealed class FireNights
    {
        public const int MostPortraits = 3;

        private readonly QuestJournal quests;
        private readonly HashSet<int> seen = new(), known = new();

        /// <summary>A scene has just come: its quest was claimed this moment.</summary>
        public event Action<FireScene> Came;

        public IReadOnlyList<FireScene> All { get; }

        public FireNights(QuestJournal quests, IReadOnlyList<(int act, string afterQuestId, string title, string portraits, string text)> scenes = null)
        {
            this.quests = quests;
            All = (scenes ?? FireScenes.All).Select(s => new FireScene
            {
                Act = s.act, AfterQuestId = s.afterQuestId, Title = s.title, Text = s.text,
                Portraits = (s.portraits ?? "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0 && p != PeoplePages.NoPortrait).Take(MostPortraits).ToList(),
            }).ToList();
            Remember();
            quests.Changed += Look;
        }

        public bool HasCome(FireScene scene) => quests.HasHappened(scene.AfterQuestId);
        /// <summary>The first one that waits, in the order of the story; null for none.</summary>
        public FireScene Waiting => All.FirstOrDefault(s => !seen.Contains(s.Act) && HasCome(s));
        public FireScene Find(string id) => All.FirstOrDefault(s => s.Id == id);
        public void Saw(FireScene scene) => seen.Add(scene.Act);

        private void Remember()
        {
            known.Clear();
            known.UnionWith(All.Where(HasCome).Select(s => s.Act));
        }

        private void Look()
        {
            foreach (var scene in All)
                if (!known.Contains(scene.Act) && HasCome(scene))
                {
                    known.Add(scene.Act);
                    if (!seen.Contains(scene.Act)) Came?.Invoke(scene);
                }
        }

        // ---- Saving ----

        public void Save(SaveData data) => (data.fireSaved, data.fireSeen) = (true, seen.OrderBy(act => act).ToList());

        /// <summary>
        /// Needs the quests. In a save from before the nights at the fire, those that would have come already are in the journal and do not
        /// wait; returns how many.
        /// </summary>
        public int Restore(SaveData data)
        {
            seen.Clear();
            seen.UnionWith(data?.fireSeen ?? new List<int>());
            Remember();
            if (data == null || data.fireSaved) return 0;
            seen.UnionWith(known);
            return known.Count;
        }
    }
}
