using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>The ordered list of skills and lookup index for actions, items and gear previews.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Database", fileName = "SkillDatabase")]
    public class SkillDatabase : ScriptableObject
    {
        [SerializeField] private List<SkillDefinition> skills = new();
        private Dictionary<string, SkillDefinition> skillsById;
        private Dictionary<string, SkillAction> actionsById;
        private Dictionary<string, SkillAction> sourceActionsByItemId;
        private Dictionary<string, Items.ItemDefinition> itemsById;
        private Dictionary<string, List<Items.ItemDefinition>> equipmentBySkill;
        public IReadOnlyList<SkillDefinition> Skills => skills;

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
        public SkillAction FindSourceAction(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            BuildIndex();
            return sourceActionsByItemId.TryGetValue(itemId, out var action) ? action : null;
        }
        public IEnumerable<Items.ItemDefinition> EquipmentFor(string skillId)
        {
            BuildIndex();
            return equipmentBySkill.TryGetValue(skillId ?? "", out var items) ? items : System.Array.Empty<Items.ItemDefinition>();
        }

        private void BuildIndex()
        {
            if (skillsById != null) return;
            skillsById = new Dictionary<string, SkillDefinition>();
            actionsById = new Dictionary<string, SkillAction>();
            sourceActionsByItemId = new Dictionary<string, SkillAction>();
            itemsById = new Dictionary<string, Items.ItemDefinition>();
            equipmentBySkill = new Dictionary<string, List<Items.ItemDefinition>>();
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
                    foreach (var ingredient in action.Ingredients) AddItem(ingredient.item, null);
                }
            }
        }

        private void AddItem(Items.ItemDefinition item, string skillFallback)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return;
            itemsById.TryAdd(item.Id, item);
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
#endif
    }
}
