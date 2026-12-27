using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>The ordered list of skills and lookup index for actions, items and gear previews.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Database", fileName = "SkillDatabase")]
    public class SkillDatabase : ScriptableObject
    {
        [SerializeField] private List<SkillDefinition> skills = new();
        [SerializeField] private List<Items.ItemDefinition> catalogItems = new();
        [SerializeField] private List<Items.ItemDefinition> laterItems = new();
        /// <summary>What waits for its pictures (see <see cref="NewWorkGear"/>).</summary>
        internal IReadOnlyList<Items.ItemDefinition> LaterItems => laterItems;
        [System.NonSerialized] private bool builtWithNewWorkGear;
        [SerializeField] private List<CombatAreaDefinition> combatAreas = new();
        [SerializeField] private List<DungeonDefinition> dungeons = new();
        [SerializeField] private Texture2D combatBackdrop;
        [SerializeField] private Texture2D dungeonBackdrop;
        private Dictionary<string, SkillDefinition> skillsById;
        private bool builtWithNewTrees, builtWithNewJewelry, builtWithNewMaces, builtWithNewMauls, builtWithNewAnimals;
        private Dictionary<string, SkillAction> actionsById;
        private Dictionary<string, SkillAction> sourceActionsByItemId;
        private Dictionary<string, Items.ItemDefinition> itemsById;
        private Dictionary<string, List<Items.ItemDefinition>> equipmentBySkill;
        public IReadOnlyList<SkillDefinition> Skills => skills;
        public IReadOnlyList<CombatAreaDefinition> CombatAreas => combatAreas ?? (IReadOnlyList<CombatAreaDefinition>)System.Array.Empty<CombatAreaDefinition>();
        public IReadOnlyList<DungeonDefinition> Dungeons => dungeons ?? (IReadOnlyList<DungeonDefinition>)System.Array.Empty<DungeonDefinition>();
        public Texture2D CombatBackdrop => combatBackdrop;
        public Texture2D DungeonBackdrop => dungeonBackdrop;

        public SkillDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            BuildIndex();
            return skillsById.TryGetValue(id, out var skill) ? skill : null;
        }
        public SkillAction FindAction(string actionId)
        {
            if (string.IsNullOrEmpty(actionId)) return null;
            BuildIndex();
            return actionsById.TryGetValue(actionId, out var action) ? action : null;
        }
        public Items.ItemDefinition FindItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            BuildIndex();
            return itemsById.TryGetValue(itemId, out var item) ? item : null;
        }
        /// <summary>Every item the skills, crops and catalogue know about including combat drops.</summary>
        public IEnumerable<Items.ItemDefinition> AllItems
        {
            get { BuildIndex(); return itemsById.Values; }
        }
        public DungeonDefinition DungeonForChest(string itemId)
        {
            if (!string.IsNullOrEmpty(itemId))
                foreach (var dungeon in Dungeons)
                    if (dungeon?.Chest?.Id == itemId) return dungeon;
            return null;
        }
        public SkillAction FindSourceAction(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            BuildIndex();
            return sourceActionsByItemId.TryGetValue(itemId, out var action) ? action : null;
        }
        /// <summary>Gear made for this skill (Items.ItemDefinition.AnySkill gives the gear any skill can wear).</summary>
        public IEnumerable<Items.ItemDefinition> EquipmentFor(string skillId)
        {
            BuildIndex();
            return equipmentBySkill.TryGetValue(skillId ?? "", out var items) ? items : System.Array.Empty<Items.ItemDefinition>();
        }

        /// <summary>Everything this skill can wear: its own gear, then gear for any skill (rings).</summary>
        public IEnumerable<Items.ItemDefinition> WearableBy(string skillId)
        {
            if (CombatSkills.Contains(skillId))
                return AllItems.Where(item => item.Fits(skillId, item.EquipmentSlot));
            var own = EquipmentFor(skillId);
            return skillId == Items.ItemDefinition.AnySkill || skillId == "combat"
                ? own : own.Concat(EquipmentFor(Items.ItemDefinition.AnySkill));
        }

        /// <summary>Everything that fits this slot for this skill, in the order of AllItems. Kept, for the gear advice asks for it all the time.</summary>
        public IReadOnlyList<Items.ItemDefinition> GearFor(string skillId, Items.EquipmentSlot slot)
        {
            BuildIndex();
            gearBySlot ??= new Dictionary<(string, Items.EquipmentSlot), List<Items.ItemDefinition>>();
            if (!gearBySlot.TryGetValue((skillId ?? "", slot), out var gear))
                gearBySlot[(skillId ?? "", slot)] = gear = itemsById.Values.Where(item => item != null && item.Fits(skillId, slot)).ToList();
            return gear;
        }
        private Dictionary<(string skillId, Items.EquipmentSlot slot), List<Items.ItemDefinition>> gearBySlot;

        /// <summary>The lowest-tier tool of this skill that is good enough for the tier (for "needs a Willow Rod").</summary>
        public Items.ItemDefinition ToolForTier(string skillId, int tier) =>
            tier <= 0 ? null : EquipmentFor(skillId)
                .Where(item => item != null && item.EquipmentSlot == Items.EquipmentSlot.Tool && item.ToolTier >= tier)
                .OrderBy(item => item.ToolTier).ThenBy(item => item.RequiredSkillLevel).FirstOrDefault();

        public IEnumerable<Items.ItemDefinition> HealingItems
        {
            get
            {
                BuildIndex();
                foreach (var item in itemsById.Values)
                    if (item != null && item.HealingAmount > 0) yield return item;
            }
        }

        private void BuildIndex()
        {
            if (skillsById != null && builtWithNewWorkGear == NewWorkGear.IsOn && builtWithNewTrees == NewTrees.IsOn && builtWithNewJewelry == NewJewelry.IsOn && builtWithNewMaces == NewMaces.IsOn && builtWithNewMauls == NewMauls.IsOn && builtWithNewAnimals == NewAnimals.IsOn) return;
            ClearIndex();
            (builtWithNewWorkGear, builtWithNewTrees, builtWithNewJewelry, builtWithNewMaces, builtWithNewMauls, builtWithNewAnimals) = (NewWorkGear.IsOn, NewTrees.IsOn, NewJewelry.IsOn, NewMaces.IsOn, NewMauls.IsOn, NewAnimals.IsOn);
            skillsById = new Dictionary<string, SkillDefinition>();
            actionsById = new Dictionary<string, SkillAction>();
            sourceActionsByItemId = new Dictionary<string, SkillAction>();
            itemsById = new Dictionary<string, Items.ItemDefinition>();
            equipmentBySkill = new Dictionary<string, List<Items.ItemDefinition>>();
            foreach (var area in CombatAreas)
                foreach (var enemy in area.Enemies)
                    foreach (var drop in enemy.Drops) AddItem(drop?.Item, null);
            foreach (var dungeon in Dungeons)
            {
                AddItem(dungeon.Chest, null);
                foreach (var drop in dungeon.ChestDrops) AddItem(drop?.Item, null);
            }
            if (catalogItems != null)
                foreach (var item in catalogItems) if (!NewMauls.Hides(item?.Id)) AddItem(item, null);
            if (NewWorkGear.IsOn)
                foreach (var item in laterItems) AddItem(item, null);
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                if (!string.IsNullOrEmpty(skill.Id)) skillsById.TryAdd(skill.Id, skill);
                foreach (var preview in skill.EquipmentItems) AddItem(preview, skill.Id);
                foreach (var crop in skill.Crops)
                {
                    if (crop == null) continue;
                    AddItem(crop.SeedItem, "farming");
                    AddItem(crop.ProduceItem, "farming");
                }
                foreach (var secret in skill.SecretActions)
                {
                    if (secret == null) continue;
                    actionsById.TryAdd(secret.Id, secret);
                    AddItem(secret.Item, null);
                    if (secret.Item != null) sourceActionsByItemId.TryAdd(secret.Item.Id, secret);
                }
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    if (!string.IsNullOrEmpty(action.Id)) actionsById.TryAdd(action.Id, action);
                    AddItem(action.Item, skill.Id);
                    if (action.Item != null && !string.IsNullOrEmpty(action.Item.Id))
                        sourceActionsByItemId.TryAdd(action.Item.Id, action);
                    foreach (var drop in action.ChanceDrops)
                    {
                        AddItem(drop.item, skill.Id);
                        if (drop.item != null && !string.IsNullOrEmpty(drop.item.Id))
                            sourceActionsByItemId.TryAdd(drop.item.Id, action);
                    }
                    foreach (var drop in action.Byproducts)
                    {
                        AddItem(drop.item, skill.Id);
                        if (drop.item != null && !string.IsNullOrEmpty(drop.item.Id))
                            sourceActionsByItemId.TryAdd(drop.item.Id, action);
                    }
                    foreach (var ingredient in action.Ingredients) AddItem(ingredient.item, null);
                    // A fishing area's catches, for every rod, are its outputs too.
                    foreach (var table in action.RodTables)
                    {
                        if (table?.catches == null) continue;
                        foreach (var entry in table.catches)
                        {
                            if (entry.item == null || string.IsNullOrEmpty(entry.item.Id)) continue;
                            AddItem(entry.item, skill.Id);
                            sourceActionsByItemId.TryAdd(entry.item.Id, action);
                        }
                    }
                }
            }
        }

        private void AddItem(Items.ItemDefinition item, string skillFallback)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return;
            // A chest's loot is known as soon as the chest is (the first time it is seen).
            if (itemsById.TryAdd(item.Id, item))
                foreach (var drop in item.ChestLoot) AddItem(drop.item, null);
            if (!item.IsEquipment) return;
            string owner = string.IsNullOrEmpty(item.EquipmentSkillId) ? skillFallback : item.EquipmentSkillId;
            if (string.IsNullOrEmpty(owner)) return;
            if (!equipmentBySkill.TryGetValue(owner, out var list)) equipmentBySkill[owner] = list = new List<Items.ItemDefinition>();
            if (!list.Contains(item)) list.Add(item);
        }

        private Dictionary<int, List<Items.ItemDefinition>> fishByTier;

        /// <summary>The raw fish of a fillet tier (1 common, 2 fine, 3 prized), cheapest first: the order a recipe uses them in.</summary>
        public IReadOnlyList<Items.ItemDefinition> FishOfTier(int tier)
        {
            BuildIndex();
            if (fishByTier == null)
            {
                fishByTier = new Dictionary<int, List<Items.ItemDefinition>>();
                foreach (var item in itemsById.Values.OrderBy(i => i.BaseValue).ThenBy(i => i.Id, System.StringComparer.Ordinal))
                {
                    if (item.FilletTier <= 0) continue;
                    if (!fishByTier.TryGetValue(item.FilletTier, out var list)) fishByTier[item.FilletTier] = list = new List<Items.ItemDefinition>();
                    list.Add(item);
                }
            }
            return fishByTier.TryGetValue(tier, out var found) ? found : System.Array.Empty<Items.ItemDefinition>();
        }

        /// <summary>How much of an ingredient the bank holds: for "any fish", all the fish of that tier together.</summary>
        public long Count(Items.Inventory inventory, RecipeIngredient need)
        {
            if (need.item == null) return 0;
            if (need.fishTier <= 0) return inventory.Count(need.item.Id);
            long total = 0;
            foreach (var fish in FishOfTier(need.fishTier)) total += inventory.Count(fish.Id);
            return total;
        }

        /// <summary>
        /// How much of an ingredient may be used up: the same, but a locked stack counts as none, since a locked item
        /// is never used up without asking.
        /// </summary>
        public long CountUsable(Items.Inventory inventory, RecipeIngredient need)
        {
            if (need.item == null) return 0;
            if (need.fishTier <= 0) return inventory.IsLocked(need.item.Id) ? 0 : inventory.Count(need.item.Id);
            long total = 0;
            foreach (var fish in FishOfTier(need.fishTier)) if (!inventory.IsLocked(fish.Id)) total += inventory.Count(fish.Id);
            return total;
        }

        /// <summary>The name of an ingredient the bank holds but that is locked, or null.</summary>
        public string LockedIngredient(Items.Inventory inventory, RecipeIngredient need)
        {
            if (need.item == null) return null;
            if (need.fishTier <= 0) return inventory.IsLocked(need.item.Id) && inventory.Count(need.item.Id) > 0 ? need.item.DisplayName : null;
            foreach (var fish in FishOfTier(need.fishTier)) if (inventory.IsLocked(fish.Id) && inventory.Count(fish.Id) > 0) return fish.DisplayName;
            return null;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> of an ingredient out of the bank (the cheapest fish first for "any fish") and
        /// reports each item taken. Returns false and takes nothing if the bank holds too few.
        /// </summary>
        public bool TryTake(Items.Inventory inventory, RecipeIngredient need, long amount, System.Action<string, long> taken = null)
        {
            if (need.item == null || amount <= 0 || CountUsable(inventory, need) < amount) return false;
            if (need.fishTier <= 0)
            {
                if (!inventory.TryRemove(need.item.Id, amount)) return false;
                taken?.Invoke(need.item.Id, amount);
                return true;
            }
            foreach (var fish in FishOfTier(need.fishTier))
            {
                long take = inventory.IsLocked(fish.Id) ? 0 : System.Math.Min(amount, inventory.Count(fish.Id));
                if (take <= 0 || !inventory.TryRemove(fish.Id, take)) continue;
                taken?.Invoke(fish.Id, take);
                amount -= take;
                if (amount == 0) break;
            }
            return amount == 0;
        }

        public void ClearIndex() { fishByTier = null; gearBySlot = null; skillsById = null; actionsById = null; sourceActionsByItemId = null; itemsById = null; equipmentBySkill = null; }
        private void OnEnable() => ClearIndex();
#if UNITY_EDITOR
        private void OnValidate() => ClearIndex();
        public void EditorSetSkills(IEnumerable<SkillDefinition> newSkills) { skills = new List<SkillDefinition>(newSkills); ClearIndex(); }
        public IEnumerable<Items.ItemDefinition> EditorCatalog => catalogItems;
        public void EditorSetCombatContent(IEnumerable<Items.ItemDefinition> items, IEnumerable<CombatAreaDefinition> areas,
            IEnumerable<DungeonDefinition> newDungeons, Texture2D areaBackdrop, Texture2D dungeonBackground)
        {
            catalogItems = new List<Items.ItemDefinition>(items);
            combatAreas = new List<CombatAreaDefinition>(areas);
            dungeons = new List<DungeonDefinition>(newDungeons);
            combatBackdrop = areaBackdrop;
            dungeonBackdrop = dungeonBackground;
            ClearIndex();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
