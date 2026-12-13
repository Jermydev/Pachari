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

    /// <summary>A visible item relationship group used by item detail and hover interfaces.</summary>
    public sealed class ItemProvenanceSection
    {
        public string Title { get; }
        public IReadOnlyList<string> Lines { get; }

        public ItemProvenanceSection(string title, IEnumerable<string> lines)
        {
            Title = title ?? string.Empty;
            Lines = (lines ?? Array.Empty<string>()).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        }
    }

    /// <summary>An icon chip for the compact item hover panel.</summary>
    public sealed class ItemProvenanceVisual
    {
        private readonly List<string> details = new();
        public Texture2D Icon { get; }
        public string Name { get; }
        public IReadOnlyList<string> Details => details;

        public ItemProvenanceVisual(Texture2D icon, string name, string detail)
        {
            Icon = icon;
            Name = name ?? string.Empty;
            AddDetail(detail);
        }

        internal void AddDetail(string detail)
        {
            if (!string.IsNullOrWhiteSpace(detail) && !details.Contains(detail)) details.Add(detail);
        }
    }

    /// <summary>A compact, icon-first item relationship row for the hover panel.</summary>
    public sealed class ItemProvenanceVisualGroup
    {
        public string Title { get; }
        public IReadOnlyList<ItemProvenanceVisual> Entries { get; }
        public string EmptyText { get; }

        public ItemProvenanceVisualGroup(string title, IEnumerable<ItemProvenanceVisual> entries, string emptyText)
        {
            Title = title ?? string.Empty;
            Entries = (entries ?? Array.Empty<ItemProvenanceVisual>()).ToList();
            EmptyText = emptyText ?? string.Empty;
        }
    }

    /// <summary>
    /// Debug item catalogue: lists every item in the game by where it comes from, and describes any
    /// item (its sources, uses, stats) from the game data, so every item and icon can be checked.
    /// </summary>
    public static class ItemCatalog
    {
        public const string CombatKey = "combat", ShopKey = "shop", OtherKey = "other";
        public static string[] CombatSkillIds => CombatSkills.Ids;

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
            foreach (var location in database.Dungeons) if (location.Chest != null) AddOnce(dungeon, location.Chest);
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
            var ingredients = new HashSet<ItemDefinition>(database.Skills.Where(skill => skill != null)
                .SelectMany(skill => skill.Actions).Where(action => action != null)
                .SelectMany(action => action.Ingredients).Select(ingredient => ingredient.item));
            foreach (var group in database.AllItems.Where(item => !shown.Contains(item))
                         .OrderBy(item => item.DisplayName)
                         .GroupBy(item => item.HealingAmount > 0 ? "Healing supplies" :
                             item.HasSkillBuff ? "Skill buffs" : item.IsEquipment ? "Equipment" :
                             ingredients.Contains(item) ? "Crafting ingredients" : "Other materials and valuables"))
            {
                var section = new CatalogSection(group.Key);
                foreach (var item in group) section.Entries.Add(new CatalogEntry(item));
                other.Sections.Add(section);
            }
            if (other.Sections.Count > 0) categories.Add(other);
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
            if (!string.IsNullOrWhiteSpace(item.Description)) lines.Add(item.Description.Trim());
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
            if (database != null)
            {
                foreach (var section in GetProvenance(item, database))
                    lines.Add(section.Title + ":\n" + string.Join("\n", section.Lines));
                var offer = ShopCatalog.FindOffer(item.Id, database);
                if (offer != null) lines.Add($"Shop: {offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold.");
            }
            if (lines.Count == 0) lines.Add("No source in the game data yet.");
            return string.Join("\n", lines);
        }

        /// <summary>
        /// Resolves item origins and uses from the live skill, recipe, enemy, dungeon and shop data.
        /// Skill mastery is level-based and does not consume items, so its materials are not listed here.
        /// </summary>
        public static List<ItemProvenanceSection> GetProvenance(ItemDefinition item, SkillDatabase database)
        {
            if (item == null) return new List<ItemProvenanceSection>();

            var origins = new List<string>();
            var producers = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var craftedFrom = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var upgradeUses = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            if (database != null)
            {
                if (item.IsEquipment && database.Get(item.EquipmentSkillId) is { } equipmentSkill)
                {
                    origins.Add($"Part of the {equipmentSkill.DisplayName} equipment set ({item.EquipmentSlot}).");
                    producers.Add(equipmentSkill.DisplayName);
                }

                foreach (var skill in database.Skills.Where(skill => skill != null))
                {
                    foreach (var action in skill.Actions.Where(action => action != null))
                    {
                        if (action.Item == item)
                        {
                            origins.Add($"{skill.DisplayName}: {action.DisplayName} (level {action.RequiredLevel}).");
                            producers.Add(skill.DisplayName);
                        }
                        foreach (var byproduct in action.Byproducts.Where(drop => drop.item == item))
                        {
                            origins.Add($"{skill.DisplayName}: also produced by {action.DisplayName} (level {action.RequiredLevel}).");
                            producers.Add(skill.DisplayName);
                        }

                        if (!action.Ingredients.Any(ingredient => ingredient.item == item)) continue;
                        string recipeSkill = action.Skill?.DisplayName ?? skill.DisplayName;
                        if (action.Item != null)
                            craftedFrom.Add($"{action.Item.DisplayName} — {recipeSkill} · {action.DisplayName}");
                        foreach (var byproduct in action.Byproducts.Where(drop => drop.item != null))
                            craftedFrom.Add($"{byproduct.item.DisplayName} — {recipeSkill} · {action.DisplayName} (byproduct)");
                    }

                    foreach (var crop in skill.Crops.Where(crop => crop != null))
                    {
                        if (crop.ProduceItem == item)
                        {
                            origins.Add($"{skill.DisplayName}: grown as {crop.DisplayName} at level {crop.RequiredLevel} " +
                                        $"({crop.GrowthHours:0.#} hour(s) per harvest).");
                            producers.Add(skill.DisplayName);
                        }
                        if (crop.SeedItem == item)
                        {
                            origins.Add($"{skill.DisplayName}: used as seed for {crop.DisplayName} (level {crop.RequiredLevel}).");
                            producers.Add(skill.DisplayName);
                        }
                    }
                }

            }

            if (origins.Count == 0) origins.Add("No skill source is configured for this item.");

            var combatDrops = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (database != null)
            {
                foreach (var (enemy, drop) in EnemyDrops(database).Where(entry => entry.Drop.Item == item))
                    combatDrops.Add($"{enemy.DisplayName} (level {enemy.Level}{(enemy.IsBoss ? ", boss" : "")}) — {drop.ChancePercent}% · {Range(drop)}");
                if (database.DungeonForChest(item.Id) is { } cleared)
                    combatDrops.Add($"{cleared.DisplayName} · defeat the final elite · 100%");
                foreach (var dungeon in database.Dungeons)
                    foreach (var drop in dungeon.ChestDrops.Where(drop => drop?.Item == item))
                        combatDrops.Add($"{dungeon.DisplayName} chest — {drop.ChancePercent}% · {Range(drop)}");
            }
            if (combatDrops.Count == 0) combatDrops.Add("Not currently listed as a combat or dungeon drop.");

            var sections = new List<ItemProvenanceSection>
            {
                new("Skill origin", origins),
                new("Combat drops", combatDrops),
                new("Produced by skills", producers.Count > 0
                    ? new[] { string.Join(", ", producers) }
                    : new[] { "No skill production is configured." }),
                new("Permanent upgrades", upgradeUses.Count > 0
                    ? upgradeUses
                    : new[] { "Skill mastery bonuses unlock at level milestones and do not consume items." }),
                new("Crafted from this", craftedFrom.Count > 0
                    ? craftedFrom
                    : new[] { "No recipe currently uses this item as an ingredient." }),
            };

            var offer = ShopCatalog.FindOffer(item.Id, database);
            if (offer != null)
                sections.Add(new ItemProvenanceSection("Shop", new[] { $"{offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold." }));
            return sections;
        }

        /// <summary>Icon-first relationships used by the compact hover card; built from the same game data.</summary>
        public static List<ItemProvenanceVisualGroup> GetVisualProvenance(ItemDefinition item, SkillDatabase database)
        {
            var found = new List<ItemProvenanceVisual>();
            var used = new List<ItemProvenanceVisual>();

            if (item != null && database != null)
            {
                if (item.IsEquipment && database.Get(item.EquipmentSkillId) is { } owner)
                    AddVisual(found, owner.Icon, owner.DisplayName, "Part of this skill's equipment set.");

                foreach (var skill in database.Skills.Where(skill => skill != null))
                {
                    foreach (var action in skill.Actions.Where(action => action != null))
                    {
                        if (action.Item == item)
                        {
                            string detail = $"{skill.DisplayName}: {action.DisplayName} · level {action.RequiredLevel}";
                            AddVisual(found, skill.Icon, skill.DisplayName, detail);
                        }

                        foreach (var byproduct in action.Byproducts.Where(drop => drop.item == item))
                        {
                            string detail = $"{skill.DisplayName}: {action.DisplayName} · level {action.RequiredLevel} (byproduct)";
                            AddVisual(found, skill.Icon, skill.DisplayName, detail);
                        }

                        foreach (var drop in action.ChanceDrops.Where(drop => drop.item == item))
                            AddVisual(found, skill.Icon, skill.DisplayName,
                                $"{skill.DisplayName}: {action.DisplayName} · level {action.RequiredLevel} · {drop.chancePercent:0.#}% chance");

                        // Fishing waters: the first rod tier that catches it there.
                        var firstTable = action.RodTables.FirstOrDefault(table => table.catches.Any(c => c.item == item));
                        if (firstTable != null)
                        {
                            var rod = database.ToolForTier(skill.Id, firstTable.rodTier);
                            AddVisual(found, skill.Icon, skill.DisplayName,
                                $"{skill.DisplayName}: {action.DisplayName} · level {action.RequiredLevel} · {rod?.DisplayName ?? $"tier {firstTable.rodTier} rod"} or better");
                        }

                        if (!action.Ingredients.Any(ingredient => ingredient.item == item)) continue;
                        AddVisual(used, skill.Icon, skill.DisplayName, $"Used by {action.DisplayName} · level {action.RequiredLevel}.");
                        if (action.Item != null)
                            AddVisual(used, action.Item.Icon, action.Item.DisplayName,
                                $"{skill.DisplayName}: {action.DisplayName} · level {action.RequiredLevel}");
                        foreach (var byproduct in action.Byproducts.Where(drop => drop.item != null))
                            AddVisual(used, byproduct.item.Icon, byproduct.item.DisplayName,
                                $"{skill.DisplayName}: {action.DisplayName} (byproduct)");
                    }

                    foreach (var crop in skill.Crops.Where(crop => crop != null))
                    {
                        if (crop.ProduceItem == item)
                        {
                            string detail = $"{skill.DisplayName}: {crop.DisplayName} harvest · {crop.GrowthHours:0.#} hour(s)";
                            AddVisual(found, skill.Icon, skill.DisplayName, detail);
                        }
                        if (crop.SeedItem == item)
                            AddVisual(used, skill.Icon, skill.DisplayName, $"Planted to grow {crop.DisplayName} · level {crop.RequiredLevel}.");
                    }
                }

                foreach (var (enemy, drop) in EnemyDrops(database).Where(entry => entry.Drop.Item == item))
                    AddVisual(found, enemy.Icon, enemy.DisplayName,
                        $"Combat drop · {drop.ChancePercent}% chance · {Range(drop)} per drop{(enemy.IsBoss ? " · boss" : "")}");

                foreach (var dungeon in database.Dungeons)
                    foreach (var drop in dungeon.ChestDrops.Where(drop => drop?.Item == item))
                        AddVisual(found, dungeon.Chest?.Icon, dungeon.Chest?.DisplayName ?? "Dungeon chest",
                            $"{dungeon.DisplayName} · {drop.ChancePercent}% chance · {Range(drop)} per chest");

                foreach (var chest in database.AllItems.Where(chest => chest != null && chest.IsChest))
                    foreach (var drop in chest.ChestLoot.Where(drop => drop.item == item))
                        AddVisual(found, chest.Icon, chest.DisplayName,
                            $"{drop.chancePercent:0.#}% chance per find · {(drop.maximum > drop.minimum ? $"{drop.minimum}–{drop.maximum}" : $"{drop.minimum}")}");
                if (item.IsChest)
                    foreach (var drop in item.ChestLoot.Where(drop => drop.item != null))
                        AddVisual(used, drop.item.Icon, drop.item.DisplayName, $"{drop.chancePercent:0.#}% per find");

                if (database.DungeonForChest(item.Id) is { } cleared)
                {
                    var elite = cleared.Waves.Last().Enemy;
                    AddVisual(found, elite.Icon, elite.DisplayName, $"{cleared.DisplayName} · guaranteed on victory");
                    foreach (var drop in cleared.ChestDrops)
                        AddVisual(used, drop.Item.Icon, drop.Item.DisplayName, $"{drop.ChancePercent}% · {Range(drop)}");
                }
                var offer = ShopCatalog.FindOffer(item.Id, database);
                if (offer != null)
                    AddVisual(found, null, "Shop",
                        $"Shop stock · {offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold.");
            }

            return new List<ItemProvenanceVisualGroup>
            {
                new("Found in", found, "No skill, combat or shop source is configured."),
                new("Used in", used, item != null && item.BaseValue > 0 && !item.IsEquipment &&
                    !item.HasSkillBuff && item.HealingAmount == 0
                        ? $"No recipes. Sell at the bank for {item.BaseValue:N0} gold each."
                        : "No recipe or crop uses this item."),
            };
        }

        private static void AddVisual(List<ItemProvenanceVisual> entries, Texture2D icon, string name, string detail)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var existing = entries.FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing == null) entries.Add(new ItemProvenanceVisual(icon, name, detail));
            else existing.AddDetail(detail);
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
