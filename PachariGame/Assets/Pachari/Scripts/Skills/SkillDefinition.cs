using System.Collections.Generic;
using Pachari.Items;
using Pachari.Localization;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>Static data for one skill and its six-slot skill-specific gear set.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Definition", fileName = "Skill")]
    public class SkillDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private SkillGroup group;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Texture2D icon;
        [SerializeField] private Texture2D backdrop;
        [SerializeField] private List<SkillAction> actions = new();
        [Tooltip("Recipes no list shows until the player has found them (see SecretRecipes).")]
        [SerializeField] private List<SkillAction> secretActions = new();
        [SerializeField] private List<ItemDefinition> equipmentItems = new();
        [SerializeField] private List<FarmingCropDefinition> crops = new();

        public string Id => id;
        public string DisplayName => PachariLocalization.Get($"skill.{id}", displayName);
        public SkillGroup Group => group;
        public string Description => PachariLocalization.Get($"skill.{id}.description", description);
        public Texture2D Icon => icon;
        public Texture2D Backdrop => backdrop;
        public IReadOnlyList<SkillAction> Actions => actions;
        /// <summary>Hidden recipes, on purpose not part of <see cref="Actions"/>. The database finds them by id.</summary>
        public IReadOnlyList<SkillAction> SecretActions => secretActions ?? (IReadOnlyList<SkillAction>)System.Array.Empty<SkillAction>();
        public IReadOnlyList<ItemDefinition> EquipmentItems => equipmentItems;
        public IReadOnlyList<FarmingCropDefinition> Crops => crops ?? (IReadOnlyList<FarmingCropDefinition>)System.Array.Empty<FarmingCropDefinition>();

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, SkillGroup newGroup, string newDescription)
        { id = newId; displayName = newName; group = newGroup; description = newDescription; }
        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;
        public void EditorSetBackdrop(Texture2D newBackdrop) => backdrop = newBackdrop;
        public void EditorSetActions(IEnumerable<SkillAction> newActions) => actions = new List<SkillAction>(newActions);
        public void EditorSetSecretActions(IEnumerable<SkillAction> newActions) => secretActions = new List<SkillAction>(newActions);
        public void EditorSetEquipment(IEnumerable<ItemDefinition> newItems) => equipmentItems = new List<ItemDefinition>(newItems);
        public void EditorSetCrops(IEnumerable<FarmingCropDefinition> newCrops) => crops = new List<FarmingCropDefinition>(newCrops);
#endif
    }
}
