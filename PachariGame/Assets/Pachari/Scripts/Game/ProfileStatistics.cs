using System;
using System.Collections.Generic;
using Pachari.Save;

namespace Pachari.Game
{
    public sealed class SkillStatistics
    {
        private readonly HashSet<string> foundItemIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> monstersFought = new(StringComparer.Ordinal);

        public double OnlineSeconds { get; private set; }
        public double OfflineSeconds { get; private set; }
        public long ActionsCompleted { get; private set; }
        public IReadOnlyCollection<string> FoundItemIds => foundItemIds;
        public IReadOnlyDictionary<string, long> MonstersFought => monstersFought;

        internal void RecordTime(double seconds, bool offline)
        {
            if (offline) OfflineSeconds += seconds;
            else OnlineSeconds += seconds;
        }

        internal void RecordActions(long count) => ActionsCompleted = ProfileStatistics.AddCount(ActionsCompleted, count);
        internal void RecordFound(string itemId) => foundItemIds.Add(itemId);
        internal void RecordMonster(string enemyId, long count) => ProfileStatistics.AddMonster(monstersFought, enemyId, count);

        internal void Restore(SkillStatisticsData data)
        {
            OnlineSeconds = ProfileStatistics.ValidSeconds(data.onlineSeconds);
            OfflineSeconds = ProfileStatistics.ValidSeconds(data.offlineSeconds);
            ActionsCompleted = Math.Max(0, data.actionsCompleted);
            if (data.foundItemIds != null)
                foreach (string id in data.foundItemIds)
                    if (!string.IsNullOrEmpty(id)) RecordFound(ReplacedItems.NameNow(id));
            if (data.monstersFought != null)
                foreach (var entry in data.monstersFought)
                    RecordMonster(entry.id, entry.count);
        }

        internal SkillStatisticsData Save(string skillId) => new()
        {
            skillId = skillId,
            onlineSeconds = OnlineSeconds,
            offlineSeconds = OfflineSeconds,
            actionsCompleted = ActionsCompleted,
            foundItemIds = new List<string>(foundItemIds),
            monstersFought = ProfileStatistics.SaveMonsters(monstersFought)
        };
    }

    /// <summary>Lifetime activity and discoveries for one profile.</summary>
    public sealed class ProfileStatistics
    {
        private static readonly SkillStatistics EmptySkill = new();
        private readonly Dictionary<string, SkillStatistics> skills = new(StringComparer.Ordinal);
        private readonly HashSet<string> foundItemIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> monstersFought = new(StringComparer.Ordinal);

        public double PlaytimeSeconds { get; private set; }
        public IReadOnlyCollection<string> FoundItemIds => foundItemIds;
        public bool HasFound(string itemId) => !string.IsNullOrEmpty(itemId) && foundItemIds.Contains(itemId);
        public IReadOnlyDictionary<string, long> MonstersFought => monstersFought;

        public SkillStatistics ForSkill(string skillId) =>
            !string.IsNullOrEmpty(skillId) && skills.TryGetValue(skillId, out var stats) ? stats : EmptySkill;

        private SkillStatistics RecordFor(string skillId)
        {
            if (!skills.TryGetValue(skillId, out var stats)) skills.Add(skillId, stats = new SkillStatistics());
            return stats;
        }

        internal void RecordPlaytime(double seconds) => PlaytimeSeconds += ValidSeconds(seconds);

        internal void RecordTime(string skillId, double seconds, bool offline)
        {
            if (!string.IsNullOrEmpty(skillId) && ValidSeconds(seconds) > 0) RecordFor(skillId).RecordTime(seconds, offline);
        }

        internal void RecordActions(string skillId, long count)
        {
            if (!string.IsNullOrEmpty(skillId) && count > 0) RecordFor(skillId).RecordActions(count);
        }

        internal void RecordFound(string itemId, string skillId = null)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            foundItemIds.Add(itemId);
            if (!string.IsNullOrEmpty(skillId)) RecordFor(skillId).RecordFound(itemId);
        }

        internal void RecordMonster(string enemyId, string skillId = null, long count = 1)
        {
            if (string.IsNullOrEmpty(enemyId) || count <= 0) return;
            AddMonster(monstersFought, enemyId, count);
            if (!string.IsNullOrEmpty(skillId)) RecordFor(skillId).RecordMonster(enemyId, count);
        }

        internal void Restore(ProfileStatisticsData data)
        {
            if (data == null) return;
            PlaytimeSeconds = ValidSeconds(data.playtimeSeconds);
            if (data.foundItemIds != null)
                foreach (string id in data.foundItemIds) RecordFound(ReplacedItems.NameNow(id));
            if (data.monstersFought != null)
                foreach (var entry in data.monstersFought) RecordMonster(entry.id, count: entry.count);
            if (data.skills == null) return;
            foreach (var saved in data.skills)
            {
                if (saved == null || string.IsNullOrEmpty(saved.skillId) || skills.ContainsKey(saved.skillId)) continue;
                var stats = RecordFor(saved.skillId);
                stats.Restore(saved);
                foundItemIds.UnionWith(stats.FoundItemIds);
            }
        }

        internal ProfileStatisticsData Save()
        {
            var data = new ProfileStatisticsData
            {
                playtimeSeconds = PlaytimeSeconds,
                foundItemIds = new List<string>(foundItemIds),
                monstersFought = SaveMonsters(monstersFought)
            };
            foreach (var pair in skills) data.skills.Add(pair.Value.Save(pair.Key));
            return data;
        }

        internal static double ValidSeconds(double seconds) => seconds > 0 && !double.IsInfinity(seconds) ? seconds : 0;

        internal static long AddCount(long current, long count) => long.MaxValue - current < count ? long.MaxValue : current + count;

        internal static void AddMonster(Dictionary<string, long> records, string enemyId, long count)
        {
            if (string.IsNullOrEmpty(enemyId) || count <= 0) return;
            records.TryGetValue(enemyId, out long previous);
            records[enemyId] = AddCount(previous, count);
        }

        internal static List<ItemCountEntry> SaveMonsters(Dictionary<string, long> records)
        {
            var entries = new List<ItemCountEntry>(records.Count);
            foreach (var pair in records) entries.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            return entries;
        }
    }
}
