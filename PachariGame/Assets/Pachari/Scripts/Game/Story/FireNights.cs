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
        /// <summary>For the search and the save. An act can have more than one scene, a quest only one.</summary>
        public string Id => "fire." + AfterQuestId;
    }

    /// <summary>
    /// The nights at the fire: which have come, and which the player has seen. One that has come waits until it is opened. Nothing in the
    /// story waits for it.
    /// </summary>
    public sealed class FireNights
    {
        public const int MostPortraits = 3;

        private readonly QuestJournal quests;
        private readonly HashSet<string> seen = new(StringComparer.Ordinal), known = new(StringComparer.Ordinal);

        /// <summary>A scene has just come: its quest was claimed this moment.</summary>
        public event Action<FireScene> Came;

        /// <summary>In the order of the story, whatever the order of the table: an act can have none, one or two.</summary>
        public IReadOnlyList<FireScene> All { get; }

        public FireNights(QuestJournal quests, IReadOnlyList<(int act, string afterQuestId, string title, string portraits, string text)> scenes = null)
        {
            this.quests = quests;
            var order = quests.Definitions.Select(q => q.Id).ToList();
            All = (scenes ?? FireScenes.All).OrderBy(s => order.IndexOf(s.afterQuestId)).Select(s => new FireScene
            {
                Act = s.act, AfterQuestId = s.afterQuestId, Title = s.title, Text = s.text,
                Portraits = (s.portraits ?? "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0 && p != PeoplePages.NoPortrait).Take(MostPortraits).ToList(),
            }).ToList();
            Remember();
            quests.Changed += Look;
        }

        public bool HasCome(FireScene scene) => quests.HasHappened(scene.AfterQuestId);
        /// <summary>The first one that waits, in the order of the story; null for none.</summary>
        public FireScene Waiting => All.FirstOrDefault(s => !seen.Contains(s.Id) && HasCome(s));
        public FireScene Find(string id) => All.FirstOrDefault(s => s.Id == id);
        public void Saw(FireScene scene) => seen.Add(scene.Id);
        public int SeenCount => All.Count(s => seen.Contains(s.Id));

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
                    if (!seen.Contains(scene.Id)) Came?.Invoke(scene);
                }
        }

        // ---- Saving ----

        public void Save(SaveData data) => data.fireSeen = seen.OrderBy(id => id, StringComparer.Ordinal).ToList();

        /// <summary>
        /// Needs the quests. In a save from before the nights at the fire, those that would have come already are in the journal and do not
        /// wait; returns how many.
        /// </summary>
        public int Restore(SaveData data)
        {
            seen.Clear();
            seen.UnionWith(data?.fireSeen ?? new List<string>());
            Remember();
            if (data == null || data.version >= SaveData.FireVersion) return 0;
            seen.UnionWith(known);
            return known.Count;
        }
    }
}
