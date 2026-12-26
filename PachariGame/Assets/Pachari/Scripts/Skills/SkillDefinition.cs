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
        [Tooltip("Finished, but not in the game yet: part of the actions once NewTrees is on.")]
        [SerializeField] private List<SkillAction> laterActions = new();
        [Tooltip("Finished, but not in the game yet: part of the actions once NewJewelry is on.")]
        [SerializeField] private List<SkillAction> laterJewelry = new();
        [Tooltip("Finished, but not in the game yet: part of the actions once NewMaces is on.")]
        [SerializeField] private List<SkillAction> laterMaces = new();
        [SerializeField] private List<ItemDefinition> equipmentItems = new();
        [SerializeField] private List<FarmingCropDefinition> crops = new();

        public string Id => id;
        public string DisplayName => PachariLocalization.Get($"skill.{id}", displayName);
        public SkillGroup Group => group;
        public string Description => PachariLocalization.Get($"skill.{id}.description", description);
        public Texture2D Icon => icon;
        public Texture2D Backdrop => backdrop;
        public IReadOnlyList<SkillAction> Actions
        {
            get
            {
                bool trees = NewTrees.IsOn && LaterActions.Count > 0, jewelry = NewJewelry.IsOn && LaterJewelry.Count > 0, maces = NewMaces.IsOn && LaterMaces.Count > 0;
                if (!trees && !jewelry && !maces) return actions;
                if (withLater == null || builtWith != (trees, jewelry, maces)) (withLater, builtWith) = (WithLater(trees, jewelry, maces), (trees, jewelry, maces));
                return withLater;
            }
        }
        /// <summary>What waits for its pictures (see <see cref="NewTrees"/>).</summary>
        public IReadOnlyList<SkillAction> LaterActions => laterActions ?? (IReadOnlyList<SkillAction>)System.Array.Empty<SkillAction>();
        /// <summary>What waits for its pictures (see <see cref="NewJewelry"/>).</summary>
        internal IReadOnlyList<SkillAction> LaterJewelry => laterJewelry ?? (IReadOnlyList<SkillAction>)System.Array.Empty<SkillAction>();
        /// <summary>What waits for its pictures (see <see cref="NewMaces"/>).</summary>
        internal IReadOnlyList<SkillAction> LaterMaces => laterMaces ?? (IReadOnlyList<SkillAction>)System.Array.Empty<SkillAction>();
        [System.NonSerialized] private List<SkillAction> withLater;
        [System.NonSerialized] private (bool trees, bool jewelry, bool maces) builtWith;
        /// <summary>Hidden recipes, on purpose not part of <see cref="Actions"/>. The database finds them by id.</summary>
        public IReadOnlyList<SkillAction> SecretActions => secretActions ?? (IReadOnlyList<SkillAction>)System.Array.Empty<SkillAction>();
        public IReadOnlyList<ItemDefinition> EquipmentItems => equipmentItems;
        public IReadOnlyList<FarmingCropDefinition> Crops => crops ?? (IReadOnlyList<FarmingCropDefinition>)System.Array.Empty<FarmingCropDefinition>();

        // Each one goes among those of its kind, before the first that needs a higher level.
        private List<SkillAction> WithLater(bool trees, bool jewelry, bool maces)
        {
            var all = new List<SkillAction>(actions);
            var waiting = new List<SkillAction>();
            if (trees) waiting.AddRange(LaterActions);
            if (jewelry) waiting.AddRange(LaterJewelry);
            if (maces) waiting.AddRange(LaterMaces);
            foreach (var later in waiting)
            {
                if (later == null) continue;
                int at = all.FindIndex(a => a != null && a.Category == later.Category && a.RequiredLevel > later.RequiredLevel);
                if (at < 0) at = all.FindLastIndex(a => a != null && a.Category == later.Category) + 1;
                all.Insert(at > 0 ? at : all.Count, later);
            }
            return all;
        }

        private void OnEnable() => withLater = null;

#if UNITY_EDITOR
        private void OnValidate() => withLater = null;
        public void EditorInit(string newId, string newName, SkillGroup newGroup, string newDescription)
        { id = newId; displayName = newName; group = newGroup; description = newDescription; }
        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;
        public void EditorSetBackdrop(Texture2D newBackdrop) => backdrop = newBackdrop;
        public void EditorSetActions(IEnumerable<SkillAction> newActions) { actions = new List<SkillAction>(newActions); withLater = null; }
        public void EditorSetLaterActions(IEnumerable<SkillAction> newActions) { laterActions = new List<SkillAction>(newActions); withLater = null; }
        public void EditorSetLaterMaces(IEnumerable<SkillAction> newActions) { laterMaces = new List<SkillAction>(newActions); withLater = null; }
        public void EditorSetSecretActions(IEnumerable<SkillAction> newActions) => secretActions = new List<SkillAction>(newActions);
        public void EditorSetEquipment(IEnumerable<ItemDefinition> newItems) => equipmentItems = new List<ItemDefinition>(newItems);
        public void EditorSetCrops(IEnumerable<FarmingCropDefinition> newCrops) => crops = new List<FarmingCropDefinition>(newCrops);
#endif
    }
}
