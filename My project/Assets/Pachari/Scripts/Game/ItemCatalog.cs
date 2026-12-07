using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>One item shown in the item catalogue, with an optional short note (level, price).</summary>
    public sealed class CatalogEntry
    {
        public ItemDefinition Item { get; }
        public string Note { get; }
        public ShopOffer Offer { get; }
        public CatalogEntry(ItemDefinition item, string note = null, ShopOffer offer = null)
        {
            Item = item; Note = note ?? ""; Offer = offer;
        }
    }

    public sealed class CatalogSection
    {
        public string Title { get; }
        public List<CatalogEntry> Entries { get; } = new();
        public CatalogSection(string title) { Title = title; }
    }

    /// <summary>A tab of the catalogue: one skill, all combat, the shop, or items found nowhere else.</summary>
    public sealed class CatalogCategory
    {
        public string Key { get; }
        public string Title { get; }
        public Texture2D Icon { get; }
        public SkillGroup? Group { get; }
        public List<CatalogSection> Sections { get; } = new();
        public int Count => Sections.Sum(s => s.Entries.Count);
        public IEnumerable<ItemDefinition> Items => Sections.SelectMany(s => s.Entries).Select(e => e.Item);
        public CatalogCategory(string key, string title, Texture2D icon, SkillGroup? group)
        {
            Key = key; Title = title; Icon = icon; Group = group;
        }
    }

    /// <summary>
    /// Debug item catalogue: lists every item in the game by where it comes from, and describes any
    /// item (its sources, uses, stats) from the game data, so every item and icon can be checked.
    /// </summary>
    public static class ItemCatalog
    {
        public const string CombatKey = "combat", ShopKey = "shop", OtherKey = "other";
        public static readonly string[] CombatSkillIds = { "melee", "ranged", "magic", "defence" };

        public static List<CatalogCategory> Build(SkillDatabase database, Texture2D shopIcon = null)
        {
            var categories = new List<CatalogCategory>();
            if (database == null) return categories;

            foreach (var skill in database.Skills)
            {
                if (skill == null || CombatSkillIds.Contains(skill.Id)) continue;
                var category = new CatalogCategory(skill.Id, skill.DisplayName, skill.Icon, skill.Group);
                AddSkillSections(category, skill, database, null);
                categories.Add(category);
            }

            var combatIcon = database.Get("melee")?.Icon;
            var combat = new CatalogCategory(CombatKey, "Combat", combatIcon, SkillGroup.Combat);
            // Gear per combat skill first, then what monsters and dungeons drop, then anything the
            // combat skills' own actions produce that no drop covers. Each item is listed once.
            foreach (var id in CombatSkillIds)
                if (database.Get(id) is { } skill) AddSkillSections(combat, skill, database, skill.DisplayName, false);
            var drops = new CatalogSection("Monster drops");
            foreach (var drop in AreaDrops(database)) AddOnce(drops, drop.Item);
            AddIfAny(combat, drops);
            var dungeon = new CatalogSection("Dungeon rewards");
            foreach (var drop in DungeonDrops(database)) AddOnce(dungeon, drop.Item);
            AddIfAny(combat, dungeon);
            var combatMade = new CatalogSection("Other combat items");
            foreach (var id in CombatSkillIds)
                foreach (var action in database.Get(id)?.Actions ?? System.Array.Empty<SkillAction>())
                    if (action != null) AddOnce(combatMade, action.Item);
            AddIfAny(combat, combatMade);
            RemoveRepeats(combat);
            categories.Add(combat);

            var shop = new CatalogCategory(ShopKey, "Shop", shopIcon, null);
            foreach (var group in ShopCatalog.GetOffers(database).GroupBy(o => o.Category))
            {
                var section = new CatalogSection(group.Key);
                foreach (var offer in group)
                    section.Entries.Add(new CatalogEntry(offer.Item,
                        offer.UnitsPerPurchase > 1 ? $"{offer.UnitsPerPurchase} · {offer.GoldCost}g" : $"{offer.GoldCost}g", offer));
                shop.Sections.Add(section);
            }
            categories.Add(shop);

            // Anything the skills, combat and shop tabs do not show.
            var shown = new HashSet<ItemDefinition>(categories.SelectMany(c => c.Items));
            var other = new CatalogCategory(OtherKey, "Other", null, null);
            var rest = new CatalogSection("Items not listed under a skill");
            foreach (var item in database.AllItems.OrderBy(i => i.DisplayName))
                if (!shown.Contains(item)) rest.Entries.Add(new CatalogEntry(item));
            if (rest.Entries.Count > 0)
            {
                other.Sections.Add(rest);
                categories.Add(other);
            }
            return categories;
        }

        /// <summary>Keeps each item in the first section that lists it; drops sections left empty.</summary>
        private static void RemoveRepeats(CatalogCategory category)
        {
            var seen = new HashSet<ItemDefinition>();
            foreach (var section in category.Sections)
                section.Entries.RemoveAll(e => !seen.Add(e.Item));
            category.Sections.RemoveAll(s => s.Entries.Count == 0);
        }

        private static void AddSkillSections(CatalogCategory category, SkillDefinition skill, SkillDatabase database,
            string prefix, bool includeActions = true)
        {
            string Title(string name) => prefix == null ? name : $"{prefix} · {name}";
            if (includeActions && skill.Actions.Count > 0)
            {
                // One section per action category (Alchemy: Potions, Health Potions), like the skill's tabs.
                var groups = skill.Actions.Where(a => a != null).GroupBy(a => a.Category).ToList();
                foreach (var group in groups)
                {
                    string name = groups.Count > 1 && !string.IsNullOrEmpty(group.Key) ? group.Key
                        : skill.Group == SkillGroup.Gathering ? "Gathered" : "Made";
                    var made = new CatalogSection(Title(name));
                    foreach (var action in group.OrderBy(a => a.RequiredLevel))
                    {
                        AddOnce(made, action.Item, $"Lv {action.RequiredLevel}");
                        foreach (var drop in action.Byproducts)
                            AddOnce(made, drop.item, $"Lv {action.RequiredLevel}");
                    }
                    AddIfAny(category, made);
                }
            }
            if (skill.Crops.Count > 0)
            {
                var crops = new CatalogSection(Title("Crops"));
                var seeds = new CatalogSection(Title("Seeds"));
                foreach (var crop in skill.Crops.Where(c => c != null).OrderBy(c => c.RequiredLevel))
                {
                    AddOnce(crops, crop.ProduceItem, $"Lv {crop.RequiredLevel}");
                    AddOnce(seeds, crop.SeedItem, $"Lv {crop.RequiredLevel}");
                }
                AddIfAny(category, crops);
                AddIfAny(category, seeds);
            }
            var gear = new CatalogSection(Title("Equipment"));
            foreach (var item in database.EquipmentFor(skill.Id).OrderBy(i => i.EquipmentSlot).ThenBy(i => i.RequiredSkillLevel))
                AddOnce(gear, item, $"Lv {item.RequiredSkillLevel}");
            AddIfAny(category, gear);
        }

        private static void AddOnce(CatalogSection section, ItemDefinition item, string note = null)
        {
            if (item == null || section.Entries.Any(e => e.Item == item)) return;
            section.Entries.Add(new CatalogEntry(item, note));
        }

        private static void AddIfAny(CatalogCategory category, CatalogSection section)
        {
            if (section.Entries.Count > 0) category.Sections.Add(section);
        }

        private static IEnumerable<(CombatEnemyDefinition Enemy, CombatDropDefinition Drop)> EnemyDrops(SkillDatabase database)
        {
            var enemies = database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves).Select(w => w?.Enemy))
                .Where(e => e != null).Distinct();
            foreach (var enemy in enemies)
                foreach (var drop in enemy.Drops)
                    if (drop?.Item != null) yield return (enemy, drop);
        }

        private static IEnumerable<CombatDropDefinition> AreaDrops(SkillDatabase database) =>
            database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e != null).SelectMany(e => e.Drops)
                .Where(d => d?.Item != null);

        private static IEnumerable<CombatDropDefinition> DungeonDrops(SkillDatabase database) =>
            database.Dungeons.SelectMany(d => d.ChestDrops.Concat(d.Waves.Where(w => w?.Enemy != null).SelectMany(w => w.Enemy.Drops)))
                .Where(d => d?.Item != null);

        /// <summary>Where the item comes from and what it is used for, one fact per line.</summary>
        public static string Describe(ItemDefinition item, SkillDatabase database)
        {
            if (item == null) return "";
            var lines = new List<string>();
            if (item.IsForAnySkill)
            {
                lines.Add($"A ring for either ring slot of any skill. Requires level {item.RequiredSkillLevel} " +
                          "in the skill that wears it.");
            }
            else if (item.IsEquipment)
            {
                var owner = database?.Get(item.EquipmentSkillId);
                string skillName = owner != null ? owner.DisplayName : item.EquipmentSkillId;
                lines.Add($"{skillName} equipment for the {item.EquipmentSlot.ToString().ToLowerInvariant()} slot. " +
                          $"Requires {skillName} level {item.RequiredSkillLevel}.");
            }
            if (database == null) return string.Join("\n", lines);

            foreach (var skill in database.Skills.Where(s => s != null))
            {
                foreach (var action in skill.Actions.Where(a => a != null && a.Item == item))
                {
                    string verb = skill.Group == SkillGroup.Gathering ? "Gathered" : "Made";
                    string line = $"{verb} with {skill.DisplayName} at level {action.RequiredLevel} ({action.DisplayName}): " +
                                  $"{action.Quantity} every {action.Duration:0.#}s for {action.Xp:N0} XP";
                    if (action.Ingredients.Count > 0)
                        line += " from " + string.Join(", ", action.Ingredients.Where(i => i.item != null)
                            .Select(i => $"{i.quantity}× {i.item.DisplayName}"));
                    lines.Add(line + ".");
                }
                foreach (var action in skill.Actions.Where(a => a != null && a.Byproducts.Any(d => d.item == item)))
                {
                    int each = action.Byproducts.Where(d => d.item == item).Sum(d => Math.Max(1, d.quantity));
                    lines.Add($"Also gathered with {skill.DisplayName} at level {action.RequiredLevel} ({action.DisplayName}): " +
                              $"{each} every {action.Duration:0.#}s.");
                }
                foreach (var crop in skill.Crops.Where(c => c != null))
                {
                    if (crop.ProduceItem == item)
                        lines.Add($"Grown with {skill.DisplayName} at level {crop.RequiredLevel}: {crop.HarvestQuantity} per " +
                                  $"harvest after {crop.GrowthHours:0.#} hours, {crop.Xp:N0} XP.");
                    if (crop.SeedItem == item)
                        lines.Add($"Plant to grow {crop.DisplayName} ({skill.DisplayName} level {crop.RequiredLevel}, " +
                                  $"{crop.GrowthHours:0.#} hours). Harvests return {crop.SeedReturn} seed(s).");
                }
            }

            var droppedBy = EnemyDrops(database).Where(d => d.Drop.Item == item).ToList();
            foreach (var (enemy, drop) in droppedBy.Take(4))
                lines.Add($"Dropped by {enemy.DisplayName} (level {enemy.Level}{(enemy.IsBoss ? ", boss" : "")}): " +
                          $"{drop.ChancePercent}% for {Range(drop)}.");
            if (droppedBy.Count > 4) lines.Add($"Dropped by {droppedBy.Count - 4} more enemies.");
            foreach (var dungeon in database.Dungeons)
                foreach (var drop in dungeon.ChestDrops.Where(d => d?.Item == item))
                    lines.Add($"Found in the {dungeon.DisplayName} chest: {drop.ChancePercent}% for {Range(drop)}.");

            var offer = ShopCatalog.FindOffer(item.Id, database);
            if (offer != null)
                lines.Add($"Sold in the shop: {offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold.");

            var uses = database.Skills.Where(s => s != null).SelectMany(s => s.Actions)
                .Where(a => a != null && a.Ingredients.Any(i => i.item == item)).ToList();
            if (uses.Count > 0)
                lines.Add("Used in: " + string.Join(", ", uses.Take(5).Select(a => $"{a.DisplayName} ({a.Skill?.DisplayName})")) +
                          (uses.Count > 5 ? $" and {uses.Count - 5} more" : "") + ".");

            if (lines.Count == 0) lines.Add("No source in the game data yet.");
            return string.Join("\n", lines);
        }

        private static string Range(CombatDropDefinition drop) =>
            drop.MaximumQuantity > drop.MinimumQuantity ? $"{drop.MinimumQuantity}–{drop.MaximumQuantity}" : $"{drop.MinimumQuantity}";

        /// <summary>The item's bonuses and combat stats, or "None" for plain items.</summary>
        public static string Stats(ItemDefinition item)
        {
            if (item == null) return "";
            var parts = new List<string>();
            if (item.HealingAmount > 0) parts.Add($"Heals {item.HealingAmount} HP");
            if (item.SkillXpBonusPercent > 0) parts.Add($"+{item.SkillXpBonusPercent}% XP");
            if (item.ActionSpeedBonusPercent > 0) parts.Add($"+{item.ActionSpeedBonusPercent}% speed");
            if (item.YieldBonusPercent > 0) parts.Add($"+{item.YieldBonusPercent}% yield");
            if (item.CombatPower > 0) parts.Add($"Power {item.CombatPower}");
            if (item.CombatGuard > 0) parts.Add($"Guard {item.CombatGuard}");
            return parts.Count > 0 ? string.Join("  ·  ", parts) : "None";
        }
    }
}
