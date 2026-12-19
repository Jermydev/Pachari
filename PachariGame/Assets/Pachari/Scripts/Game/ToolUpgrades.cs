using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One thing an upgrade costs besides gold.</summary>
    public readonly struct ToolUpgradeCost
    {
        public string ItemId { get; }
        public int Count { get; }
        public ToolUpgradeCost(string itemId, int count) { ItemId = itemId; Count = count; }
    }

    /// <summary>One rank of a skill's permanent tool upgrade, bought in the shop.</summary>
    public sealed class ToolUpgrade
    {
        public string Id { get; }
        public string SkillId { get; }
        public string SkillName { get; }
        public int Rank { get; }
        public string DisplayName { get; }
        public int RequiredLevel { get; }
        public long GoldCost { get; }
        public IReadOnlyList<ToolUpgradeCost> Materials { get; }
        public int XpBonusPercent => ToolUpgrades.XpPerRank;
        public int SpeedBonusPercent => ToolUpgrades.SpeedPerRank;
        public int YieldBonusPercent => ToolUpgrades.YieldPerRank;
        public string EffectSummary => $"+{XpBonusPercent}% XP · +{SpeedBonusPercent}% action speed · +{YieldBonusPercent}% yield";

        public static string NameOf(string skillName, int rank) => $"{skillName} Tools {new[] { "", "I", "II", "III", "IV" }[rank]}";

        internal ToolUpgrade(string skillId, string skillName, int rank, int requiredLevel, long gold, IReadOnlyList<ToolUpgradeCost> materials)
        {
            SkillId = skillId; SkillName = skillName; Rank = rank; RequiredLevel = requiredLevel; GoldCost = gold; Materials = materials;
            Id = $"tools.{skillId}.{rank}";
            DisplayName = NameOf(skillName, rank);
        }
    }

    /// <summary>
    /// Permanent tool upgrades: four ranks for each gathering and crafting skill, each adding a little XP,
    /// speed and yield for good (like Mastery, which is earned by level; these are bought). The ranks are
    /// a sink for gold and for the monster materials that otherwise can only be sold.
    /// The catalogue is static; an instance is one player's ranks.
    /// </summary>
    public sealed class ToolUpgrades
    {
        public const int XpPerRank = 4, SpeedPerRank = 2, YieldPerRank = 1;
        public const int Ranks = 4;

        private static readonly int[] Levels = { 30, 50, 70, 90 };
        private static readonly long[] Gold = { 40_000, 250_000, 1_500_000, 6_000_000 };

        // What each rank takes besides gold: one or two kinds of loot, spread over the monster and gem
        // loot that has no other use. Early ranks use early monsters, later ranks the late ones.
        // Item ids; counts follow in pairs. Dungeon chest items (sigil, coins) stay small: a sigil is 7% of a chest.
        private static readonly Dictionary<string, (string, int)[][]> Costs = new()
        {
            ["mining"] = Rows(("quartz", 30, "crystal_shard", 10), ("crystal_shard", 30, "uncut_topaz", 15),
                              ("uncut_topaz", 30, "void_essence", 12), ("void_essence", 40, "uncut_topaz", 40)),
            ["woodcutting"] = Rows(("goblin_token", 25, "marsh_wolf_pelt", 10), ("hobgoblin_crest", 20, "dungeon_coins", 20),
                              ("stormglass_shard", 25, "hobgoblin_sigil", 3), ("void_essence", 30, "stormglass_shard", 30)),
            ["fishing"] = Rows(("uncut_jade", 25, "slime_core", 15), ("uncut_amethyst", 15, "stormglass_shard", 12),
                              ("uncut_amethyst", 30, "stormglass_shard", 30), ("void_essence", 35, "uncut_topaz", 30)),
            ["herbalism"] = Rows(("slime_core", 30, "goblin_token", 15), ("marsh_wolf_pelt", 30, "uncut_amethyst", 12),
                              ("stormglass_shard", 30, "void_essence", 10), ("void_essence", 45, "uncut_amethyst", 40)),
            ["hunting"] = Rows(("bandit_token", 25, "marsh_wolf_pelt", 15), ("cave_troll_hide", 25, "hobgoblin_crest", 15),
                              ("hobgoblin_sigil", 3, "dungeon_coins", 40), ("void_essence", 35, "dungeon_coins", 60)),
            ["farming"] = Rows(("goblin_token", 20, "slime_core", 20), ("dungeon_coins", 25, "marsh_wolf_pelt", 25),
                              ("dungeon_coins", 50, "stormglass_shard", 20), ("stormglass_shard", 45, "void_essence", 30)),
            ["smithing"] = Rows(("hobgoblin_crest", 12, "cave_troll_hide", 10), ("hobgoblin_sigil", 3, "crystal_shard", 25),
                              ("void_essence", 15, "hobgoblin_sigil", 4), ("void_essence", 50, "dungeon_coins", 50)),
            ["woodworking"] = Rows(("bandit_token", 20, "cave_troll_hide", 12), ("hobgoblin_crest", 25, "stormglass_shard", 10),
                              ("crystal_shard", 40, "stormglass_shard", 25), ("void_essence", 45, "stormglass_shard", 35)),
            ["alchemy"] = Rows(("slime_core", 25, "crystal_shard", 10), ("stormglass_shard", 20, "uncut_amethyst", 15),
                              ("uncut_amethyst", 30, "void_essence", 12), ("void_essence", 40, "uncut_amethyst", 40)),
            ["leatherworking"] = Rows(("marsh_wolf_pelt", 25, "cave_troll_hide", 15), ("cave_troll_hide", 40, "marsh_wolf_pelt", 30),
                              ("stormglass_shard", 30, "dungeon_coins", 40), ("void_essence", 40, "dungeon_coins", 60)),
            ["weaving"] = Rows(("goblin_token", 20, "uncut_jade", 15), ("uncut_topaz", 15, "hobgoblin_crest", 20),
                              ("uncut_topaz", 30, "stormglass_shard", 25), ("void_essence", 35, "uncut_topaz", 35)),
            ["cooking"] = Rows(("bandit_token", 15, "marsh_wolf_pelt", 15), ("dungeon_coins", 30, "stormglass_shard", 12),
                              ("stormglass_shard", 30, "dungeon_coins", 50), ("void_essence", 30, "stormglass_shard", 40)),
        };

        private static (string, int)[][] Rows(params (string a, int na, string b, int nb)[] ranks) =>
            ranks.Select(r => new[] { (r.a, r.na), (r.b, r.nb) }).ToArray();

        private readonly HashSet<string> owned = new(StringComparer.Ordinal);

        // ---- Catalogue ----

        /// <summary>The four ranks of one skill, lowest first; empty for combat skills and unknown ids.</summary>
        public static IReadOnlyList<ToolUpgrade> ForSkill(SkillDatabase database, string skillId)
        {
            var skill = database?.Get(skillId);
            if (skill == null || skill.Group == SkillGroup.Combat || !Costs.TryGetValue(skill.Id, out var rows))
                return Array.Empty<ToolUpgrade>();
            var list = new List<ToolUpgrade>(Ranks);
            for (int i = 0; i < Ranks; i++)
                list.Add(new ToolUpgrade(skill.Id, skill.DisplayName, i + 1, Levels[i], Gold[i],
                    rows[i].Select(c => new ToolUpgradeCost(c.Item1, c.Item2)).ToList()));
            return list;
        }

        public static IEnumerable<ToolUpgrade> All(SkillDatabase database) =>
            database == null ? Enumerable.Empty<ToolUpgrade>()
                : database.Skills.Where(s => s != null).SelectMany(s => ForSkill(database, s.Id));

        public static ToolUpgrade Find(SkillDatabase database, string upgradeId) =>
            string.IsNullOrEmpty(upgradeId) ? null : All(database).FirstOrDefault(u => u.Id == upgradeId);

        // ---- One player's ranks ----

        /// <summary>How many ranks of a skill are bought (they are bought in order).</summary>
        public int RankOf(string skillId) => owned.Count(id => id.StartsWith($"tools.{skillId}.", StringComparison.Ordinal));
        public bool Owns(string upgradeId) => owned.Contains(upgradeId);
        public IEnumerable<string> OwnedIds => owned;
        public int XpBonusFor(string skillId) => RankOf(skillId ?? "") * XpPerRank;
        public int SpeedBonusFor(string skillId) => RankOf(skillId ?? "") * SpeedPerRank;
        public int YieldBonusFor(string skillId) => RankOf(skillId ?? "") * YieldPerRank;

        /// <summary>The next rank to buy in a skill, or null when all four are bought.</summary>
        public ToolUpgrade NextFor(SkillDatabase database, string skillId) =>
            ForSkill(database, skillId).FirstOrDefault(u => !Owns(u.Id));

        internal void Restore(IEnumerable<string> ids, SkillDatabase database)
        {
            if (ids == null) return;
            foreach (var id in ids)
                if (Find(database, id) != null) owned.Add(id); // an id this build doesn't know is dropped
        }

        internal void Grant(string upgradeId) => owned.Add(upgradeId);

        /// <summary>
        /// Everything stopping a purchase, in plain words ("Needs Mining level 30", "12 more Quartz"): empty when it can be bought.
        /// </summary>
        public List<string> WhatIsMissing(ToolUpgrade upgrade, int skillLevel, long gold, Inventory bank, SkillDatabase database)
        {
            var missing = new List<string>();
            if (upgrade == null) { missing.Add("Unknown upgrade"); return missing; }
            if (Owns(upgrade.Id)) { missing.Add("Owned"); return missing; }
            if (upgrade.Rank > 1 && !Owns($"tools.{upgrade.SkillId}.{upgrade.Rank - 1}")) missing.Add($"Buy {ToolUpgrade.NameOf(upgrade.SkillName, upgrade.Rank - 1)} first");
            if (skillLevel < upgrade.RequiredLevel) missing.Add($"{upgrade.SkillName} level {upgrade.RequiredLevel}");
            if (gold < upgrade.GoldCost) missing.Add($"{upgrade.GoldCost - gold:N0} more gold");
            foreach (var cost in upgrade.Materials)
            {
                long short_ = cost.Count - (bank?.Count(cost.ItemId) ?? 0);
                if (short_ > 0) missing.Add($"{short_:N0} more {database?.FindItem(cost.ItemId)?.DisplayName ?? cost.ItemId}");
            }
            return missing;
        }
    }
}
