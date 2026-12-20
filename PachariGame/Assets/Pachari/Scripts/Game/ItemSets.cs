using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A theme of items to find (all logs, a tier of armour, a raid's gear). Finishing it pays gold once.</summary>
    public sealed class ItemSet
    {
        /// <summary>Sets of at least this many items also give a small title.</summary>
        public const int TitleSize = 10;

        public string Id { get; }
        public string Name { get; }
        public int Level { get; }
        public IReadOnlyList<string> ItemIds { get; }
        public long GoldReward => ItemIds.Count * (25 + 10L * Level);
        public string Title => ItemIds.Count >= TitleSize ? Name + " collector" : null;

        public ItemSet(string id, string name, int level, IEnumerable<string> itemIds)
        { Id = id; Name = name; Level = Math.Max(1, level); ItemIds = itemIds.Distinct().ToList(); }
    }

    /// <summary>
    /// Makes the item sets from the game data, so a new log, ore or armour piece joins its set without a list to
    /// keep. Everything a set holds is something a player can get: the tests check each one against the item library.
    /// </summary>
    public static class ItemSetCatalog
    {
        public static List<ItemSet> Build(SkillDatabase database)
        {
            var sets = new List<ItemSet>();
            if (database == null) return sets;
            var levels = SourceLevels(database);
            void Add(string id, string name, IEnumerable<ItemDefinition> items, int level = 0)
            {
                var ids = items.Where(i => i != null).Select(i => i.Id).Distinct().ToList();
                if (ids.Count < 2) return;
                // A set that only repeats a bigger one adds nothing.
                if (sets.Any(s => ids.All(s.ItemIds.Contains) && s.ItemIds.Count >= ids.Count)) return;
                if (level <= 0) level = ids.Max(i => levels.TryGetValue(i, out int l) ? l : 1);
                sets.Add(new ItemSet(id, name, level, ids));
            }

            foreach (var skill in database.Skills.Where(s => s != null))
            {
                if (skill.Group == SkillGroup.Combat) continue;
                var actions = skill.Actions.Where(a => a != null).ToList();
                if (skill.Group == SkillGroup.Gathering) AddGathering(skill, actions, Add);
                else
                    foreach (var group in actions.Where(a => !a.CatchesFromTool && a.Item != null && a.Category != "Armor" && !a.MakesSpecialGear).GroupBy(a => a.Category))
                        Add($"{skill.Id}.{group.Key}", string.IsNullOrEmpty(group.Key) ? skill.DisplayName : $"{skill.DisplayName}: {group.Key}", group.Select(a => a.Item));
            }

            // A tier of armour: every body slot the defence skill wears, at one level (metal, leather and cloth together).
            var worn = new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
            foreach (var tier in database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == "defence" && worn.Contains(i.EquipmentSlot))
                         .GroupBy(i => i.RequiredSkillLevel).OrderBy(g => g.Key))
                Add($"armour.{tier.Key}", $"Level {tier.Key} armour", tier.OrderBy(i => i.Id), tier.Key);

            foreach (var area in database.CombatAreas.Where(a => a != null))
                Add($"drops.{area.Id}", $"Drops of {area.DisplayName}", area.Enemies.Where(e => e != null).SelectMany(e => e.Drops).Select(d => d?.Item), area.RequiredLevel);
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
                Add($"dungeon.{dungeon.Id}", $"Treasure of {dungeon.DisplayName}",
                    dungeon.ChestDrops.Select(d => d?.Item).Prepend(dungeon.Chest).Concat(dungeon.Waves.Where(w => w?.Enemy != null).SelectMany(w => w.Enemy.Drops).Select(d => d?.Item)),
                    dungeon.RecommendedLevel);
            foreach (var boss in RaidCatalog.Bosses)
                Add($"raid.{boss.Id}", $"Raid gear of {boss.Name}", boss.GearIds.Prepend(boss.ShardId).Select(database.FindItem), boss.Level);
            foreach (var set in SkillSets.All.Where(s => !s.IsLegendary))
                Add($"gear.{set.Id}", $"{set.Name} gear", database.AllItems.Where(i => i.GearSetId == set.Id).OrderBy(i => i.Id));
            foreach (string rarity in new[] { "Valuable", "Rare", "Trophy" })
                Add($"rarity.{rarity}", rarity switch { "Valuable" => "Valuables", "Rare" => "Rare finds", _ => "Trophies" },
                    database.AllItems.Where(i => i.Rarity == rarity && i.GearRarity == GearRarity.None).OrderBy(i => i.Id));
            Add("heals", "Everything that heals", database.HealingItems.OrderBy(i => i.HealingAmount));
            return sets;
        }

        private static void AddGathering(SkillDefinition skill, List<SkillAction> actions, Action<string, string, IEnumerable<ItemDefinition>, int> add)
        {
            string name = skill.DisplayName;
            if (skill.Id == "fishing")
            {
                // Every water has its own catch (shallow and deep spots together). Junk is its own small set.
                foreach (var water in actions.Where(a => a.CatchesFromTool).GroupBy(a => a.Id.Replace(".deep", "")).OrderBy(g => g.Min(a => a.RequiredLevel)))
                    add("fishing." + water.Key, "Fish of " + water.First(a => !a.IsDeepSpot).WaterName,
                        water.SelectMany(a => a.RodTables).SelectMany(t => t.catches).Where(c => !c.junk).Select(c => c.item), water.Min(a => a.RequiredLevel));
                var catches = actions.SelectMany(a => a.RodTables).SelectMany(t => t.catches).ToList();
                add("fishing.all", "Every fish", catches.Where(c => !c.junk).Select(c => c.item), 0);
                add("fishing.junk", "Fishing junk", catches.Where(c => c.junk).Select(c => c.item), 0);
                return;
            }
            var main = actions.Where(a => a.Item != null).Select(a => a.Item).ToList();
            if (skill.Id == "mining")
            {
                add("mining.ores", "Ores and stone", main.Where(i => !i.Id.StartsWith("uncut_", StringComparison.Ordinal)), 0);
                add("mining.gems", "Uncut gems", main.Where(i => i.Id.StartsWith("uncut_", StringComparison.Ordinal)), 0);
            }
            else add(skill.Id + ".main", skill.Id == "woodcutting" ? "Logs" : skill.Id == "hunting" ? "Raw game meat" : name + " finds", main, 0);
            add(skill.Id + ".bonus", name + ": bonus finds",
                actions.SelectMany(a => a.ChanceDrops.Select(d => d.item).Concat(a.Byproducts.Select(b => b.item))), 0);
            if (skill.Crops.Count > 0)
            {
                add("farming.crops", "Crops", skill.Crops.Where(c => c != null).Select(c => c.ProduceItem), 0);
                add("farming.seeds", "Seeds", skill.Crops.Where(c => c != null).Select(c => c.SeedItem), 0);
            }
        }

        /// <summary>The lowest level at which each item can be got: from a gather or craft, or the level to wear it.</summary>
        private static Dictionary<string, int> SourceLevels(SkillDatabase database)
        {
            var levels = new Dictionary<string, int>();
            void Note(ItemDefinition item, int level)
            {
                if (item == null) return;
                levels[item.Id] = levels.TryGetValue(item.Id, out int known) ? Math.Min(known, level) : level;
            }
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    Note(action.Item, action.RequiredLevel);
                    foreach (var b in action.Byproducts) Note(b.item, action.RequiredLevel);
                    foreach (var d in action.ChanceDrops) Note(d.item, action.RequiredLevel);
                    foreach (var t in action.RodTables) foreach (var c in t.catches) Note(c.item, action.RequiredLevel);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) { Note(crop.ProduceItem, crop.RequiredLevel); Note(crop.SeedItem, crop.RequiredLevel); }
            }
            foreach (var item in database.AllItems.Where(i => i.IsEquipment && !levels.ContainsKey(i.Id))) levels[item.Id] = item.RequiredSkillLevel;
            return levels;
        }
    }

    /// <summary>
    /// A profile's item sets. Checked about once a second. The first check after a profile opens is quiet: every set
    /// it already finished is paid at once with one summary line. Later, sets finished together share one message.
    /// </summary>
    public sealed class ItemSets
    {
        private readonly GameSession session;
        private readonly Action<long> awardGold;
        private readonly HashSet<string> done = new(StringComparer.Ordinal);
        private bool caughtUp;

        public IReadOnlyList<ItemSet> All { get; }
        public int DoneCount => done.Count;
        public bool IsDone(string id) => done.Contains(id ?? "");
        public IEnumerable<string> Titles => All.Where(s => done.Contains(s.Id) && s.Title != null).Select(s => s.Title);

        /// <summary>Sets finished by one check, with the gold they paid.</summary>
        public event Action<IReadOnlyList<ItemSet>, long> Finished;
        /// <summary>Sets a profile already had when it opened: how many and the gold.</summary>
        public event Action<int, long> CaughtUp;
        public event Action Changed;

        public ItemSets(GameSession session, SkillDatabase database, Action<long> awardGold)
        { this.session = session; this.awardGold = awardGold; All = ItemSetCatalog.Build(database); }

        public ItemSet Find(string id) => All.FirstOrDefault(s => s.Id == id);

        /// <summary>True for an item found at any time, or held or worn now (an old profile may not have it noted).</summary>
        public bool Has(string itemId) =>
            session.Statistics.HasFound(itemId) || session.Inventory.Count(itemId) > 0 || session.Equipment.Wears(itemId);

        // Asked every second for every unfinished set, so plain loops: nothing here may make garbage.
        private bool IsComplete(ItemSet set)
        {
            for (int i = 0; i < set.ItemIds.Count; i++) if (!Has(set.ItemIds[i])) return false;
            return true;
        }

        public int FoundIn(ItemSet set) => set.ItemIds.Count(Has);

        public void Check()
        {
            List<ItemSet> fresh = null;
            for (int i = 0; i < All.Count; i++)
                if (!done.Contains(All[i].Id) && IsComplete(All[i])) (fresh ??= new List<ItemSet>()).Add(All[i]);
            bool quiet = !caughtUp;
            caughtUp = true;
            if (fresh == null) return;
            long gold = 0;
            foreach (var set in fresh)
            {
                done.Add(set.Id);
                gold += set.GoldReward;
                awardGold?.Invoke(set.GoldReward);
            }
            if (quiet) CaughtUp?.Invoke(fresh.Count, gold);
            else Finished?.Invoke(fresh, gold);
            Changed?.Invoke();
        }

        public void Save(SaveData data) => data.itemSetsDone = done.ToList();

        public void Restore(SaveData data)
        {
            done.Clear();
            caughtUp = false;
            if (data?.itemSetsDone == null) return;
            foreach (string id in data.itemSetsDone) if (Find(id) != null) done.Add(id);
        }
    }
}
