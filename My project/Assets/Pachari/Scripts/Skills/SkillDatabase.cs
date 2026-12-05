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

#if UNITY_EDITOR
        public void EditorSetSkills(IEnumerable<SkillDefinition> newSkills)
        {
            skills = new List<SkillDefinition>(newSkills);
        }
#endif
    }
}
