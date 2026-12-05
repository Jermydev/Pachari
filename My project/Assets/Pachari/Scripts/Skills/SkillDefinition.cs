using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>Static data for one skill. One asset per skill, listed in a <see cref="SkillDatabase"/>.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Definition", fileName = "Skill")]
    public class SkillDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private SkillGroup group;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;
        [Tooltip("What this skill can do, in unlock order (e.g. Mine stone, Mine coal, Mine iron).")]
        [SerializeField] private List<SkillAction> actions = new();

        public string Id => id;
        public string DisplayName => displayName;
        public SkillGroup Group => group;
        public string Description => description;
        public Sprite Icon => icon;
        public IReadOnlyList<SkillAction> Actions => actions;

#if UNITY_EDITOR
        /// <summary>Editor-only setter used by the setup tool that generates the default skills.</summary>
        public void EditorInit(string newId, string newName, SkillGroup newGroup, string newDescription)
        {
            id = newId;
            displayName = newName;
            group = newGroup;
            description = newDescription;
        }

        public void EditorSetActions(IEnumerable<SkillAction> newActions)
        {
            actions = new List<SkillAction>(newActions);
        }
#endif
    }
}
