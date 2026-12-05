using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>The list of every skill in the game, in display order.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Database", fileName = "SkillDatabase")]
    public class SkillDatabase : ScriptableObject
    {
        [SerializeField] private List<SkillDefinition> skills = new();

        public IReadOnlyList<SkillDefinition> Skills => skills;

        public SkillDefinition Get(string id)
        {
            foreach (var skill in skills)
                if (skill != null && skill.Id == id)
                    return skill;
            return null;
        }

        /// <summary>Finds an action by id across every skill.</summary>
        public SkillAction FindAction(string actionId)
        {
            if (string.IsNullOrEmpty(actionId)) return null;
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                foreach (var action in skill.Actions)
                    if (action != null && action.Id == actionId)
                        return action;
            }
            return null;
        }

#if UNITY_EDITOR
        public void EditorSetSkills(IEnumerable<SkillDefinition> newSkills)
        {
            skills = new List<SkillDefinition>(newSkills);
        }
#endif
    }
}
