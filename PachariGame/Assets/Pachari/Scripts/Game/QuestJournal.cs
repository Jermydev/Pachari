using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum QuestObjectiveKind { SkillActions, EnemyDefeats, ItemProduced }
    public enum QuestJournalView { Active, All, Completed }

    public sealed class QuestItemReward
    {
        public IReadOnlyList<string> ItemIds { get; }
        public long Quantity { get; }

        public QuestItemReward(long quantity, params string[] itemIds)
        {
            ItemIds = itemIds ?? Array.Empty<string>();
            Quantity = Math.Max(1, quantity);
        }
    }

    public sealed class QuestDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public QuestObjectiveKind Objective { get; }
        public string SkillId { get; }
        public string TargetItemId { get; }
        public string TargetEnemyId { get; }
        public int Goal { get; }
        public int ActNumber { get; }
        public string ActTitle { get; }
        public string Questline { get; }
        public int Step { get; }
        public string PrerequisiteQuestId { get; }
        public string RequiredSkillId { get; }
        public int RequiredSkillLevel { get; }
        /// <summary>A second skill the contract needs, for jobs that mix two skills (empty for most).</summary>
        public string AlsoSkillId { get; private set; }
        public int AlsoSkillLevel { get; private set; }
        public QuestDefinition WithAlsoSkill(string skillId, int level) { AlsoSkillId = skillId; AlsoSkillLevel = Math.Max(1, level); return this; }
        /// <summary>A quest to make something: pieces the player already has when it begins count too.</summary>
        public bool CountsOwned { get; private set; }
        public QuestDefinition WithOwned() { CountsOwned = true; return this; }
        public bool IsActFinal { get; }
        public int GoldReward { get; }
        public string XpSkillId { get; }
        public int XpReward { get; }
        public IReadOnlyList<QuestItemReward> ItemRewards { get; }
        public int ActGoldReward { get; }
        public string ActXpSkillId { get; }
        public int ActXpReward { get; }
        public IReadOnlyList<QuestItemReward> ActItemRewards { get; }
        /// <summary>What the board says when this act's finale is filed; empty uses the standard line.</summary>
        public string ActEnding { get; }

        public QuestDefinition(string id, string title, string description, QuestObjectiveKind objective,
            string skillId, int goal, int goldReward, string xpSkillId, int xpReward,
            int actNumber, string actTitle, string questline, int step, string prerequisiteQuestId = null,
            string requiredSkillId = null, int requiredSkillLevel = 1, string targetItemId = null,
            string targetEnemyId = null, bool isActFinal = false, QuestItemReward[] itemRewards = null,
            int actGoldReward = 0, string actXpSkillId = null, int actXpReward = 0,
            QuestItemReward[] actItemRewards = null, string actEnding = null)
        {
            Id = id; Title = title; Description = description; Objective = objective; SkillId = skillId;
            Goal = Math.Max(1, goal); GoldReward = Math.Max(0, goldReward); XpSkillId = xpSkillId;
            XpReward = Math.Max(0, xpReward); ActNumber = Math.Max(1, actNumber); ActTitle = actTitle;
            Questline = questline; Step = Math.Max(1, step); PrerequisiteQuestId = prerequisiteQuestId;
            RequiredSkillId = requiredSkillId; RequiredSkillLevel = Math.Max(1, requiredSkillLevel);
            TargetItemId = targetItemId; TargetEnemyId = targetEnemyId; IsActFinal = isActFinal;
            ItemRewards = itemRewards ?? Array.Empty<QuestItemReward>(); ActGoldReward = Math.Max(0, actGoldReward);
            ActXpSkillId = actXpSkillId; ActXpReward = Math.Max(0, actXpReward);
            ActItemRewards = actItemRewards ?? Array.Empty<QuestItemReward>();
            ActEnding = actEnding;
        }
    }

    /// <summary>Persistent act-based quest chain, progressed by gathering/crafting, farming and combat.</summary>
    public sealed class QuestJournal
    {
        private static readonly IReadOnlyList<QuestDefinition> QuestDefinitions = BuildQuests();
        private readonly Dictionary<string, QuestProgressEntry> progress = new();
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        private readonly Func<string, long> worn;
        public event Action Changed;
        /// <summary>A contract just reached its goal (for a sound).</summary>
        public event Action QuestCompleted;
        /// <summary>The next quest of the story began by itself (see <see cref="TakeNext"/>).</summary>
        public event Action<QuestDefinition> Began;
        public string LastMessage { get; private set; } = "";
        public IReadOnlyList<QuestDefinition> Definitions => QuestDefinitions;
        public IEnumerable<QuestProgressEntry> AllProgress => progress.Values.Select(entry => entry.Copy()).ToArray();
        public int CurrentActNumber => QuestDefinitions.Where(q => q.IsActFinal).OrderBy(q => q.ActNumber)
            .FirstOrDefault(q => !IsClaimed(q.Id))?.ActNumber ?? QuestDefinitions.Max(q => q.ActNumber);
        public bool CurrentActComplete => QuestDefinitions.Where(q => q.ActNumber == CurrentActNumber && q.IsActFinal)
            .All(q => IsClaimed(q.Id));

        /// <summary>Whether the reward of an act's last quest has been claimed.</summary>
        /// <summary>The act whose ending has not been shown yet; 0 for none.</summary>
        public int ActNews { get; private set; }
        public void ActSeen() => ActNews = 0;
        internal void RestoreActNews(int act) => ActNews = IsActFinished(act) ? act : 0;

        /// <summary>Nothing is left to do or to claim.</summary>
        public bool IsAllDone => QuestDefinitions.All(q => IsClaimed(q.Id));

        /// <summary>How an act ends, in the words of the story.</summary>
        public string EndingOf(QuestDefinition quest) => !string.IsNullOrEmpty(quest.ActEnding) ? quest.ActEnding
            : HasLaterAct(quest) ? $"{quest.ActTitle} complete! The next act is now open."
            : $"{quest.ActTitle} complete! Every seal is broken and every quest is done. The frontier is yours.";

        public bool IsActFinished(int act) => QuestDefinitions.Any(q => q.ActNumber == act && q.IsActFinal && IsClaimed(q.Id));

        /// <param name="worn">How many of an item the player wears: those are not in the bank.</param>
        public QuestJournal(PlayerSkills skills, Inventory inventory, SkillDatabase database, Action<long> awardGold, Func<string, long> worn = null)
        { this.skills = skills; this.inventory = inventory; this.database = database; this.awardGold = awardGold; this.worn = worn; }

        public QuestProgressEntry GetProgress(string questId) =>
            progress.TryGetValue(questId ?? "", out var entry) ? entry.Copy() : null;

        public IEnumerable<QuestDefinition> GetActiveOrAvailable()
        {
            foreach (var quest in QuestDefinitions)
            {
                // Read-only checks look at the live entry: GetProgress copies it for callers outside.
                progress.TryGetValue(quest.Id, out var state);
                if (state?.accepted == true && !state.claimed) yield return quest;
                else if (state == null && IsActOpen(quest) && PrerequisiteClaimed(quest)) yield return quest;
            }
        }

        /// <summary>Contracts taken and not yet filed, including finished ones waiting to be claimed.</summary>
        public int ActiveCount => progress.Values.Count(entry => entry.accepted && !entry.claimed);

        /// <summary>The first contract that is not open yet, so the board can say what it is waiting for.</summary>
        public QuestDefinition GetNextLocked() => QuestDefinitions.FirstOrDefault(q => !progress.ContainsKey(q.Id) &&
            !(IsActOpen(q) && PrerequisiteClaimed(q)));

        public IEnumerable<QuestDefinition> GetCompleted() => QuestDefinitions.Where(q =>
            progress.TryGetValue(q.Id, out var state) && state.accepted && state.claimed);

        public IEnumerable<QuestDefinition> GetReadyToClaim() => QuestDefinitions.Where(q =>
            progress.TryGetValue(q.Id, out var state) && state.accepted && !state.claimed && state.progress >= q.Goal);

        private int RequirementLevel(string id) =>
            id == "offence" ? Math.Max(skills.GetLevel("melee"), Math.Max(skills.GetLevel("magic"), skills.GetLevel("ranged"))) :
            id == "combat" ? CombatManager.CombatLevelFor(skills) : skills.GetLevel(id);

        public bool IsUnlocked(QuestDefinition quest) => quest != null && IsActOpen(quest) &&
            PrerequisiteClaimed(quest) && (string.IsNullOrEmpty(quest.RequiredSkillId) ||
            RequirementLevel(quest.RequiredSkillId) >= quest.RequiredSkillLevel) && AlsoSkillMet(quest);

        /// <summary>
        /// The skill and level a quest still waits for, when that is all that keeps it closed; null otherwise. "Any fighting
        /// style" and the combat level point at Melee, or at whichever style the player fights with.
        /// </summary>
        public (string skillId, int level)? WaitingFor(QuestDefinition quest)
        {
            if (quest == null || progress.ContainsKey(quest.Id) || !IsActOpen(quest) || !PrerequisiteClaimed(quest) || IsUnlocked(quest)) return null;
            if (!string.IsNullOrEmpty(quest.RequiredSkillId) && RequirementLevel(quest.RequiredSkillId) < quest.RequiredSkillLevel)
                return (quest.RequiredSkillId is "offence" or "combat"
                    ? new[] { "melee", "ranged", "magic" }.OrderByDescending(skills.GetLevel).First() : quest.RequiredSkillId, quest.RequiredSkillLevel);
            return (quest.AlsoSkillId, quest.AlsoSkillLevel);
        }

        /// <summary>The quest that would be open now if only a skill were high enough; null when the story does not wait for one.</summary>
        public QuestDefinition WaitingForLevel => QuestDefinitions.FirstOrDefault(q => WaitingFor(q) != null);

        private bool AlsoSkillMet(QuestDefinition quest) =>
            string.IsNullOrEmpty(quest.AlsoSkillId) || RequirementLevel(quest.AlsoSkillId) >= quest.AlsoSkillLevel;

        public string UnlockReason(QuestDefinition quest)
        {
            if (quest == null) return "Unknown quest.";
            if (!IsActOpen(quest)) return $"Complete the Act {quest.ActNumber - 1} finale to open this act.";
            // Say everything still missing, so a locked contract never hides its requirement.
            string skillText = null;
            if (!string.IsNullOrEmpty(quest.RequiredSkillId) && RequirementLevel(quest.RequiredSkillId) < quest.RequiredSkillLevel)
            {
                string name = quest.RequiredSkillId == "offence" ? "Melee, Ranged or Magic" : quest.RequiredSkillId == "combat" ? "Combat" : database?.Get(quest.RequiredSkillId)?.DisplayName ?? quest.RequiredSkillId;
                skillText = $"{name} level {quest.RequiredSkillLevel}";
            }
            if (!AlsoSkillMet(quest))
            {
                string also = $"{database?.Get(quest.AlsoSkillId)?.DisplayName ?? quest.AlsoSkillId} level {quest.AlsoSkillLevel}";
                skillText = skillText == null ? also : $"{skillText} and {also}";
            }
            if (!PrerequisiteClaimed(quest))
            {
                var prerequisite = QuestDefinitions.FirstOrDefault(q => q.Id == quest.PrerequisiteQuestId);
                string first = prerequisite == null ? "Finish the quest before it" : $"{(IsDone(prerequisite) ? "Claim" : "Finish")} first: {prerequisite.Title}";
                return skillText == null ? first : $"{first}. Also needs {skillText}";
            }
            return skillText != null ? $"Requires {skillText}" : "Available to accept";
        }

        public bool TryAccept(string questId)
        {
            var quest = QuestDefinitions.FirstOrDefault(q => q.Id == questId);
            if (quest == null) return false;
            if (!IsUnlocked(quest)) { LastMessage = UnlockReason(quest); Changed?.Invoke(); return false; }
            if (progress.TryGetValue(questId, out var current)) return current.accepted || current.claimed ? false : AcceptExisting(current);
            LastMessage = $"Quest accepted: {quest.Title}";
            Begin(quest);
            Changed?.Invoke();
            return true;
        }

        // The quest that only waits for a level, since the last look. When its level comes it begins at that moment, also while
        // the player is away. A quest that was open already when a save was loaded begins with the first frame instead.
        private string waitsForLevel;

        /// <summary>
        /// The story goes on by itself: when no quest is running, the next one that is open begins now. Only work from here on
        /// counts. Returns the quest, or null when one is running, the next one needs a level first, or all are done.
        /// </summary>
        public QuestDefinition TakeNext()
        {
            if (ActiveCount > 0) return null;
            var next = QuestDefinitions.FirstOrDefault(q => !progress.ContainsKey(q.Id) && IsUnlocked(q));
            waitsForLevel = next == null ? WaitingForLevel?.Id : null;
            if (next == null) return null;
            LastMessage = $"New quest: {next.Title}";
            Begin(next);
            Began?.Invoke(next);
            Changed?.Invoke();
            return next;
        }

        private void Begin(QuestDefinition quest)
        {
            progress.Add(quest.Id, new QuestProgressEntry { id = quest.Id, accepted = true });
            if (!quest.CountsOwned) return;
            long owned = (inventory?.Count(quest.TargetItemId) ?? 0) + (worn?.Invoke(quest.TargetItemId) ?? 0);
            if (owned > 0) Advance(quest, owned);
        }

        /// <summary>A skill gained a level: a quest that waited for it begins.</summary>
        internal void OnLevelUp()
        {
            if (waitsForLevel != null) TakeNext();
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
            {
                if (quest.Objective == QuestObjectiveKind.SkillActions && quest.SkillId == action.Skill.Id)
                    changed |= Advance(quest, completions);
                if (quest.Objective != QuestObjectiveKind.ItemProduced) continue;
                if (action.Item != null && action.Item.Id == quest.TargetItemId)
                    changed |= Advance(quest, (long)completions * action.Quantity);
                foreach (var drop in action.Byproducts)
                    if (drop.item != null && drop.item.Id == quest.TargetItemId)
                        changed |= Advance(quest, (long)completions * Math.Max(1, drop.quantity));
            }
            if (changed) Changed?.Invoke();
        }

        public void RecordItemProduced(string itemId, long quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0) return;
            bool changed = false;
            foreach (var quest in QuestDefinitions)
                if (quest.Objective == QuestObjectiveKind.ItemProduced && quest.TargetItemId == itemId)
                    changed |= Advance(quest, quantity);
            if (changed) Changed?.Invoke();
        }

        public string RewardSkill(QuestDefinition quest) =>
            quest.Objective == QuestObjectiveKind.EnemyDefeats ? GetProgress(quest.Id)?.rewardStyle ?? "combat style" : quest.XpSkillId;

        public void RecordEnemyDefeat(string enemyId) => RecordEnemyDefeat(enemyId, "melee");

        public void RecordEnemyDefeat(string enemyId, string style)
        {
            bool changed = false;
            foreach (var quest in QuestDefinitions)
                if (quest.Objective == QuestObjectiveKind.EnemyDefeats &&
                    (string.IsNullOrEmpty(quest.TargetEnemyId) || quest.TargetEnemyId == enemyId))
                    if (quest.Id == "quest.act2.stormglass-finale" && GetProgress(quest.Id)?.progress == 79 && enemyId != "geode_warden") continue;
                    else if (Advance(quest, 1))
                    {
                        progress[quest.Id].rewardStyle = style == "magic" || style == "ranged" ? style : "melee";
                        changed = true;
                    }
            if (changed) Changed?.Invoke();
        }

        private bool Advance(QuestDefinition quest, long amount)
        {
            if (!progress.TryGetValue(quest.Id, out var entry) || !entry.accepted || entry.claimed || entry.progress >= quest.Goal)
                return false;
            entry.progress = (int)Math.Min(quest.Goal, (long)entry.progress + Math.Max(0, amount));
            if (entry.progress >= quest.Goal)
            {
                LastMessage = $"Quest complete: {quest.Title}. Claim its reward.";
                QuestCompleted?.Invoke();
            }
            return true;
        }

        public bool TryClaim(string questId)
        {
            var quest = QuestDefinitions.FirstOrDefault(q => q.Id == questId);
            if (quest == null || !progress.TryGetValue(questId, out var entry) || !entry.accepted || entry.claimed || entry.progress < quest.Goal)
                return false;

            var rewards = ResolveItems(quest.ItemRewards.Concat(quest.IsActFinal ? quest.ActItemRewards : Array.Empty<QuestItemReward>()));
            if (rewards.Count != quest.ItemRewards.Count + (quest.IsActFinal ? quest.ActItemRewards.Count : 0))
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

            entry.claimed = true;
            awardGold?.Invoke((long)quest.GoldReward + (quest.IsActFinal ? quest.ActGoldReward : 0));
            skills?.AddXp(entry.rewardStyle ?? quest.XpSkillId, quest.XpReward);
            if (quest.IsActFinal) skills?.AddXp(quest.ActXpSkillId, quest.ActXpReward);
            foreach (var reward in rewards) inventory.Add(reward.item.Id, reward.quantity);
            string claimed = quest.IsActFinal ? EndingOf(quest) : $"Rewards claimed for {quest.Title}.";
            if (quest.IsActFinal) ActNews = quest.ActNumber;
            LastMessage = TakeNext() is { } next ? $"{claimed} New quest: {next.Title}." : claimed;
            Changed?.Invoke();
            return true;
        }

        public IReadOnlyList<(ItemDefinition item, long quantity)> GetResolvedRewards(QuestDefinition quest, bool includeActReward = true) =>
            ResolveItems((quest?.ItemRewards ?? Array.Empty<QuestItemReward>())
                .Concat(includeActReward && quest?.IsActFinal == true ? quest.ActItemRewards : Array.Empty<QuestItemReward>()));

        private List<(ItemDefinition item, long quantity)> ResolveItems(IEnumerable<QuestItemReward> itemRewards)
        {
            var resolved = new List<(ItemDefinition item, long quantity)>();
            foreach (var reward in itemRewards ?? Array.Empty<QuestItemReward>())
            {
                ItemDefinition item = null;
                foreach (var itemId in reward.ItemIds)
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

        private bool IsActOpen(QuestDefinition quest)
        {
            if (quest.ActNumber == 1) return true;
            var previousFinal = QuestDefinitions.FirstOrDefault(q => q.ActNumber == quest.ActNumber - 1 && q.IsActFinal);
            return previousFinal != null && IsClaimed(previousFinal.Id);
        }

        private bool PrerequisiteClaimed(QuestDefinition quest) =>
            string.IsNullOrEmpty(quest.PrerequisiteQuestId) || IsClaimed(quest.PrerequisiteQuestId);

        // Its goal is reached and only the reward waits.
        private bool IsDone(QuestDefinition quest) => progress.TryGetValue(quest.Id, out var state) && !state.claimed && state.progress >= quest.Goal;

        private bool IsClaimed(string questId) => progress.TryGetValue(questId ?? "", out var state) && state.claimed;

        public void Restore(IEnumerable<QuestProgressEntry> entries)
        {
            progress.Clear();
            RestoreProgress(entries);
            waitsForLevel = ActiveCount == 0 ? WaitingForLevel?.Id : null;
        }

        private void RestoreProgress(IEnumerable<QuestProgressEntry> entries)
        {
            if (entries == null) return;
            foreach (var saved in entries)
            {
                var quest = QuestDefinitions.FirstOrDefault(q => q.Id == saved?.id);
                if (quest == null || (!saved.accepted && !saved.claimed)) continue;
                progress[quest.Id] = new QuestProgressEntry
                {
                    id = quest.Id,
                    progress = Math.Clamp(saved.progress, 0, quest.Goal),
                    accepted = true,
                    rewardStyle = saved.rewardStyle == "magic" || saved.rewardStyle == "ranged" || saved.rewardStyle == "melee" ? saved.rewardStyle : null,
                    claimed = saved.claimed
                };
            }
        }

        /// <summary>Gold for a boss contract: about an hour of fighting at its level (some 110 kills), so it matters but draws nothing new.</summary>
        /// <summary>
        /// Experience for an Act 3 boss contract: the old level squared times 20, or from level 30 on about 12 minutes of fighting at that
        /// level (measured combat XP an hour: 96,000 at 30, 285,000 at 45, 837,000 at 60, 3.9 million at 75, 13.7 million at 90),
        /// whichever is more. The curve grows 8.45% a level, which follows those measurements.
        /// </summary>
        public static int Act3Xp(int level) => Math.Max(level * level * 20, level < 30 ? 0 : (int)(20000 * Math.Pow(1.0845, level - 30)));

        public static int Act3Gold(int level) => level switch { 30 => 25000, 45 => 40000, 60 => 55000, 75 => 100000, _ => 165000 };

        private static QuestItemReward R(long count, params string[] ids) => new(count, ids);
        private static IReadOnlyList<QuestDefinition> BuildQuests()
        {
            const string act1 = "The Greenwood Promise";
            const string act2 = "The Ironbound Frontier";
            var quests = new List<QuestDefinition>();
            void Add(QuestDefinition quest) => quests.Add(quest);

            Add(new QuestDefinition("quest.woodcutting.first-chips", "A Trail Through the Timber",
                "Work the old pine stand until you have gathered 20 bundles of logs. The quartermaster needs reliable lumber before the road can reopen.",
                QuestObjectiveKind.SkillActions, "woodcutting", 20, 220, "woodcutting", 700, 1, act1, act1, 1));
            Add(new QuestDefinition("quest.mining.first-vein", "The First Vein",
                "Complete 25 mining actions and bring the settlement enough ore to repair its tools.",
                QuestObjectiveKind.SkillActions, "mining", 25, 140, "mining", 850, 1, act1, act1, 2,
                "quest.woodcutting.first-chips", itemRewards: new[] { R(20, "copper_ore") }));
            Add(new QuestDefinition("quest.fishing.cast-and-catch", "Food for the Road",
                "Make 25 catches along the river. A full larder keeps the scouts moving.",
                QuestObjectiveKind.SkillActions, "fishing", 25, 125, "fishing", 800, 1, act1, act1, 3,
                "quest.mining.first-vein", itemRewards: new[] { R(16, "raw_minnow") }));
            Add(new QuestDefinition("quest.herbalism.first-bundle", "The Healer's Satchel",
                "Gather 20 herbalism finds for the camp medic. Keep the plants whole and the roots clean.",
                QuestObjectiveKind.SkillActions, "herbalism", 20, 150, "herbalism", 900, 1, act1, act1, 4,
                "quest.fishing.cast-and-catch", itemRewards: new[] { R(12, "nettle") }));
            Add(new QuestDefinition("quest.farming.first-harvest", "A Plot Worth Keeping",
                "Grow and harvest 10 wheat from your plots. Plant the seeds, then let the field work while you pursue other skills.",
                QuestObjectiveKind.ItemProduced, null, 10, 125, "farming", 650, 1, act1, act1, 5,
                "quest.herbalism.first-bundle", requiredSkillId: "farming", requiredSkillLevel: 1,
                targetItemId: "wheat", itemRewards: new[] { R(18, "wheat_seed"), R(12, "wheat") }));
            Add(new QuestDefinition("quest.cooking.first-supper", "Supper for the Scouts",
                "Cook 18 meals to prepare the expedition's provisions. Each completed cooking action counts toward the order.",
                QuestObjectiveKind.SkillActions, "cooking", 18, 170, "cooking", 1000, 1, act1, act1, 6,
                "quest.farming.first-harvest", requiredSkillId: "cooking", requiredSkillLevel: 5,
                itemRewards: new[] { R(8, "cooked_minnow") }));
            Add(new QuestDefinition("quest.smithing.first-shift", "Iron for the Gate",
                "Smelt 8 iron bars for the gate repairs. You need Smithing level 20 for iron. Mine the ore at Mining level 20 or win it in a fight; the forge takes either. Bars you already have count.",
                QuestObjectiveKind.ItemProduced, null, 8, 240, "smithing", 1500, 1, act1, act1, 7,
                "quest.cooking.first-supper", requiredSkillId: "smithing", requiredSkillLevel: 20,
                targetItemId: "iron_bar", itemRewards: new[] { R(8, "iron_bar") }).WithOwned());
            Add(new QuestDefinition("quest.combat.goblins-at-the-gate", "Goblins at the Gate",
                "Drive off 20 enemies threatening the settlement. Bring a weapon and keep healing potions in your combat loadout.",
                QuestObjectiveKind.EnemyDefeats, null, 20, 300, "melee", 1800, 1, act1, act1, 8,
                "quest.smithing.first-shift", requiredSkillId: "offence", requiredSkillLevel: 8,
                itemRewards: new[] { R(5, "small_health_potion") }));
            Add(new QuestDefinition("quest.act1.last-stand", "The Greenwood Last Stand",
                "The camp is nearly secure. Defeat 45 enemies to rout the raiders and prove you are ready to cross the frontier.",
                QuestObjectiveKind.EnemyDefeats, null, 45, 750, "melee", 3200, 1, act1, act1, 9,
                "quest.combat.goblins-at-the-gate", requiredSkillId: "offence", requiredSkillLevel: 12,
                isActFinal: true, itemRewards: new[] { R(12, "iron_bar"), R(8, "medium_health_potion") },
                actGoldReward: 900, actXpSkillId: "defence", actXpReward: 2200,
                actItemRewards: new[] { R(2, "crystal_shard") }));

            Add(new QuestDefinition("quest.act2.deep-veins", "Below the Old Road",
                "The next frontier needs iron. Complete 40 mining actions to uncover a safer route through the deep seams.",
                QuestObjectiveKind.SkillActions, "mining", 40, 300, "mining", 2200, 2, act2, act2, 1,
                "quest.act1.last-stand", requiredSkillId: "mining", requiredSkillLevel: 20,
                itemRewards: new[] { R(30, "iron_ore") }));
            Add(new QuestDefinition("quest.act2.fertile-ground", "The Frontier's First Field",
                "Grow 15 carrots for the outpost. Your plot keeps producing while your attention is elsewhere.",
                QuestObjectiveKind.ItemProduced, null, 15, 275, "farming", 2000, 2, act2, act2, 2,
                "quest.act2.deep-veins", requiredSkillId: "farming", requiredSkillLevel: 10,
                targetItemId: "carrot", itemRewards: new[] { R(24, "carrot_seed"), R(18, "carrot") }));
            Add(new QuestDefinition("quest.act2.forge-armor", "A Suit of Iron",
                "Forge an iron helmet for the outpost guard. You need Smithing level 21 to forge it, and iron bars to work with. One you already have counts.",
                QuestObjectiveKind.ItemProduced, null, 1, 400, "smithing", 2600, 2, act2, act2, 3,
                "quest.act2.fertile-ground", requiredSkillId: "smithing", requiredSkillLevel: 21,
                targetItemId: "iron_helmet", itemRewards: new[] { R(16, "iron_bar") }).WithOwned());
            Add(new QuestDefinition("quest.act2.potions-for-the-watch", "Bottles Before Battle",
                "Brew 12 small health potions for the frontier watch. You need Alchemy level 15 to brew them. Bottles you already have count.",
                QuestObjectiveKind.ItemProduced, null, 12, 350, "alchemy", 2500, 2, act2, act2, 4,
                "quest.act2.forge-armor", requiredSkillId: "alchemy", requiredSkillLevel: 15,
                targetItemId: "small_health_potion", itemRewards: new[] { R(8, "small_health_potion") }).WithOwned());
            Add(new QuestDefinition("quest.act2.clear-the-highway", "Clear the High Road",
                "Defeat 35 enemies along the highway so the supply wagons can reach the outpost.",
                QuestObjectiveKind.EnemyDefeats, null, 35, 500, "melee", 3000, 2, act2, act2, 5,
                "quest.act2.potions-for-the-watch", requiredSkillId: "offence", requiredSkillLevel: 20,
                itemRewards: new[] { R(10, "large_health_potion"), R(12, "iron_ore") }));
            Add(new QuestDefinition("quest.act2.stormglass-finale", "The Stormglass Warden",
                "Defeat 79 foes, then defeat The Lantern Warden in the Sunken Mine dungeon for your final kill.",
                QuestObjectiveKind.EnemyDefeats, null, 80, 1200, "melee", 6000, 2, act2, act2, 6,
                "quest.act2.clear-the-highway", requiredSkillId: "combat", requiredSkillLevel: 30,
                isActFinal: true, itemRewards: new[] { R(20, "iron_bar"), R(12, "large_health_potion") },
                actGoldReward: 1800, actXpSkillId: "defence", actXpReward: 5000,
                actItemRewards: new[] { R(3, "crystal_shard"), R(1, "moonfang_blade") }));
            string previous = "quest.act2.stormglass-finale";
            int step = 0;
            foreach (var (boss, title, level) in new[] {
                ("kiln_king", "Karn, King of Cinders", 30), ("drowned_crown", "The Drowned Crown", 45),
                ("antler_saint", "The Hollow Hart", 60), ("eclipse_queen", "Veyra, Eclipse Queen", 75),
                ("astral_hydra", "The Astral Hydra", 90) })
            {
                string id = "quest.act3." + boss;
                Add(new QuestDefinition(id, title, level == 90
                    ? "Clear the dungeon by defeating The Astral Hydra. When it falls the last seal breaks, and the summit will not be quiet for long."
                    : $"Clear the dungeon by defeating {title}.",
                    QuestObjectiveKind.EnemyDefeats, null, 1, Act3Gold(level), "melee", Act3Xp(level),
                    3, "The Five Seals", "The Five Seals", ++step, previous, requiredSkillId: "combat",
                    requiredSkillLevel: level, targetEnemyId: boss, isActFinal: step == 5,
                    actXpSkillId: "defence", actXpReward: step == 5 ? 1500000 : 0, // about 15 minutes of Defence XP at level 90
                    actEnding: step == 5 ? "The Five Seals complete! Every seal is broken, but the summit has gone cold and its stars have stopped. A sixth light still burns up there. Act 4 is now open." : null));
                previous = id;
            }
            Act4Quests.Add(quests, previous);
            return quests;
        }
    }
}
