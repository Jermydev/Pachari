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
        [Tooltip("32x32 pixel-art icon (Art/Icons/build_icons.py), shown at 1x and 2x.")]
        [SerializeField] private Texture2D icon;
        [Tooltip("What this skill can do, in unlock order (e.g. Mine stone, Mine coal, Mine iron).")]
        [SerializeField] private List<SkillAction> actions = new();

        public string Id => id;
        public string DisplayName => displayName;
        public SkillGroup Group => group;
        public string Description => description;
        public Texture2D Icon => icon;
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

        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;

        public void EditorSetActions(IEnumerable<SkillAction> newActions)
        {
            actions = new List<SkillAction>(newActions);
        }
#endif
    }
}
