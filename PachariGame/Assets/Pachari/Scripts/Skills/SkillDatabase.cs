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
        [SerializeField] private List<CombatAreaDefinition> combatAreas = new();
        [SerializeField] private List<DungeonDefinition> dungeons = new();
        [SerializeField] private Texture2D combatBackdrop;
        [SerializeField] private Texture2D dungeonBackdrop;
        private Dictionary<string, SkillDefinition> skillsById;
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
        public CombatEnemyDefinition FindEnemy(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId)) return null;
            foreach (var area in CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (enemy != null && enemy.Id == enemyId) return enemy;
            foreach (var dungeon in Dungeons)
                foreach (var wave in dungeon.Waves)
                    if (wave?.Enemy != null && wave.Enemy.Id == enemyId) return wave.Enemy;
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
            if (skillsById != null) return;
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
                foreach (var item in catalogItems) AddItem(item, null);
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

        public void ClearIndex() { skillsById = null; actionsById = null; sourceActionsByItemId = null; itemsById = null; equipmentBySkill = null; }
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
