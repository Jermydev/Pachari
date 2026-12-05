using UnityEngine;

namespace Pachari.Items
{
    public enum EquipmentSlot { Helmet, Chest, Legs, Boots, Tool, Accessory }

    /// <summary>Static data for one bank item, including optional skill-specific equipment bonuses.</summary>
    [CreateAssetMenu(menuName = "Pachari/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Gold value. Used for selling and for the trade fee.")]
        [SerializeField, Min(0)] private int baseValue;
        [SerializeField] private Sprite icon;
        [Header("Skill equipment (optional)")]
        [SerializeField] private string equipmentSkillId;
        [SerializeField] private EquipmentSlot equipmentSlot;
        [SerializeField, Range(0, 50)] private int skillXpBonusPercent;
        [SerializeField, Range(0, 40)] private int actionSpeedBonusPercent;
        [SerializeField, Range(0, 50)] private int yieldBonusPercent;

        public string Id => id;
        public string DisplayName => displayName;
        public int BaseValue => baseValue;
        public Sprite Icon => icon;
        public string EquipmentSkillId => equipmentSkillId;
        public EquipmentSlot EquipmentSlot => equipmentSlot;
        public int SkillXpBonusPercent => skillXpBonusPercent;
        public int ActionSpeedBonusPercent => actionSpeedBonusPercent;
        public int YieldBonusPercent => yieldBonusPercent;
        public bool IsEquipment => !string.IsNullOrEmpty(equipmentSkillId);
        public bool Fits(string skillId, EquipmentSlot slot) => IsEquipment && equipmentSkillId == skillId && equipmentSlot == slot;

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, int newBaseValue)
        {
            id = newId;
            displayName = newName;
            baseValue = newBaseValue;
            equipmentSkillId = "";
            skillXpBonusPercent = actionSpeedBonusPercent = yieldBonusPercent = 0;
        }

        public void EditorInitEquipment(string newId, string newName, int newBaseValue, string skillId,
            EquipmentSlot slot, int xpPercent, int speedPercent, int yieldPercent)
        {
            EditorInit(newId, newName, newBaseValue);
            equipmentSkillId = skillId;
            equipmentSlot = slot;
            skillXpBonusPercent = xpPercent;
            actionSpeedBonusPercent = speedPercent;
            yieldBonusPercent = yieldPercent;
        }
#endif
    }
}
