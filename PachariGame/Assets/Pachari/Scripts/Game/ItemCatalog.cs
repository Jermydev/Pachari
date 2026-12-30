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
        public const string CombatKey = "combat", ShopKey = "shop", OtherKey = "other", EquipmentKey = "equipment", ReviewKey = "review";
        public static string[] CombatSkillIds => CombatSkills.Ids;

        // Things of somebody the player knows: "Karn's Ember Staff", not "the Karn's Ember Staff".
        private static readonly string[] Owners = { "Ansel's ", "Bram's ", "Bramble's ", "Garrick's ", "Hroth's ", "Idda's ", "Karn's ", "Marla's ", "Tobin's ", "Tock's ", "Veyra's ", "Wren's ", "Ysolde's " };
        private static bool HasOwner(string name) => Array.Exists(Owners, owner => name.StartsWith(owner, StringComparison.Ordinal));

        /// <summary>"an Oak Rod", "a Willow Rod", "Bramble's Moonlit Rod".</summary>
        public static string WithArticle(string name) =>
            string.IsNullOrEmpty(name) || HasOwner(name) ? name : ("AEIOUaeiou".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;

        /// <summary>"the Copper Helmet", "Karn's Ember Staff".</summary>
        public static string WithThe(string name) => string.IsNullOrEmpty(name) || HasOwner(name) ? name : "the " + name;

        /// <summary>A name in the middle of a sentence: "the Lantern Warden", "Galeshriek".</summary>
        public static string InText(string name) => name != null && name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name.Substring(4) : name;

        /// <summary>A dungeon in the middle of a sentence: "the Sunken Mine", "the Hollow Throne", "Ghelbak's Camp", "Spiritwood Hollow".</summary>
        public static string DungeonInText(string name) => string.IsNullOrEmpty(name) || name.StartsWith("Ghelbak's ", StringComparison.Ordinal) || name.EndsWith(" Hollow", StringComparison.Ordinal) || name.EndsWith(" Summit", StringComparison.Ordinal)
            ? name : name.StartsWith("The ", StringComparison.Ordinal) ? InText(name) : "the " + name;

        public static List<CatalogCategory> Build(SkillDatabase database, Texture2D shopIcon = null)
        {
            var categories = new List<CatalogCategory>();
            if (database == null) return categories;

            foreach (var skill in database.Skills)
            {
                if (skill == null || CombatSkillIds.Contains(skill.Id)) continue;
                var category = new CatalogCategory(skill.Id, skill.DisplayName, skill.Icon, skill.Group);
                AddSkillSections(category, skill);
                RemoveRepeats(category);
                categories.Add(category);
            }

            var combatIcon = database.Get("melee")?.Icon;
            var combat = new CatalogCategory(CombatKey, "Combat", combatIcon, SkillGroup.Combat);
            var drops = new CatalogSection("Monster drops");
            foreach (var drop in AreaDrops(database)) AddOnce(drops, drop.Item);
            AddIfAny(combat, drops);
            var dungeon = new CatalogSection("Dungeon rewards");
            foreach (var location in database.Dungeons) if (location.Chest != null) AddOnce(dungeon, location.Chest);
            foreach (var drop in DungeonDrops(database)) AddOnce(dungeon, drop.Item);
            AddIfAny(combat, dungeon);
            var raid = new CatalogSection("Raid rewards");
            foreach (var item in RaidCatalog.RewardItems(database)) AddOnce(raid, item);
            AddIfAny(combat, raid);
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

            var journal = new QuestJournal(null, null, database, null);
            var rewards = new CatalogSection("Quest and act rewards");
            foreach (var quest in journal.Definitions)
                foreach (var reward in journal.GetResolvedRewards(quest))
                    AddOnce(rewards, reward.item, $"Act {quest.ActNumber}");
            var extras = new CatalogCategory(OtherKey, "Quests & chests", rewards.Entries.FirstOrDefault()?.Item.Icon, null);
            AddIfAny(extras, rewards);
            var known = new HashSet<ItemDefinition>(categories.SelectMany(c => c.Items).Concat(extras.Items));
            var loot = new CatalogSection("Chest loot");
            var pending = new Queue<ItemDefinition>(known.Where(i => i.IsChest));
            while (pending.Count > 0)
                foreach (var drop in pending.Dequeue().ChestLoot)
                    if (drop.item != null && drop.chancePercent > 0 && known.Add(drop.item))
                    {
                        AddOnce(loot, drop.item);
                        if (drop.item.IsChest) pending.Enqueue(drop.item);
                    }
            AddIfAny(extras, loot);
            var secrets = new CatalogSection("Secret recipes");
            foreach (var action in database.Skills.Where(s => s != null).SelectMany(s => s.SecretActions).Where(a => a?.Item != null)) { AddOnce(secrets, action.Item); known.Add(action.Item); }
            AddIfAny(extras, secrets);
            foreach (var group in database.AllItems.Where(GearFinds.IsFound).OrderBy(i => i.DisplayName, StringComparer.Ordinal).GroupBy(i => i.GearRarity).OrderBy(g => g.Key))
            {
                var pieces = new CatalogSection($"{GearPerks.RarityName(group.Key)} gear to find");
                foreach (var item in group) { AddOnce(pieces, item); known.Add(item); }
                AddIfAny(extras, pieces);
            }
            categories.Add(extras);

            // Keep crafted gear with its maker as well as in the cross-skill equipment index.
            if (database.FindItem(TravelingMerchant.RelicId) is { } relic) known.Add(relic);
            var gear = database.AllItems.Where(i => i.IsEquipment).OrderBy(i => i.EquipmentSlot)
                .ThenBy(i => i.RequiredSkillLevel).ThenBy(i => i.DisplayName).ToList();
            var equipment = new CatalogCategory(EquipmentKey, "Equipment", gear.FirstOrDefault()?.Icon, null);
            foreach (var group in gear.GroupBy(i => i.IsForAnySkill ? "Any skill" :
                         database.Get(i.EquipmentSkillId)?.DisplayName ?? i.EquipmentSkillId).OrderBy(g => g.Key))
            {
                var section = new CatalogSection(group.Key);
                foreach (var item in group) AddOnce(section, item, item.RequiredSkillLevel <= 1 && item.GearRarity != GearRarity.None ? item.Rarity : $"Lv {item.RequiredSkillLevel}");
                equipment.Sections.Add(section);
            }
            categories.Add(equipment);
            var review = new CatalogCategory(ReviewKey, "Needs review", null, null);
            var ingredients = new HashSet<ItemDefinition>(database.Skills.Where(sk => sk != null)
                .SelectMany(sk => sk.Actions).Where(a => a != null).SelectMany(a => a.Ingredients)
                .SelectMany(i => i.IsAnyFish ? database.FishOfTier(i.fishTier) : new[] { i.item }));
            foreach (var group in database.AllItems.Where(i => !known.Contains(i)).OrderBy(i => i.DisplayName)
                         .GroupBy(i => ingredients.Contains(i) ? "Recipe inputs without a known source" :
                             i.IsEquipment ? "Equipment without a known source" : "Other items without a known source"))
            {
                var section = new CatalogSection(group.Key);
                foreach (var item in group) AddOnce(section, item, "No source");
                review.Sections.Add(section);
            }
#if UNITY_EDITOR
            var outside = new CatalogSection("Assets outside the game database");
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets" }))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (item != null && database.FindItem(item.Id) != item) AddOnce(outside, item, "Unregistered");
            }
            AddIfAny(review, outside);
#endif
            categories.Add(review);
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

        private static void AddSkillSections(CatalogCategory category, SkillDefinition skill)
        {
            var bonus = new CatalogSection("Bonus drops");
            foreach (var group in skill.Actions.Where(a => a != null).OrderBy(a => a.RequiredLevel).GroupBy(a => a.Category))
            {
                var outputs = new CatalogSection(string.IsNullOrEmpty(group.Key) ? skill.DisplayName : group.Key);
                foreach (var action in group)
                {
                    string level = $"Lv {action.RequiredLevel}";
                    if (!action.CatchesFromTool) AddOnce(outputs, action.Item, level);
                    foreach (var table in action.RodTables)
                        foreach (var fish in table.catches) AddOnce(outputs, fish.item, level);
                    foreach (var drop in action.Byproducts) AddOnce(outputs, drop.item, level);
                    foreach (var drop in action.ChanceDrops)
                        if (drop.chancePercent > 0) AddOnce(bonus, drop.item, level);
                }
                AddIfAny(category, outputs);
            }
            AddIfAny(category, bonus);
            var crops = new CatalogSection("Crops");
            foreach (var crop in skill.Crops.Where(c => c != null).OrderBy(c => c.RequiredLevel))
                AddOnce(crops, crop.ProduceItem, $"Lv {crop.RequiredLevel}");
            AddIfAny(category, crops);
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
                lines.Add($"A ring for either ring slot of any skill. Needs level {item.RequiredSkillLevel} " +
                          "in the skill that wears it.");
            }
            else if (item.IsEquipment)
            {
                var owner = database?.Get(item.EquipmentSkillId);
                string skillName = owner != null ? owner.DisplayName : item.EquipmentSkillId;
                if (item.GearRarity != GearRarity.None)
                {
                    lines.Add($"{item.Rarity} {skillName} gear. " + (item.RequiredSkillLevel > 1 ? $"Needs {(item.WearStyle != null ? item.WearStyleName + " " : "")}level {item.RequiredSkillLevel}." : "Anyone can wear it."));
                    foreach (var part in GearPerks.Of(item)) lines.Add(GearPerks.Sentence(part.perk, part.amount, item.EquipmentSkillId) + ".");
                    if (SkillSets.Of(item) is { } set)
                        foreach (var (pieces, bonus) in set.Steps) lines.Add($"{set.Name}, {pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}.");
                }
                else
                lines.Add($"{skillName} equipment for the {item.EquipmentSlot.ToString().ToLowerInvariant()} slot. " +
                          $"Needs {(item.WearStyle != null ? item.WearStyleName : skillName)} level {item.RequiredSkillLevel}.");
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
                    if (item.GearRarity == GearRarity.None) origins.Add($"Part of the {equipmentSkill.DisplayName} equipment set ({item.EquipmentSlot}).");
                    producers.Add(equipmentSkill.DisplayName);
                }
                foreach (var (place, detail) in GearFinds.PlacesOf(item, database)) origins.Add($"{place}: {detail}");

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

                        if (!action.Ingredients.Any(ingredient => ingredient.Accepts(item))) continue;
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
                                        $"({crop.GrowthHours:0.#} {(crop.GrowthHours == 1 ? "hour" : "hours")} per harvest).");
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
                    combatDrops.Add($"{cleared.DisplayName} · from its boss, every time");
                foreach (var dungeon in database.Dungeons)
                    foreach (var drop in dungeon.ChestDrops.Where(drop => drop?.Item == item))
                        combatDrops.Add($"{dungeon.DisplayName} chest — {drop.ChancePercent}% · {Range(drop)}");
                combatDrops.UnionWith(RaidCatalog.SourcesOf(item));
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
        // The item tooltip names only skills: the skills an item comes from (combat counts as one,
        // and the shop is kept as a place to buy it) and the skills that use it.
        public static List<ItemProvenanceVisualGroup> GetVisualProvenance(ItemDefinition item, SkillDatabase database, QuestJournal quests = null)
        {
            var found = new List<ItemProvenanceVisual>();
            var used = new List<ItemProvenanceVisual>();

            if (item != null && database != null)
            {
                var combatIcon = database.Get("melee")?.Icon;
                void AddSources(ItemDefinition target, string via)
                {
                    foreach (var skill in database.Skills.Where(skill => skill != null))
                    {
                        foreach (var action in skill.Actions.Concat(skill.SecretActions).Where(action => action != null))
                        {
                            bool makes = action.Item == target
                                || action.Byproducts.Any(drop => drop.item == target)
                                || action.ChanceDrops.Any(drop => drop.item == target)
                                || action.RodTables.Any(table => table.catches.Any(c => c.item == target));
                            if (makes) AddVisual(found, skill.Icon, skill.DisplayName, $"{action.DisplayName} · level {action.RequiredLevel}{via}");
                        }
                        foreach (var crop in skill.Crops.Where(crop => crop != null && crop.ProduceItem == target))
                            AddVisual(found, skill.Icon, skill.DisplayName, $"{crop.DisplayName} harvest{via}");
                    }
                    foreach (var (enemy, _) in EnemyDrops(database).Where(entry => entry.Drop.Item == target))
                        AddVisual(found, combatIcon, "Combat", $"Dropped by {InText(enemy.DisplayName)}{via}");
                    foreach (var dungeon in database.Dungeons.Where(d => d.ChestDrops.Any(drop => drop?.Item == target)))
                        AddVisual(found, combatIcon, "Combat", $"{dungeon.DisplayName} chest{via}");
                    if (database.DungeonForChest(target.Id) is { } cleared)
                        AddVisual(found, combatIcon, "Combat", $"Clearing {DungeonInText(cleared.DisplayName)}{via}");
                    foreach (string source in RaidCatalog.SourcesOf(target)) AddVisual(found, combatIcon, "Raids", source + via);
                }

                AddSources(item, "");
                foreach (var (place, detail) in GearFinds.PlacesOf(item, database))
                    AddVisual(found, database.Skills.FirstOrDefault(s => s != null && s.DisplayName == place)?.Icon ?? GearFinds.IconOf(place, database), place, detail);
                // Found inside a chest: named by the skills that chest comes from.
                foreach (var chest in database.AllItems.Where(chest => chest != null && chest.IsChest && chest != item))
                    if (chest.ChestLoot.Any(drop => drop.item == item))
                        AddSources(chest, $" (in {WithArticle(chest.DisplayName)})");
                var offer = ShopCatalog.FindOffer(item.Id, database);
                if (offer != null)
                    AddVisual(found, null, "Shop", $"{offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold.");

                // Gear is used in the skill that equips it; food in combat; a boost in its skill.
                if (item.IsEquipment && database.Get(item.EquipmentSkillId) is { } owner)
                    AddVisual(used, owner.Icon, owner.DisplayName, $"Equipped in {owner.DisplayName}.");
                if (item.IsForAnySkill)
                    AddVisual(used, null, "Any skill", "Worn in any skill's equipment.");
                if (item.HealingAmount > 0)
                    AddVisual(used, combatIcon, "Combat", $"Eaten in combat · heals {item.HealingAmount} HP.");
                if (RaidCatalog.ForShard(item.Id) is { } raid)
                    AddVisual(used, combatIcon, "Raid gear", $"{RaidCatalog.ShardsForGear} make a piece of {InText(raid.Name)}'s gear. Select them in the bank.");
                if (item.HasSkillBuff && database.Get(item.SkillBuffSkillId) is { } boosted)
                    AddVisual(used, boosted.Icon, boosted.DisplayName, $"Boosts {boosted.DisplayName} for {GameSession.MealMinutesText(item)}.");
                if (BrewCatalog.Of(item.Id) is { } brew)
                    foreach (string id in brew.Effect == BrewEffect.Rule || brew.Effect == BrewEffect.Skin ? new[] { "" } : brew.For.ToArray())
                        AddVisual(used, database.Get(id)?.Icon ?? combatIcon, database.Get(id)?.DisplayName ?? "Combat", $"Drunk from the bank · {brew.Line}");
                foreach (var skill in database.Skills.Where(skill => skill != null))
                {
                    foreach (var action in skill.Actions.Where(action => action != null && action.Ingredients.Any(i => i.Accepts(item))))
                        AddVisual(used, skill.Icon, skill.DisplayName, $"{action.DisplayName} · level {action.RequiredLevel}");
                    foreach (var crop in skill.Crops.Where(crop => crop != null && crop.SeedItem == item))
                        AddVisual(used, skill.Icon, skill.DisplayName, $"Planted to grow {crop.DisplayName} · level {crop.RequiredLevel}");
                }
                foreach (var (place, detail) in GoodsUses.Of(item.Id, database)) AddVisual(used, null, place, detail);
                var wanting = QuestJournal.QuestsThatWant(item.Id).ToList();
                foreach (var (quest, count) in wanting.Where(w => quests?.IsAhead(w.quest) != true)) AddVisual(used, null, "Quest", $"{quest.Title} needs {count:N0}");
                if (wanting.Any(w => quests?.IsAhead(w.quest) == true)) AddVisual(used, null, "Quest", "The main story asks for it later."); // which quest stays hidden until it opens
            }

            return new List<ItemProvenanceVisualGroup>
            {
                new("Found in", found, "No skill, combat or shop source is configured."),
                new("Used in", used, item != null && item.BaseValue > 0 && !item.IsEquipment &&
                    !item.HasSkillBuff && item.HealingAmount == 0
                        ? $"No skill uses it. Sell at the bank for {item.BaseValue:N0} gold each."
                        : "No skill uses this item."),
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
            if (item.SkillXpBonusPercent > 0) parts.Add(GearPerks.Describe(GearPerk.Xp, item.SkillXpBonusPercent, item.EquipmentSkillId));
            if (item.ActionSpeedBonusPercent > 0) parts.Add($"+{item.ActionSpeedBonusPercent}% speed");
            if (GearPerks.YieldShown(item) is > 0 and var more) parts.Add($"{more}% more items");
            foreach (var perk in item.GearPerks) parts.Add(GearPerks.Sentence(perk.perk, perk.amount, item.EquipmentSkillId));
            if (item.CombatPower > 0) parts.Add($"Power {item.CombatPower}");
            if (item.CombatGuard > 0) parts.Add($"Defense {item.CombatGuard}");
            if (ClassDefence.TextOf(item) is { Length: > 0 } own) parts.Add(own);
            return parts.Count > 0 ? string.Join("  ·  ", parts) : "None";
        }
    }
}
