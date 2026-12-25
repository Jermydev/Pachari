using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Persistent act-based quest chain, progressed by gathering/crafting, farming and combat.</summary>
    public sealed partial class QuestJournal
    {
        private static IReadOnlyList<QuestDefinition> QuestDefinitions = StoryQuests.Build();
        /// <summary>For the tests that switch TownHallEndsActOne: no journal from before may be used after it.</summary>
        internal static void BuildStory() => (QuestDefinitions, winQuests) = (StoryQuests.Build(), null);
        private readonly Dictionary<string, QuestProgressEntry> progress = new();
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        public event Action Changed;
        /// <summary>A contract just reached its goal (for a sound).</summary>
        public event Action QuestCompleted;
        /// <summary>The next quests of the story began by themselves (see <see cref="TakeNext"/>).</summary>
        public event Action<IReadOnlyList<QuestDefinition>> Began;
        public string LastMessage { get; private set; } = "";
        public IReadOnlyList<QuestDefinition> Definitions => QuestDefinitions;
        public IEnumerable<QuestProgressEntry> AllProgress => progress.Values.Select(entry => entry.Copy()).ToArray();
        public int CurrentActNumber => LastActWaits ? FinalAct - 1 : QuestDefinitions.FirstOrDefault(q => q.IsActFinal && !IsPast(q))?.ActNumber ?? QuestDefinitions[^1].ActNumber;
        public bool CurrentActComplete => QuestDefinitions.Where(q => q.ActNumber == CurrentActNumber && q.IsActFinal)
            .All(IsPast);

        /// <summary>The act whose ending has not been shown yet; 0 for none.</summary>
        public int ActNews { get; private set; }
        public void ActSeen() => ActNews = 0;
        internal void RestoreActNews(int act) => ActNews = IsActFinished(act) ? act : 0;

        /// <summary>Nothing is left to do or to claim.</summary>
        public bool IsAllDone => QuestDefinitions.All(q => IsClaimed(q.Id));

        /// <summary>How an act ends, in the words of the story.</summary>
        public string EndingOf(QuestDefinition quest) => !string.IsNullOrEmpty(quest.ActEnding) ? quest.ActEnding
            : HasLaterAct(quest) ? $"{quest.ActTitle} complete! The next act is now open."
            : $"{quest.ActTitle} complete! Every quest is done.{(StorySwitch.IsOn ? " Everybody is home." : "")}";

        /// <summary>Whether an act is over: its last reward has been claimed, or an older save stands behind it.</summary>
        public bool IsActFinished(int act) => QuestDefinitions.Any(q => q.ActNumber == act && q.IsActFinal && IsPast(q));

        /// <param name="countToGive">How many of an item in the bank may be given away; without it all of them.</param>
        public QuestJournal(PlayerSkills skills, Inventory inventory, SkillDatabase database, Action<long> awardGold, Func<string, long> countToGive = null)
        { this.skills = skills; this.inventory = inventory; this.database = database; this.awardGold = awardGold; this.countToGive = countToGive; }

        public QuestProgressEntry GetProgress(string questId) =>
            progress.TryGetValue(questId ?? "", out var entry) ? entry.Copy() : null;

        /// <summary>
        /// The one quest of the main story that is open now: the first that is not handed in, in the order of the story. The next one opens when its reward is
        /// claimed. Null while the last act waits, and at the end.
        /// </summary>
        public QuestDefinition Current => LastActWaits ? null : current;
        private QuestDefinition current = QuestDefinitions[0];

        /// <summary>What can be done now: the quest of the story first, then those left behind, which are optional.</summary>
        public IEnumerable<QuestDefinition> GetActiveOrAvailable() => QuestDefinitions.Where(q => !IsAhead(q) && !IsClaimed(q.Id)).OrderBy(IsLeftBehind).ToList();

        /// <summary>Quests taken and not yet handed in, with finished ones that wait to be claimed, but without those that wait for their turn.</summary>
        public int ActiveCount => QuestDefinitions.Count(q => !IsAhead(q) && progress.TryGetValue(q.Id, out var entry) && entry.accepted && !entry.claimed);

        /// <summary>The next quest of the story, so the board can say what it is waiting for.</summary>
        public QuestDefinition GetNextLocked() => QuestDefinitions.FirstOrDefault(q => !IsClaimed(q.Id) && IsAhead(q));

        public IEnumerable<QuestDefinition> GetCompleted() => QuestDefinitions.Where(q =>
            progress.TryGetValue(q.Id, out var state) && state.accepted && state.claimed);

        /// <summary>
        /// The story has not come to this quest yet. In an older save such a quest can already run or be done: it keeps what it has and waits, and goes on
        /// from there when its turn comes.
        /// </summary>
        public bool IsAhead(QuestDefinition quest) => quest != null && (quest.Stop > ToldStop || quest != current && !IsPast(quest));

        /// <summary>The story has come to this quest: it is open, running or done, or an older save stands behind it.</summary>
        public bool HasComeTo(string questId) => Find(questId) is { } quest && (!IsAhead(quest) || IsPast(quest));

        /// <summary>The quests a player may see: those of now and before. What comes later stays hidden until the ones of now are done.</summary>
        public IEnumerable<QuestDefinition> Shown => QuestDefinitions.Where(q => !IsAhead(q) || IsClaimed(q.Id));

        public IEnumerable<QuestDefinition> GetReadyToClaim() => QuestDefinitions.Where(q => !IsAhead(q) &&
            progress.TryGetValue(q.Id, out var state) && state.accepted && !state.claimed && state.progress >= q.Goal);

        private int RequirementLevel(string id) =>
            id == "offence" ? Math.Max(skills.GetLevel("melee"), Math.Max(skills.GetLevel("magic"), skills.GetLevel("ranged"))) :
            id == "combat" ? CombatManager.CombatLevelFor(skills) : skills.GetLevel(id);

        public bool IsUnlocked(QuestDefinition quest) => quest != null && !IsAhead(quest) && LevelMet(quest);

        private bool LevelMet(QuestDefinition quest) => string.IsNullOrEmpty(quest.RequiredSkillId) || RequirementLevel(quest.RequiredSkillId) >= quest.RequiredSkillLevel;

        /// <summary>
        /// The skill and level a quest still waits for, when that is all that keeps it closed; null otherwise. "Any fighting
        /// style" and the combat level point at the Knight, or at whichever style the player fights with.
        /// </summary>
        public (string skillId, int level)? WaitingFor(QuestDefinition quest)
        {
            if (quest == null || IsAhead(quest) || progress.ContainsKey(quest.Id) || LevelMet(quest)) return null;
            return (quest.RequiredSkillId is QuestDefinition.AnyStyle or "combat" ? BestStyle : quest.RequiredSkillId, quest.RequiredSkillLevel);
        }

        /// <summary>The quest that would be open now if only a skill were high enough; null when the story does not wait for one.</summary>
        public QuestDefinition WaitingForLevel => GetActiveOrAvailable().FirstOrDefault(q => WaitingFor(q) != null);

        private string BestStyle => new[] { "melee", "ranged", "magic" }.OrderByDescending(skills.GetLevel).First();

        public string UnlockReason(QuestDefinition quest)
        {
            if (quest == null) return "Unknown quest.";
            if (LastActWaits && quest.ActNumber == FinalAct) return "Open the last act on the Quest Board first";
            if (!IsActOpen(quest) && IsAhead(quest)) return $"Complete the Act {quest.ActNumber - 1} finale to open this act.";
            string skillText = LevelMet(quest) ? null
                : $"{(quest.RequiredSkillId == QuestDefinition.AnyStyle ? "Knight, Ranger or Mage" : quest.RequiredSkillId == "combat" ? "Combat" : database?.Get(quest.RequiredSkillId)?.DisplayName ?? quest.RequiredSkillId)} level {quest.RequiredSkillLevel}";
            if (IsAhead(quest))
            {
                string first = $"{(IsDone(current) ? "Claim" : "Finish")} first: {current.Title}";
                return skillText == null ? first : $"{first}. Also needs {skillText}";
            }
            return skillText != null ? $"Requires {skillText}" : "Available to accept";
        }

        public bool TryAccept(string questId)
        {
            var quest = Find(questId);
            if (quest == null) return false;
            if (!IsUnlocked(quest)) { LastMessage = UnlockReason(quest); Changed?.Invoke(); return false; }
            if (progress.TryGetValue(questId, out var current)) return current.accepted || current.claimed ? false : AcceptExisting(current);
            LastMessage = $"Quest accepted: {quest.Title}";
            Begin(quest);
            Changed?.Invoke();
            return true;
        }

        // The quests that only wait for a level, since the last look. When a level comes they begin at that moment, also while the
        // player is away. A quest that was open already when a save was loaded begins with the first frame instead.
        private readonly HashSet<string> waitForLevel = new();

        /// <summary>
        /// The story goes on by itself: the quest that is open begins now, if it has not begun yet, and in an older save those left behind. Only wins and jobs
        /// from here on count. Returns the first of them, or null when there is none.
        /// </summary>
        public QuestDefinition TakeNext()
        {
            CheckStanding();
            var first = Start(QuestDefinitions.Where(q => !progress.ContainsKey(q.Id) && IsUnlocked(q)).ToList());
            LookForLevels();
            return first;
        }

        // The next quest did not begin just now: it waits for a level, or an older save had begun it beside others and it goes on with what it has. Null when there is no other quest.
        private QuestDefinition GoOnAfter(QuestDefinition before)
        {
            if (Current is not { } next || next == before) return null;
            if (!progress.ContainsKey(next.Id)) { LastMessage = $"Next quest: {next.Title}. {UnlockReason(next)}."; return next; }
            LastMessage = $"Next quest: {next.Title}. " + (IsDone(next) ? "It is done already. Claim its reward." : "What you did for it before still counts.");
            Began?.Invoke(new[] { next });
            return next;
        }

        // An older save can find a dozen quests at once: those from before its place are only counted.
        private string NewsOf(IReadOnlyList<QuestDefinition> begun)
        {
            var here = begun.FirstOrDefault(q => !IsLeftBehind(q));
            int earlier = here == null ? begun.Count : begun.Count - 1;
            string news = here != null ? $"New quest: {here.Title}." : "";
            if (earlier > 0) news += earlier == 1 ? " 1 optional quest from earlier waits below." : $" {earlier} optional quests from earlier wait below.";
            return news.Trim();
        }

        private QuestDefinition Start(IReadOnlyList<QuestDefinition> next)
        {
            if (next.Count == 0) return null;
            foreach (var quest in next) Begin(quest);
            LastMessage = NewsOf(next);
            Began?.Invoke(next);
            CheckStanding();
            Changed?.Invoke();
            return next[0];
        }

        private void Begin(QuestDefinition quest)
        {
            progress.Add(quest.Id, new QuestProgressEntry { id = quest.Id, accepted = true });
            FindStop();
        }

        private void LookForLevels()
        {
            waitForLevel.Clear();
            foreach (var quest in QuestDefinitions) if (WaitingFor(quest) != null) waitForLevel.Add(quest.Id);
        }

        /// <summary>A skill gained a level: a quest that waited for it begins.</summary>
        internal void OnLevelUp()
        {
            CheckStanding();
            if (waitForLevel.Count == 0) return;
            Start(waitForLevel.Select(Find).Where(q => !progress.ContainsKey(q.Id) && IsUnlocked(q)).OrderBy(q => q.Stop).ToList());
            waitForLevel.RemoveWhere(progress.ContainsKey);
        }

        private bool AcceptExisting(QuestProgressEntry entry)
        {
            entry.accepted = true;
            LastMessage = "Quest accepted. Your progress counts from now on.";
            Changed?.Invoke();
            return true;
        }

        public void RecordAction(SkillAction action, int completions)
        {
            if (action?.Skill == null || completions <= 0) return;
            bool changed = false;
            foreach (var quest in QuestDefinitions)
                if (quest.Objective == QuestObjectiveKind.SkillActions && quest.SkillId == action.Skill.Id)
                    changed |= Advance(quest, completions);
            if (changed) Changed?.Invoke();
        }

        public string RewardSkill(QuestDefinition quest) =>
            quest.Objective == QuestObjectiveKind.EnemyDefeats ? GetProgress(quest.Id)?.rewardStyle ?? "combat style" : quest.XpSkillId == QuestDefinition.AnyStyle ? BestStyle : quest.XpSkillId;

        public void RecordEnemyDefeat(string enemyId) => RecordEnemyDefeat(enemyId, "melee");

        public void RecordEnemyDefeat(string enemyId, string style)
        {
            bool changed = RecordWin(enemyId, style);
            foreach (var quest in WinQuests)
                if (quest.Objective == QuestObjectiveKind.EnemyDefeats &&
                    (string.IsNullOrEmpty(quest.TargetEnemyId) || quest.TargetEnemyId == enemyId))
                    if (Advance(quest, 1))
                    {
                        progress[quest.Id].rewardStyle = style == "magic" || style == "ranged" ? style : "melee";
                        changed = true;
                    }
            if (changed) Changed?.Invoke();
        }

        private bool Advance(QuestDefinition quest, long amount)
        {
            if (!progress.TryGetValue(quest.Id, out var entry) || !entry.accepted || entry.claimed || entry.progress >= quest.Goal || IsAhead(quest))
                return false;
            entry.progress = (int)Math.Min(quest.Goal, (long)entry.progress + Math.Max(0, amount));
            if (entry.progress >= quest.Goal) Complete(quest);
            return true;
        }

        private void Complete(QuestDefinition quest)
        {
            if (IsAhead(quest)) return;
            LastMessage = $"Quest complete: {quest.Title}. Claim its reward.";
            QuestCompleted?.Invoke();
        }

        public bool TryClaim(string questId)
        {
            var quest = Find(questId);
            if (quest == null || IsAhead(quest) || !progress.TryGetValue(questId, out var entry) || !entry.accepted || entry.claimed || entry.progress < quest.Goal)
                return false;

            var promised = quest.ItemRewards.Concat(quest.IsActFinal ? quest.ActItemRewards : Array.Empty<QuestItemReward>()).ToList();
            var rewards = ResolveItems(quest, promised);
            if (promised.Any(r => ResolveItems(quest, new[] { r }).Count == 0))
            {
                LastMessage = "A reward item is missing from the item catalog. The claim was kept safe; please check the quest content.";
                Changed?.Invoke();
                return false;
            }
            int newSlots = rewards.Select(r => r.item.Id).Distinct().Count(id => inventory.NeedsNewSlot(id));
            if (!inventory.HasSlotsFor(newSlots))
            {
                LastMessage = "Bank full. Make room before claiming this reward.";
                Changed?.Invoke();
                return false;
            }

            bool endsAnAct = quest.IsActFinal && !IsLeftBehind(quest); // an older save can stand behind the act already: it pays, and no act ends twice
            var before = current;
            entry.claimed = true;
            FindStop();
            awardGold?.Invoke((long)quest.GoldReward + (quest.IsActFinal ? quest.ActGoldReward : 0));
            skills?.AddXp(entry.rewardStyle ?? (quest.XpSkillId == QuestDefinition.AnyStyle ? BestStyle : quest.XpSkillId), quest.XpReward);
            if (quest.IsActFinal) skills?.AddXp(quest.ActXpSkillId, quest.ActXpReward);
            foreach (var reward in rewards) inventory.Add(reward.item.Id, reward.quantity);
            string claimed = endsAnAct ? EndingOf(quest) : $"Rewards claimed for {quest.Title}.";
            if (endsAnAct) ActNews = quest.ActNumber;
            if (endsAnAct && quest.ActNumber == FinalAct - 1) LastActWaits = true;
            LastMessage = (TakeNext() ?? GoOnAfter(before)) != null ? $"{claimed} {LastMessage}" : LastActWaits && endsAnAct ? $"{claimed} The last act waits for you." : claimed;
            Changed?.Invoke();
            return true;
        }

        /// <summary>What a quest gives, each item once: the last quest of an act can give bars, and the same bars again for the style.</summary>
        public IReadOnlyList<(ItemDefinition item, long quantity)> GetResolvedRewards(QuestDefinition quest, bool includeActReward = true) =>
            ResolveItems(quest, (quest?.ItemRewards ?? Array.Empty<QuestItemReward>())
                .Concat(includeActReward && quest?.IsActFinal == true ? quest.ActItemRewards : Array.Empty<QuestItemReward>()))
                .GroupBy(r => r.item).Select(g => (g.Key, g.Sum(r => r.quantity))).ToList();

        private List<(ItemDefinition item, long quantity)> ResolveItems(QuestDefinition quest, IEnumerable<QuestItemReward> itemRewards)
        {
            // The style the boss was beaten with, or the best one of the player.
            string style = GetProgress(quest?.Id)?.rewardStyle ?? (skills != null ? BestStyle : "melee");
            var resolved = new List<(ItemDefinition item, long quantity)>();
            foreach (var reward in itemRewards ?? Array.Empty<QuestItemReward>())
            {
                if (reward.Brews != null)
                {
                    if (database != null) resolved.AddRange(QuestGoods.MadeFrom(database, reward.Brews, reward.Quantity));
                    continue;
                }
                ItemDefinition item = null;
                foreach (var itemId in reward.IdsFor(style))
                {
                    item = database?.FindItem(itemId);
                    if (item != null) break;
                }
                if (item != null) resolved.Add((item, reward.Quantity));
            }
            return resolved;
        }

        // The last act has nothing after it, so its finale must not promise one.
        private bool HasLaterAct(QuestDefinition quest) => QuestDefinitions.Any(q => q.ActNumber > quest.ActNumber);

        private bool IsActOpen(QuestDefinition quest) => quest.ActNumber == 1 || IsActFinished(quest.ActNumber - 1);

        // Its goal is reached and only the reward waits.
        private bool IsDone(QuestDefinition quest) => progress.TryGetValue(quest.Id, out var state) && !state.claimed && state.progress >= quest.Goal;

        private bool IsClaimed(string questId) => progress.TryGetValue(questId ?? "", out var state) && state.claimed;

        private void RestoreProgress(IEnumerable<QuestProgressEntry> entries, int plan)
        {
            if (entries == null) return;
            foreach (var saved in entries)
            {
                var quest = Find(saved?.id);
                if (quest == null || (!saved.accepted && !saved.claimed)) continue;
                var entry = new QuestProgressEntry
                {
                    id = quest.Id,
                    progress = Math.Clamp(saved.progress, 0, quest.Goal),
                    accepted = true,
                    rewardStyle = saved.rewardStyle == "magic" || saved.rewardStyle == "ranged" || saved.rewardStyle == "melee" ? saved.rewardStyle : null,
                    claimed = saved.claimed
                };
                if (quest.Parts.Count > 0) RestoreParts(quest, saved, entry, plan);
                // It once wanted more wins: the same share of what it wants now.
                else if (plan < TwelveActs && quest.OldGoal > 0 && !saved.claimed) entry.progress = (int)Math.Min(quest.Goal, (long)quest.Goal * Math.Max(0, saved.progress) / quest.OldGoal);
                progress[quest.Id] = entry;
            }
        }
    }
}
