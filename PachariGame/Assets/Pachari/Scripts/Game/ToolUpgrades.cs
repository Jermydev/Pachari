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

    /// <summary>One permanent upgrade bought in the shop: a rank of a skill's tools, or one step of the other lines (see SkillUpgradeCatalog).</summary>
    public sealed class ToolUpgrade
    {
        public string Id { get; }
        public string SkillId { get; }
        public string SkillName { get; }
        /// <summary>Which step of its line this is, from 1. The step before it has to be bought first.</summary>
        public int Rank { get; }
        public string DisplayName { get; }
        /// <summary>The skill's level, or the total level for the upgrades that help everything.</summary>
        public int RequiredLevel { get; }
        public long GoldCost { get; }
        public IReadOnlyList<ToolUpgradeCost> Materials { get; }
        public IReadOnlyList<(UpgradeKind kind, int amount)> Effects { get; }
        /// <summary>The id of the step before this one, or null for the first.</summary>
        public string PreviousId => Rank <= 1 ? null : Id.Substring(0, Id.LastIndexOf('.') + 1) + (Rank - 1);
        /// <summary>One of the steps that cost millions: a price of its own, for players who have everything else.</summary>
        public bool IsDear { get; internal set; }
        public bool IsForEverything => SkillId == SkillUpgradeCatalog.Everything;
        /// <summary>One of a skill's four steps of bank space (see BankSpace).</summary>
        public bool IsBankSpace => Effects.Count > 0 && Effects[0].kind == UpgradeKind.BankSlots;
        /// <summary>The name for places that do not show the skill: every skill sells a "Bank Space I".</summary>
        public string FullName => IsBankSpace ? $"{SkillName} {DisplayName}" : DisplayName;
        internal bool IsForGathering => Id.StartsWith("up.all.gather.", StringComparison.Ordinal);

        public string EffectSummary
        {
            get
            {
                string text = string.Join(" · ", Effects.Select(e => SkillUpgradeCatalog.Describe(e.kind, e.amount, SkillId)));
                if (IsForEverything && Effects[0].kind == UpgradeKind.Speed) return (IsForGathering ? "All gathering is " : "All crafting is ") + text;
                return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
            }
        }

        public static string Roman(int rank) => new[] { "", "I", "II", "III", "IV", "V", "VI" }[Math.Clamp(rank, 0, 6)];
        public static string NameOf(string skillName, int rank) => $"{skillName} Tools {Roman(rank)}";

        internal ToolUpgrade(string id, string skillId, string skillName, int rank, string name, int requiredLevel, long gold,
            IReadOnlyList<ToolUpgradeCost> materials, params (UpgradeKind, int)[] effects)
        {
            Id = id; SkillId = skillId; SkillName = skillName; Rank = rank; DisplayName = name;
            RequiredLevel = requiredLevel; GoldCost = gold; Materials = materials ?? Array.Empty<ToolUpgradeCost>(); Effects = effects;
        }
    }

    /// <summary>
    /// Permanent upgrades bought in the shop. Here: the four tool ranks of each gathering and crafting skill, each
    /// adding a little XP, speed and yield for good (like Mastery, which is earned by level; these are bought). The ranks
    /// are a sink for gold and for the monster materials that otherwise can only be sold. SkillUpgradeCatalog adds
    /// the other lines. The catalogue is static; an instance is what one player owns.
    /// </summary>
    public sealed class ToolUpgrades
    {
        public const int XpPerRank = 4, SpeedPerRank = 2, YieldPerRank = 1;
        public const int Ranks = 4;

        private static readonly int[] Levels = { 30, 50, 70, 90 };
        private static readonly long[] Gold = { 72_000, 450_000, 2_200_000, 5_400_000 };
        // But no more than this many hours of what the skill itself earns at that level: without it the last rank was 42 hours
        // of mining and 120 of fishing.
        private static readonly double[] MostHours = { 7.2, 18, 36, 45 };
        private static long PriceOf(string skillId, int rank) =>
            Math.Min(Gold[rank], SkillUpgradeCatalog.Round(MostHours[rank] * SkillUpgradeCatalog.EarningsPerHour(skillId, Levels[rank])));

        // What each rank takes besides gold and a crafted good (see Crafted): one or two kinds of loot, spread over the monster and gem
        // loot that has no other use (the last rank of fishing takes the rare koi). Early ranks use early monsters, later ranks the late ones.
        // Item ids; counts follow in pairs. Dungeon chest items (sigil, coins) stay small: a sigil is about ten chests.
        private static readonly Dictionary<string, (string, int)[][]> Costs = new()
        {
            ["mining"] = Rows(("quartz", 30, "crystal_shard", 10), ("crystal_shard", 30, "uncut_topaz", 15),
                              ("uncut_topaz", 30, "void_essence", 12), ("void_essence", 40, "uncut_topaz", 40)),
            ["woodcutting"] = Rows(("goblin_token", 25, "marsh_wolf_pelt", 10), ("hobgoblin_crest", 20, "dungeon_coins", 20),
                              ("stormglass_shard", 25, "hobgoblin_sigil", 1), ("void_essence", 30, "stormglass_shard", 30)),
            ["fishing"] = Rows(("uncut_jade", 25, "slime_core", 15), ("uncut_amethyst", 15, "stormglass_shard", 12),
                              ("uncut_amethyst", 30, "stormglass_shard", 30), ("void_essence", 35, "comet_koi", 5)),
            ["herbalism"] = Rows(("slime_core", 30, "goblin_token", 15), ("marsh_wolf_pelt", 30, "uncut_amethyst", 12),
                              ("stormglass_shard", 30, "void_essence", 10), ("void_essence", 45, "uncut_amethyst", 40)),
            ["hunting"] = Rows(("bandit_token", 25, "marsh_wolf_pelt", 15), ("cave_troll_hide", 25, "hobgoblin_crest", 15),
                              ("hobgoblin_sigil", 1, "dungeon_coins", 40), ("void_essence", 35, "dungeon_coins", 60)),
            ["farming"] = Rows(("goblin_token", 20, "slime_core", 20), ("dungeon_coins", 25, "marsh_wolf_pelt", 25),
                              ("dungeon_coins", 50, "stormglass_shard", 20), ("stormglass_shard", 45, "void_essence", 30)),
            ["smithing"] = Rows(("hobgoblin_crest", 12, "cave_troll_hide", 10), ("hobgoblin_sigil", 1, "crystal_shard", 25),
                              ("void_essence", 15, "hobgoblin_sigil", 1), ("void_essence", 50, "dungeon_coins", 50)),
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

        // The two late ranks also take something crafted, of the level of the rank: mostly what a crafter makes in the skill itself, and
        // for a gathering skill what somebody working outside needs. So the late crafts are asked for by more than fights.
        private static readonly Dictionary<string, (string, int)[]> Crafted = new()
        {
            ["mining"] = Late("wayfarers_stew", 30, "starmetal_bar", 150),
            ["woodcutting"] = Late("moose_leather_boots", 60, "ironwood_staff", 50),
            ["fishing"] = Late("spidersilk_string", 100, "starsilk_string", 120),
            ["herbalism"] = Late("spidersilk_cloth_shoes", 40, "voidweave_cloth", 150),
            ["hunting"] = Late("cedar_bow", 30, "elderwood_arrows", 1200),
            ["farming"] = Late("cedar_staff", 40, "wyvern_supper", 60),
            ["smithing"] = Late("emerald_necklace", 40, "aetherite_bar", 200),
            ["woodworking"] = Late("cedar_spear", 50, "elderwood_staff", 60),
            ["alchemy"] = Late("grand_health_potion", 300, "divine_health_potion", 250),
            ["leatherworking"] = Late("moose_leather_boots", 60, "phoenix_leather_boots", 100),
            ["weaving"] = Late("stormcaller_codex", 40, "starsilk_cloth_shoes", 60),
            ["cooking"] = Late("wayfarers_stew", 60, "phoenix_supper", 80),
        };
        private const int FirstLateRank = 2;
        private static (string, int)[] Late(string third, int count3, string fourth, int count4) => new[] { (third, count3), (fourth, count4) };

        private static IEnumerable<(string, int)> CostOf(string skillId, (string, int)[][] rows, int rank) =>
            rank < FirstLateRank ? rows[rank] : rows[rank].Append(Crafted[skillId][rank - FirstLateRank]);

        private static (string, int)[][] Rows(params (string a, int na, string b, int nb)[] ranks) =>
            ranks.Select(r => new[] { (r.a, r.na), (r.b, r.nb) }).ToArray();

        private readonly HashSet<string> owned = new(StringComparer.Ordinal);

        // ---- Catalogue ----

        // Built once, and again when the language changes (the names are translated).
        private static (SkillDatabase database, string language) builtFor;
        private static List<ToolUpgrade> built;
        private static Dictionary<string, ToolUpgrade> byId;

        /// <summary>The four tool ranks of one skill, lowest first; empty for combat skills.</summary>
        internal static IEnumerable<ToolUpgrade> ToolRanks(SkillDefinition skill)
        {
            if (skill == null || skill.Group == SkillGroup.Combat || !Costs.TryGetValue(skill.Id, out var rows)) yield break;
            for (int i = 0; i < Ranks; i++)
                yield return new ToolUpgrade($"tools.{skill.Id}.{i + 1}", skill.Id, skill.DisplayName, i + 1, ToolUpgrade.NameOf(skill.DisplayName, i + 1),
                    Levels[i], PriceOf(skill.Id, i), CostOf(skill.Id, rows, i).Select(c => new ToolUpgradeCost(c.Item1, c.Item2)).ToList(),
                    (UpgradeKind.Xp, XpPerRank), (UpgradeKind.Speed, SpeedPerRank), (UpgradeKind.Yield, YieldPerRank));
        }

        /// <summary>Every upgrade in the shop, by skill and level, then the ones for everything.</summary>
        public static IReadOnlyList<ToolUpgrade> All(SkillDatabase database)
        {
            if (database == null) return Array.Empty<ToolUpgrade>();
            string language = database.Skills.Count > 0 && database.Skills[0] != null ? database.Skills[0].DisplayName : "";
            if (built == null || !ReferenceEquals(builtFor.database, database) || builtFor.language != language)
            {
                built = SkillUpgradeCatalog.Build(database);
                byId = built.ToDictionary(u => u.Id, StringComparer.Ordinal);
                builtFor = (database, language);
            }
            return built;
        }

        /// <summary>All upgrades of one skill (or of SkillUpgradeCatalog.Everything), by level.</summary>
        public static IReadOnlyList<ToolUpgrade> ForSkill(SkillDatabase database, string skillId) =>
            All(database).Where(u => u.SkillId == skillId).ToList();

        public static ToolUpgrade Find(SkillDatabase database, string upgradeId) =>
            !string.IsNullOrEmpty(upgradeId) && All(database).Count > 0 && byId.TryGetValue(upgradeId, out var upgrade) ? upgrade : null;

        // ---- What one player owns ----

        // The sums are asked for every frame, so they are kept and only change when something is bought.
        private readonly Dictionary<(string skillId, UpgradeKind kind), int> sums = new();
        private readonly Dictionary<string, int> groupSpeed = new(StringComparer.Ordinal);

        /// <summary>How many tool ranks of a skill are bought (they are bought in order).</summary>
        public int RankOf(string skillId) => owned.Count(id => id.StartsWith($"tools.{skillId}.", StringComparison.Ordinal));
        public bool Owns(string upgradeId) => owned.Contains(upgradeId);
        public int OwnedCount => owned.Count;
        public IEnumerable<string> OwnedIds => owned;

        /// <summary>The sum of one effect over a skill's bought upgrades (without the ones for everything).</summary>
        public int Sum(string skillId, UpgradeKind kind) => sums.TryGetValue((skillId ?? "", kind), out int sum) ? sum : 0;
        /// <summary>The sum of an effect that helps everything.</summary>
        public int SharedSum(UpgradeKind kind) => Sum(SkillUpgradeCatalog.Everything, kind);

        /// <summary>Bank slots from the bank space steps of every skill.</summary>
        public int BankSlots => sums.Where(s => s.Key.kind == UpgradeKind.BankSlots).Sum(s => s.Value);

        public int XpBonusFor(string skillId) => Sum(skillId, UpgradeKind.Xp);
        public int YieldBonusFor(string skillId) => Sum(skillId, UpgradeKind.Yield);
        /// <summary>Faster actions, with the wagon (gathering) or the workbench (crafting) that help every skill of their kind. Never combat.</summary>
        public int SpeedBonusFor(string skillId) =>
            Sum(skillId, UpgradeKind.Speed) + (groupSpeed.TryGetValue(skillId ?? "", out int shared) ? shared : 0);

        /// <summary>Gold from enemies while fighting in a style: its own upgrades, Defence's and the ones for everything.</summary>
        public int EnemyGoldFor(string style) =>
            Sum(style, UpgradeKind.EnemyGold) + Sum("defence", UpgradeKind.EnemyGold) + SharedSum(UpgradeKind.EnemyGold);

        /// <summary>The luck of one action in a gathering or crafting skill.</summary>
        public ActionLuck LuckFor(string skillId) => new()
        {
            DoublePercent = Sum(skillId, UpgradeKind.Double), SavePercent = Sum(skillId, UpgradeKind.Save),
            RarePercent = Sum(skillId, UpgradeKind.RareFinds), SparePercent = Sum(skillId, UpgradeKind.Spare),
            GemPercent = Sum(skillId, UpgradeKind.Gems) / 10f,
        };

        // Potions are drunk at the highest health the belt allows; the player may set it lower again.
        private int potionLimitLess;
        public int PotionLimitMost => Sum("defence", UpgradeKind.PotionLimit);
        /// <summary>How many points of health the belt adds now, after the player's own setting.</summary>
        public int PotionLimit => Math.Max(0, PotionLimitMost - potionLimitLess);
        /// <summary>How far below the belt's highest setting the player put it.</summary>
        public int PotionLimitLess
        {
            get => potionLimitLess;
            set => potionLimitLess = Math.Clamp(value, 0, PotionLimitMost);
        }

        /// <summary>The next upgrade to buy in a skill: the first one not owned, or null when all are bought.</summary>
        public ToolUpgrade NextFor(SkillDatabase database, string skillId) =>
            ForSkill(database, skillId).FirstOrDefault(u => !Owns(u.Id));

        internal void Restore(IEnumerable<string> ids, SkillDatabase database, int potionLimitLess = 0)
        {
            foreach (var id in ids ?? Array.Empty<string>())
                if (Find(database, id) is { } upgrade) Grant(upgrade, database); // an id this build doesn't know is dropped
            PotionLimitLess = potionLimitLess;
        }

        internal void Grant(ToolUpgrade upgrade, SkillDatabase database)
        {
            if (!owned.Add(upgrade.Id)) return;
            foreach (var (kind, amount) in upgrade.Effects)
            {
                if (upgrade.IsForEverything && kind == UpgradeKind.Speed)
                {
                    var group = upgrade.IsForGathering ? SkillGroup.Gathering : SkillGroup.Crafting;
                    foreach (var skill in database.Skills)
                        if (skill != null && skill.Group == group)
                            groupSpeed[skill.Id] = (groupSpeed.TryGetValue(skill.Id, out int now) ? now : 0) + amount;
                }
                else sums[(upgrade.SkillId, kind)] = Sum(upgrade.SkillId, kind) + amount;
            }
        }

        /// <summary>
        /// Everything stopping a purchase, in plain words ("Needs Mining level 30", "12 more Quartz"): empty when it can be bought.
        /// The level is the skill's, or the total level for an upgrade that helps everything.
        /// </summary>
        public List<string> WhatIsMissing(ToolUpgrade upgrade, int level, long gold, Inventory bank, SkillDatabase database, Func<string, long> countToGive = null)
        {
            var missing = new List<string>();
            if (upgrade == null) { missing.Add("Unknown upgrade"); return missing; }
            if (Owns(upgrade.Id)) { missing.Add("Owned"); return missing; }
            if (upgrade.PreviousId != null && !Owns(upgrade.PreviousId)) missing.Add($"Buy {Find(database, upgrade.PreviousId)?.DisplayName} first");
            if (level < upgrade.RequiredLevel) missing.Add($"{upgrade.SkillName} level {upgrade.RequiredLevel}");
            if (gold < upgrade.GoldCost) missing.Add($"{upgrade.GoldCost - gold:N0} more gold");
            foreach (var cost in upgrade.Materials)
            {
                string name = database?.FindItem(cost.ItemId)?.DisplayName ?? cost.ItemId;
                // A locked stack is never used up, so it does not count (and the player is told why).
                if (bank != null && bank.IsLocked(cost.ItemId) && bank.Count(cost.ItemId) > 0) { missing.Add($"{name} is locked"); continue; }
                long short_ = cost.Count - (countToGive != null ? countToGive(cost.ItemId) : bank?.Count(cost.ItemId) ?? 0);
                if (short_ > 0) missing.Add($"{short_:N0} more {name}");
            }
            return missing;
        }
    }
}
