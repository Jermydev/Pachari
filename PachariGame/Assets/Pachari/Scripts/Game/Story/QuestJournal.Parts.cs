using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// The stops of the story, and the quests that ask for several things at once: goods that are handed over (what was given stays
    /// given), wins with one fighting style, a level, a floor of the tower.
    /// </summary>
    public sealed partial class QuestJournal
    {
        private readonly Func<string, long> countToGive;
        private Dictionary<string, int> enemyLevels;
        /// <summary>The best floor of the Endless Tower.</summary>
        internal Func<int> TowerFloor = () => 0;
        /// <summary>How many cauldrons have something in them.</summary>
        internal Func<int> FullCauldrons = () => 0;
        /// <summary>The level of a building of the town.</summary>
        internal Func<string, int> TownLevel = _ => 0;
        /// <summary>The potions, arrows or bait that the player uses: they only go when the player says so.</summary>
        internal Func<string, bool> IsInUse = _ => false;

        // ---- Where the player is ----

        /// <summary>
        /// Quests of stops before this one never hold the story up. Set once, for a save from before a stop could have more than one
        /// quest: its player goes on right after the last quest that was done.
        /// </summary>
        public int StoryFrom { get; private set; }

        /// <summary>The stop where the story is: its quests are done one after the other, and the pages of the story and the people in the town go by it.</summary>
        public int CurrentStop { get; private set; } = 1;

        /// <summary>A quest from before the place where the player is: new since then, or never done. It holds nothing up and still pays.</summary>
        public bool IsLeftBehind(QuestDefinition quest) => quest != null && !IsClaimed(quest.Id) && IsPast(quest);

        private void FindStop()
        {
            int stop = Math.Max(1, StoryFrom), last = QuestDefinitions[^1].Stop;
            while (stop <= last && QuestDefinitions.All(q => q.Stop != stop || IsClaimed(q.Id) || IsBeforeOldSave(q))) stop++;
            CurrentStop = stop;
            current = QuestDefinitions.FirstOrDefault(q => !IsPast(q));
        }

        // Done, or told already: the player of an older save stands behind it.
        private bool IsPast(QuestDefinition quest) => IsClaimed(quest.Id) || quest.Stop < CurrentStop || IsBeforeOldSave(quest);

        // It came before the place where an older save goes on.
        private bool IsBeforeOldSave(QuestDefinition quest) => quest.Stop < StoryFrom;

        /// <summary>Whether the story has gone past this quest: it is claimed, or an older save stands behind it.</summary>
        public bool HasHappened(string questId) => Find(questId) is { } quest && IsPast(quest);

        private static QuestDefinition Find(string questId) => QuestDefinitions.FirstOrDefault(q => q.Id == questId);

        /// <summary>Every quest of the story that asks for this item, done or not, and how many it wants.</summary>
        public static IEnumerable<(QuestDefinition quest, int count)> QuestsThatWant(string itemId) =>
            from quest in QuestDefinitions
            from part in quest.Parts
            where part.Kind == QuestPartKind.Bring && part.TargetId == itemId
            select (quest, part.Count);

        /// <summary>
        /// The plan of the story in this version of the game: 10, in which act 1 ends with the Town Hall. In 9 Marla wanted hoods. In 8 the goods of the last three acts were spread more evenly over their stops, 7 had
        /// levels and fights beside the goods of 6 (see <see cref="QuestPart.Since"/>).
        /// 2 to 5 were twelve acts with other goods, 1 was four acts with goods to hand over, 0 before that.
        /// </summary>
        public const int StoryPlan = 10, TwelveActs = 2, WithTownHall = 10;

        /// <summary>The act that ends today as this one of the four acts did.</summary>
        public static int ActNow(int oldAct) => oldAct > 2 ? oldAct + 8 : oldAct;

        /// <param name="storyFrom">What the save says (see <see cref="StoryFrom"/>); -1 for one from before it was kept.</param>
        /// <param name="plan">The plan the save was written with. The stops of an older one had other numbers and other goods.</param>
        public void Restore(IEnumerable<QuestProgressEntry> entries, int storyFrom = -1, int plan = StoryPlan)
        {
            progress.Clear();
            LastActWaits = false; // see RestoreLastAct
            RestoreProgress(entries, plan);
            bool shifted = plan < WithTownHall && PassTownHall();
            StoryFrom = storyFrom >= 0 && plan >= TwelveActs ? storyFrom : PlaceInOldSave();
            if (shifted && StoryFrom == storyFrom && StoryFrom > Find(TownHallEndsActOne.After).Stop) StoryFrom++;
            FindStop();
            LookForLevels();
        }

        // A save from before act 1 ended with the Town Hall: whoever had finished the act has done this too, and is not paid again.
        // True: its stops had the numbers of before.
        private bool PassTownHall()
        {
            if (Find(TownHallEndsActOne.QuestId) is not { } hall || progress.ContainsKey(hall.Id)) return false;
            if (IsClaimed(TownHallEndsActOne.After)) progress[hall.Id] = new QuestProgressEntry { id = hall.Id, accepted = true, claimed = true, progress = hall.Goal };
            return true;
        }

        // The act after the furthest boss that fell, and in it as far as the player has come. The acts before count as told.
        private int PlaceInOldSave()
        {
            int stop = 1 + QuestDefinitions.Where(q => q.IsActFinal && IsClaimed(q.Id)).Select(q => q.Stop).DefaultIfEmpty(0).Max();
            int act = QuestDefinitions.FirstOrDefault(q => q.Stop == stop)?.ActNumber ?? 0;
            return QuestDefinitions.Where(q => q.ActNumber == act && progress.ContainsKey(q.Id)).Select(q => q.Stop).Append(stop).Max();
        }

        // ---- The town ----

        /// <summary>
        /// The quests that somebody in this building, or at the fire, has for the player now. Those left behind in an earlier act are only on the
        /// Quest Board: an older save can have thirty of them, and then there would be a mark on every house.
        /// </summary>
        public IEnumerable<QuestDefinition> At(string place) => QuestDefinitions.Where(q => q.Place == place && !IsAhead(q) && !IsClaimed(q.Id) && !IsLeftBehind(q));

        /// <summary>What a mark at this building says: nothing, somebody has a quest there, or one of them can be handed over or claimed now.</summary>
        public QuestMark MarkAt(string place)
        {
            var mark = QuestMark.None;
            foreach (var quest in At(place)) if (MarkOf(quest) is var one && one > mark) mark = one;
            return mark;
        }

        /// <summary>The same for one quest that is open now.</summary>
        internal QuestMark MarkOf(QuestDefinition quest) => IsDone(quest) || HasGoodsFor(quest) ? QuestMark.Ready : QuestMark.Waiting;

        // ---- Parts ----

        /// <summary>How much of a part is done: goods given, wins, the level or the floor reached.</summary>
        public int DoneOf(QuestDefinition quest, QuestPart part)
        {
            if (quest == null || !progress.TryGetValue(quest.Id, out var entry)) return 0;
            return entry.claimed ? part.Count : Math.Min(part.Count, entry.parts.FirstOrDefault(p => p.key == part.Key)?.count ?? 0);
        }

        public int LeftOf(QuestDefinition quest, QuestPart part) => part.Count - DoneOf(quest, part);

        // One that waits for its turn stands still.
        private bool Runs(QuestDefinition quest) => quest.Parts.Count > 0 && progress.TryGetValue(quest.Id, out var entry) && !entry.claimed && entry.progress < quest.Goal && !IsAhead(quest);

        // Notes how far a part is, never less than before, and whether that ends the quest. False when nothing changed.
        private bool Note(QuestDefinition quest, QuestPart part, int done)
        {
            var entry = progress[quest.Id];
            var saved = entry.parts.FirstOrDefault(p => p.key == part.Key);
            done = Math.Min(part.Count, done);
            if (done <= (saved?.count ?? 0)) return false;
            if (saved == null) entry.parts.Add(saved = new QuestPartEntry { key = part.Key });
            saved.count = done;
            entry.progress = quest.Parts.Count == 1 ? done : quest.Parts.Count(p => LeftOf(quest, p) == 0);
            if (entry.progress >= quest.Goal) Complete(quest);
            return true;
        }

        // The quests that count wins, in their order: asked for with every enemy that falls, and most quests are about other things.
        private static QuestDefinition[] winQuests;
        private static QuestDefinition[] WinQuests => winQuests ??= QuestDefinitions
            .Where(q => q.Objective == QuestObjectiveKind.EnemyDefeats || q.Parts.Any(p => p.Kind == QuestPartKind.Defeat)).ToArray();

        private bool RecordWin(string enemyId, string style)
        {
            bool changed = false;
            foreach (var quest in WinQuests)
            {
                if (!Runs(quest)) continue;
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Defeat && (part.TargetId.Length == 0 || part.TargetId == enemyId) &&
                        (part.Style.Length == 0 || part.Style == style) && LevelOf(enemyId) >= part.MinimumLevel)
                        changed |= Note(quest, part, DoneOf(quest, part) + 1);
            }
            return changed;
        }

        private int LevelOf(string enemyId)
        {
            if (enemyLevels == null)
            {
                enemyLevels = new Dictionary<string, int>();
                if (database != null)
                    foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))))
                        if (enemy != null) enemyLevels[enemy.Id] = enemy.Level;
            }
            return enemyLevels.TryGetValue(enemyId ?? "", out int level) ? level : 0;
        }

        /// <summary>Levels, floors, cauldrons and buildings are not events of the journal: it looks at them now and then.</summary>
        internal void CheckStanding()
        {
            bool changed = false;
            foreach (var quest in QuestDefinitions.Where(Runs))
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Level) changed |= Note(quest, part, skills.GetLevel(part.TargetId));
                    else if (part.Kind == QuestPartKind.TowerFloor) changed |= Note(quest, part, TowerFloor());
                    else if (part.Kind == QuestPartKind.Cauldron) changed |= Note(quest, part, FullCauldrons());
                    else if (part.Kind == QuestPartKind.Building) changed |= Note(quest, part, TownLevel(part.TargetId));
            if (changed) Changed?.Invoke();
        }

        // ---- Handing over ----

        /// <summary>How many of an item in the bank a quest may take: none that is locked, no legendary, and not the last piece of a saved gear set.</summary>
        public long Spare(string itemId)
        {
            if (inventory == null || inventory.IsLocked(itemId) || database?.FindItem(itemId) is not { } item || item.GearRarity == GearRarity.Legendary) return 0;
            return countToGive?.Invoke(itemId) ?? inventory.Count(itemId);
        }

        /// <summary>How many of a part "Hand over" would give now.</summary>
        public int CanGive(QuestDefinition quest, QuestPart part) => IsInUse(part.TargetId) ? 0 : CouldGive(quest, part);

        /// <summary>The same for the potions, arrows or bait in their slot: only after the player was asked.</summary>
        public int CanGiveInUse(QuestDefinition quest, QuestPart part) => IsInUse(part.TargetId) ? CouldGive(quest, part) : 0;

        private int CouldGive(QuestDefinition quest, QuestPart part) =>
            part.Kind == QuestPartKind.Bring && Runs(quest) ? (int)Math.Min(LeftOf(quest, part), Spare(part.TargetId)) : 0;

        /// <summary>Whether everything that is still missing of one kind of goods lies in the bank.</summary>
        public bool HasGoodsFor(QuestDefinition quest) => quest.Parts.Any(p => CanGive(quest, p) is > 0 and var give && give == LeftOf(quest, p));

        /// <summary>A running quest still asks for this item.</summary>
        public bool Wants(string itemId) => QuestDefinitions.Any(q => Runs(q) && q.Parts.Any(p => p.Kind == QuestPartKind.Bring && p.TargetId == itemId && LeftOf(q, p) > 0));

        // What any quest of the game ever asks for: the fight asks about its arrows with every shot, and most kinds are none of these.
        private static HashSet<string> everWanted;
        private static object everWantedOf;
        internal bool WantsArrows(string itemId)
        {
            if (!ReferenceEquals(everWantedOf, QuestDefinitions))
                (everWantedOf, everWanted) = (QuestDefinitions, QuestDefinitions.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring).Select(p => p.TargetId).ToHashSet());
            return everWanted.Contains(itemId) && Wants(itemId);
        }

        /// <summary>
        /// How many the bank still lacks of an item for all quests that run. Quests from an earlier act do not count: they hold
        /// nothing up, and a save may have thirty of them.
        /// </summary>
        public long MissingOf(string itemId)
        {
            long left = 0;
            foreach (var quest in QuestDefinitions.Where(Runs))
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Bring && part.TargetId == itemId && quest.ActNumber >= CurrentActNumber) left += LeftOf(quest, part);
            return LackedOf(itemId, left);
        }

        private long LackedOf(string itemId, long left) => left == 0 ? 0 : Math.Max(0, left - (countToGive?.Invoke(itemId) ?? inventory?.Count(itemId) ?? 0));

        /// <summary>All items with a <see cref="MissingOf"/> above 0. One look at the quests, where asking for every item would be hundreds.</summary>
        public HashSet<string> MissingItems()
        {
            var left = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var quest in QuestDefinitions.Where(Runs))
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Bring && quest.ActNumber >= CurrentActNumber) left[part.TargetId] = left.GetValueOrDefault(part.TargetId) + LeftOf(quest, part);
            return left.Where(item => LackedOf(item.Key, item.Value) > 0).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>Hands over all the bank has of what the quest still needs, but nothing that is in use. What was given stays given.</summary>
        public bool HandOver(string questId) => Give(Find(questId), CanGive);

        /// <summary>Hands over the potions, arrows or bait in their slot for one part, and no more than the player said yes to.</summary>
        public bool HandOverInUse(string questId, string partKey, int most) =>
            Give(Find(questId), (quest, part) => part.Key == partKey ? Math.Min(most, CanGiveInUse(quest, part)) : 0);

        private bool Give(QuestDefinition quest, Func<QuestDefinition, QuestPart, int> howMany)
        {
            if (quest == null) return false;
            var given = new List<string>();
            foreach (var part in quest.Parts)
            {
                int count = howMany(quest, part);
                if (count <= 0 || !inventory.TryRemove(part.TargetId, count)) continue;
                given.Add($"{count:N0} × {database.FindItem(part.TargetId).DisplayName}");
                Note(quest, part, DoneOf(quest, part) + count);
            }
            if (given.Count == 0) return false;
            LastMessage = $"Handed over: {string.Join(", ", given)}." + (IsDone(quest) ? $" {quest.Title} is done. Claim its reward." : "");
            Changed?.Invoke();
            return true;
        }

        // ---- Saves ----

        // The quest asked for other goods before. What was given of the same thing counts in full, and never less than its share; a new
        // thing gets the share of the whole quest that was done. A level or a floor is no share: it counts as reached, or as it was.
        private static void CarryOver(QuestDefinition quest, QuestProgressEntry saved, QuestProgressEntry entry, (string key, int count)[] before)
        {
            int Given(string key) => saved.parts.FirstOrDefault(p => p?.key == key)?.count ?? 0;
            double Share(string key, int count) => Math.Min(1, Given(key) / (double)count);
            double whole = before.Average(b => Share(b.key, b.count));
            // Goods it wants no longer were given in full: a level that is asked for in their place counts as reached.
            bool isReplaced = before.Any(b => Given(b.key) >= b.count && quest.Parts.All(p => p.Key != b.key));
            // One thing in the place of one other: what was given of the old one counts for the new one.
            var gone = before.Where(b => b.key.StartsWith("bring:") && quest.Parts.All(p => p.Key != b.key)).ToList();
            if (gone.Count == 1 && quest.Parts.Count(p => p.Kind == QuestPartKind.Bring && before.All(b => b.key != p.Key)) == 1) whole = Math.Max(whole, Share(gone[0].key, gone[0].count));
            foreach (var part in quest.Parts)
            {
                var old = before.FirstOrDefault(b => b.key == part.Key);
                bool stands = part.Kind is QuestPartKind.Level or QuestPartKind.TowerFloor or QuestPartKind.Cauldron or QuestPartKind.Building;
                int count = old.key == null ? !stands ? (int)(part.Count * whole) : whole >= 1 || isReplaced ? part.Count : 0 : stands && Given(old.key) < old.count ? Math.Min(part.Count, Given(old.key))
                    : Math.Max((int)(part.Count * Share(old.key, old.count)), Math.Min(part.Count, Given(old.key)));
                if (count > 0) entry.parts.Add(new QuestPartEntry { key = part.Key, count = count });
            }
        }

        private static void RestoreParts(QuestDefinition quest, QuestProgressEntry saved, QuestProgressEntry entry, int plan)
        {
            if (saved.claimed) return;
            RestoreGiven(quest, saved, entry, plan);
            // Who had begun the quest before something was added to it does not have to do that as well.
            foreach (var added in quest.Parts.Where(p => p.Since > plan))
            {
                entry.parts.RemoveAll(p => p.key == added.Key);
                entry.parts.Add(new QuestPartEntry { key = added.Key, count = added.Count });
            }
            int Count(QuestPart part) => Math.Min(part.Count, entry.parts.FirstOrDefault(p => p.key == part.Key)?.count ?? 0);
            entry.progress = quest.Parts.Count == 1 ? Count(quest.Parts[0]) : quest.Parts.Count(p => Count(p) == p.Count);
        }

        private static void RestoreGiven(QuestDefinition quest, QuestProgressEntry saved, QuestProgressEntry entry, int plan)
        {
            if (saved.parts == null || saved.parts.Count == 0)
            {
                // From when it counted what was made: the same share of what it asks for now, and done is done.
                int goal = quest.OldGoal > 0 ? quest.OldGoal : quest.Goal;
                bool done = saved.progress >= goal;
                if (!done && (quest.OldGoal == 0 || saved.progress <= 0)) return;
                foreach (var part in quest.Parts)
                    entry.parts.Add(new QuestPartEntry { key = part.Key, count = done ? part.Count : (int)((long)part.Count * saved.progress / goal) });
            }
            else if (StoryBefore.Of(quest.Id, plan) is { } before) CarryOver(quest, saved, entry, before);
            else entry.parts.AddRange(saved.parts.Where(p => p != null && p.count > 0 && quest.Parts.Any(q => q.Key == p.key)).Select(p => p.Copy()));
        }
    }
}
