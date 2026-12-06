using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum QuestObjectiveKind { SkillActions, EnemyDefeats }

    public sealed class QuestDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public QuestObjectiveKind Objective { get; }
        public string SkillId { get; }
        public int Goal { get; }
        public int GoldReward { get; }
        public string XpSkillId { get; }
        public int XpReward { get; }

        public QuestDefinition(string id, string title, string description, QuestObjectiveKind objective,
            string skillId, int goal, int goldReward, string xpSkillId, int xpReward)
        {
            Id = id; Title = title; Description = description; Objective = objective; SkillId = skillId;
            Goal = Math.Max(1, goal); GoldReward = Math.Max(0, goldReward); XpSkillId = xpSkillId; XpReward = Math.Max(0, xpReward);
        }
    }

    /// <summary>Small persistent starter quest journal driven by completed actions and combat defeats.</summary>
    public sealed class QuestJournal
    {
        private static readonly IReadOnlyList<QuestDefinition> StarterQuests = new[]
        {
            new QuestDefinition("quest.woodcutting.first-chips", "First Chips", "Complete 5 woodcutting actions.", QuestObjectiveKind.SkillActions, "woodcutting", 5, 45, "woodcutting", 160),
            new QuestDefinition("quest.mining.first-vein", "A Vein of Your Own", "Complete 5 mining actions.", QuestObjectiveKind.SkillActions, "mining", 5, 45, "mining", 160),
            new QuestDefinition("quest.fishing.cast-and-catch", "Cast and Catch", "Complete 5 fishing actions.", QuestObjectiveKind.SkillActions, "fishing", 5, 40, "fishing", 140),
            new QuestDefinition("quest.smithing.first-shift", "A Smith's First Shift", "Complete 3 smithing actions.", QuestObjectiveKind.SkillActions, "smithing", 3, 55, "smithing", 200),
            new QuestDefinition("quest.combat.goblins-at-the-gate", "Goblins at the Gate", "Defeat 3 enemies in combat.", QuestObjectiveKind.EnemyDefeats, null, 3, 65, "melee", 180)
        };

        private readonly Dictionary<string, QuestProgressEntry> progress = new();
        private readonly PlayerSkills skills;
        private readonly Action<long> awardGold;
        public event Action Changed;
        public IReadOnlyList<QuestDefinition> Definitions => StarterQuests;

        public QuestJournal(PlayerSkills skills, Action<long> awardGold)
        { this.skills = skills; this.awardGold = awardGold; }

        public QuestProgressEntry GetProgress(string questId) =>
            progress.TryGetValue(questId ?? "", out var entry) ? entry.Copy() : null;

        public IEnumerable<QuestProgressEntry> AllProgress => progress.Values.Select(entry => entry.Copy()).ToArray();

        public bool TryAccept(string questId)
        {
            if (!StarterQuests.Any(q => q.Id == questId)) return false;
            if (progress.TryGetValue(questId, out var current))
                return current.accepted || current.claimed ? false : AcceptExisting(current);
            progress.Add(questId, new QuestProgressEntry { id = questId, accepted = true });
            Changed?.Invoke();
            return true;
        }

        private bool AcceptExisting(QuestProgressEntry entry)
        {
            entry.accepted = true;
            Changed?.Invoke();
            return true;
        }

        public void RecordAction(SkillAction action, int completions)
        {
            if (action?.Skill == null || completions <= 0) return;
            bool changed = false;
            foreach (var quest in StarterQuests)
                if (quest.Objective == QuestObjectiveKind.SkillActions && quest.SkillId == action.Skill.Id)
                    changed |= Advance(quest, completions);
            if (changed) Changed?.Invoke();
        }

        public void RecordEnemyDefeat(string enemyId)
        {
            bool changed = false;
            foreach (var quest in StarterQuests)
                if (quest.Objective == QuestObjectiveKind.EnemyDefeats)
                    changed |= Advance(quest, 1);
            if (changed) Changed?.Invoke();
        }

        private bool Advance(QuestDefinition quest, int amount)
        {
            if (!progress.TryGetValue(quest.Id, out var entry) || !entry.accepted || entry.claimed || entry.progress >= quest.Goal)
                return false;
            entry.progress = (int)Math.Min(quest.Goal, (long)entry.progress + amount);
            return true;
        }

        public bool TryClaim(string questId)
        {
            var quest = StarterQuests.FirstOrDefault(q => q.Id == questId);
            if (quest == null || !progress.TryGetValue(questId, out var entry) || !entry.accepted || entry.claimed || entry.progress < quest.Goal)
                return false;
            entry.claimed = true;
            awardGold?.Invoke(quest.GoldReward);
            skills?.AddXp(quest.XpSkillId, quest.XpReward);
            Changed?.Invoke();
            return true;
        }

        public void Restore(IEnumerable<QuestProgressEntry> entries)
        {
            progress.Clear();
            if (entries == null) return;
            foreach (var saved in entries)
            {
                var quest = StarterQuests.FirstOrDefault(q => q.Id == saved?.id);
                if (quest == null || (!saved.accepted && !saved.claimed)) continue;
                progress[quest.Id] = new QuestProgressEntry
                {
                    id = quest.Id,
                    progress = Math.Clamp(saved.progress, 0, quest.Goal),
                    accepted = true,
                    claimed = saved.claimed
                };
            }
        }
    }
}
