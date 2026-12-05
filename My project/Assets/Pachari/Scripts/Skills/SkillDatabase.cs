using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>The list of every skill in the game, in display order.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Database", fileName = "SkillDatabase")]
    public class SkillDatabase : ScriptableObject
    {
        [SerializeField] private List<SkillDefinition> skills = new();

        // Lookups by id, built on first use. The bank asks for every slot's item each time it
        // refreshes, so scanning every skill's actions each time would grow with the content.
        private Dictionary<string, SkillDefinition> skillsById;
        private Dictionary<string, SkillAction> actionsById;
        private Dictionary<string, SkillAction> sourceByItemId;

        public IReadOnlyList<SkillDefinition> Skills => skills;

        public SkillDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            BuildIndex();
            return skillsById.TryGetValue(id, out var skill) ? skill : null;
        }

        /// <summary>Finds an action by id across every skill.</summary>
        public SkillAction FindAction(string actionId)
        {
            if (string.IsNullOrEmpty(actionId)) return null;
            BuildIndex();
            return actionsById.TryGetValue(actionId, out var action) ? action : null;
        }

        /// <summary>The first action that gives this item, or null. Used to look up items and where they come from.</summary>
        public SkillAction FindSourceAction(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            BuildIndex();
            return sourceByItemId.TryGetValue(itemId, out var action) ? action : null;
        }

        public Items.ItemDefinition FindItem(string itemId) => FindSourceAction(itemId)?.Item;

        private void BuildIndex()
        {
            if (skillsById != null) return;
            skillsById = new Dictionary<string, SkillDefinition>();
            actionsById = new Dictionary<string, SkillAction>();
            sourceByItemId = new Dictionary<string, SkillAction>();
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                if (!string.IsNullOrEmpty(skill.Id)) skillsById.TryAdd(skill.Id, skill); // first one wins
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    if (!string.IsNullOrEmpty(action.Id)) actionsById.TryAdd(action.Id, action);
                    if (action.Item != null && !string.IsNullOrEmpty(action.Item.Id))
                        sourceByItemId.TryAdd(action.Item.Id, action);
                }
            }
        }

        /// <summary>Forget the lookups so they are rebuilt from the current skills and actions.</summary>
        public void ClearIndex() => skillsById = null;

        private void OnEnable() => ClearIndex();

#if UNITY_EDITOR
        // Skills or actions edited in the Inspector: rebuild the lookups on next use.
        private void OnValidate() => ClearIndex();

        public void EditorSetSkills(IEnumerable<SkillDefinition> newSkills)
        {
            skills = new List<SkillDefinition>(newSkills);
            ClearIndex();
        }
#endif
    }
}
