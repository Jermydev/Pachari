using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>
    /// One thing a skill can do, such as "Mine coal". It unlocks at a level, takes a fixed time,
    /// and each completion gives XP and items.
    /// </summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Action", fileName = "Action")]
    public class SkillAction : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private SkillDefinition skill;
        [SerializeField, Range(XpTable.MinLevel, XpTable.MaxLevel)] private int requiredLevel = 1;
        [Tooltip("Seconds for one completion.")]
        [SerializeField, Min(0.1f)] private float duration = 3f;
        [Tooltip("XP per completion.")]
        [SerializeField, Min(0)] private int xp = 5;
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        public string Id => id;
        public string DisplayName => displayName;
        public SkillDefinition Skill => skill;
        public int RequiredLevel => requiredLevel;
        public float Duration => duration;
        public int Xp => xp;
        public ItemDefinition Item => item;
        public int Quantity => quantity;

        public bool IsUnlocked(PlayerSkills skills) =>
            skill != null && skills.GetLevel(skill.Id) >= requiredLevel;

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, SkillDefinition newSkill, int newRequiredLevel,
            float newDuration, int newXp, ItemDefinition newItem, int newQuantity = 1)
        {
            id = newId;
            displayName = newName;
            skill = newSkill;
            requiredLevel = newRequiredLevel;
            duration = newDuration;
            xp = newXp;
            item = newItem;
            quantity = newQuantity;
        }

        public void EditorSetBalance(int newRequiredLevel, float newDuration, int newXp)
        {
            requiredLevel = newRequiredLevel;
            duration = newDuration;
            xp = newXp;
        }
#endif
    }
}
