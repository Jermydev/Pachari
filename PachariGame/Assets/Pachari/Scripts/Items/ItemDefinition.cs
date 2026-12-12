using Pachari.Skills;
using Pachari.Localization;
using UnityEngine;

namespace Pachari.Items
{
    // Saves store a slot as its number: add new slots at the end only.
    public enum EquipmentSlot { Helmet, Chest, Legs, Boots, Tool, Accessory, Charm, Potion, Ring1, Ring2 }

    /// <summary>Static data for one bank item, including its optional icon and skill-specific bonuses.</summary>
    [CreateAssetMenu(menuName = "Pachari/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Header("Item details (optional)")]
        [SerializeField] private string rarity;
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Gold value. Used for selling and for the trade fee.")]
        [SerializeField, Min(0)] private int baseValue;
        [Tooltip("32x32 pixel-art icon (Art/Icons/build_icons.py), shown at 2x in the bank.")]
        [SerializeField] private Texture2D icon;
        [Header("Skill equipment (optional)")]
        [SerializeField] private string equipmentSkillId;
        [SerializeField] private EquipmentSlot equipmentSlot;
        [SerializeField, Range(0, 50)] private int skillXpBonusPercent;
        [SerializeField, Range(0, 40)] private int actionSpeedBonusPercent;
        [SerializeField, Range(0, 50)] private int yieldBonusPercent;
        [SerializeField, Min(1)] private int requiredSkillLevel = 1;
        [Tooltip("Tier of a tool such as a fishing rod: actions needing tier N need this tool at N or higher in the Tool slot.")]
        [SerializeField, Min(0)] private int toolTier;
        [Header("Consumable effects")]
        [SerializeField, Min(0)] private int healingAmount;
        [SerializeField] private string skillBuffSkillId;
        [SerializeField, Range(0, 50)] private int skillBuffXpPercent;
        [SerializeField, Range(0, 40)] private int skillBuffActionSpeedPercent;
        [SerializeField, Min(0)] private int skillBuffDurationSeconds;
        [Header("Combat stats (optional)")]
        [SerializeField, Min(0)] private int combatPower;
        [SerializeField, Min(0)] private int combatGuard;

        public string Id => id;
        public string DisplayName => PachariLocalization.Get($"item.{id}", displayName);
        public string Rarity => rarity ?? "";
        public string Description => PachariLocalization.Get($"item.{id}.description", description ?? "");
        public int BaseValue => baseValue;
        public Texture2D Icon => icon;
        public string EquipmentSkillId => equipmentSkillId;
        public EquipmentSlot EquipmentSlot => equipmentSlot;
        public int SkillXpBonusPercent => skillXpBonusPercent;
        public int ActionSpeedBonusPercent => actionSpeedBonusPercent;
        public int YieldBonusPercent => yieldBonusPercent;
        // Existing Gathering/Crafting _kit assets are the level-10 starter sets; combat gear keeps its own requirement.
        public int RequiredSkillLevel => id != null && id.EndsWith("_kit", System.StringComparison.Ordinal) && !IsCombatSkill(equipmentSkillId)
            ? Mathf.Max(10, requiredSkillLevel) : Mathf.Max(1, requiredSkillLevel);
        public int ToolTier => Mathf.Max(0, toolTier);
        public int HealingAmount => Mathf.Max(0, healingAmount);
        public string SkillBuffSkillId => skillBuffSkillId ?? "";
        public int SkillBuffXpPercent => Mathf.Max(0, skillBuffXpPercent);
        public int SkillBuffActionSpeedPercent => Mathf.Max(0, skillBuffActionSpeedPercent);
        public int SkillBuffDurationSeconds => Mathf.Max(0, skillBuffDurationSeconds);
        public bool HasSkillBuff => !string.IsNullOrEmpty(SkillBuffSkillId) && SkillBuffDurationSeconds > 0 &&
                                    (SkillBuffXpPercent > 0 || SkillBuffActionSpeedPercent > 0);
        public int CombatPower => combatPower;
        public int CombatGuard => combatGuard;
        public bool IsEquipment => !string.IsNullOrEmpty(equipmentSkillId);
        /// <summary>Owner of gear that any skill can wear, such as rings.</summary>
        public const string AnySkill = "any";
        public bool IsForAnySkill => equipmentSkillId == AnySkill;
        public static bool IsRingSlot(EquipmentSlot slot) => slot == EquipmentSlot.Ring1 || slot == EquipmentSlot.Ring2;

        // A ring fits either ring slot. Gear for any skill fits every skill's loadout, but not the
        // shared "combat" one (charms, necklaces and potions).
        public bool Fits(string skillId, EquipmentSlot slot) =>
            IsEquipment && !string.IsNullOrEmpty(skillId) &&
            (equipmentSkillId == skillId || (IsForAnySkill && skillId != "combat")) &&
            (equipmentSlot == slot || (IsRingSlot(equipmentSlot) && IsRingSlot(slot)));

        private static bool IsCombatSkill(string skillId) => CombatSkills.Contains(skillId);

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, int newBaseValue)
        {
            id = newId;
            displayName = newName;
            baseValue = newBaseValue;
            equipmentSkillId = "";
            skillXpBonusPercent = actionSpeedBonusPercent = yieldBonusPercent = 0;
            requiredSkillLevel = 1;
            toolTier = 0;
            healingAmount = 0;
            skillBuffSkillId = "";
            skillBuffXpPercent = skillBuffActionSpeedPercent = skillBuffDurationSeconds = 0;
            combatPower = combatGuard = 0;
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
            requiredSkillLevel = 1;
            combatPower = combatGuard = 0;
        }

        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;
        public void EditorSetCombatStats(int power, int guard) { combatPower = Mathf.Max(0, power); combatGuard = Mathf.Max(0, guard); }
        public void EditorSetHealingAmount(int amount) => healingAmount = Mathf.Max(0, amount);
        public void EditorSetRequiredSkillLevel(int level) => requiredSkillLevel = Mathf.Clamp(level, 1, XpTable.MaxLevel);
        public void EditorSetSkillBuff(string skillId, int xpPercent, int actionSpeedPercent, int durationSeconds)
        {
            skillBuffSkillId = skillId ?? "";
            skillBuffXpPercent = Mathf.Clamp(xpPercent, 0, 50);
            skillBuffActionSpeedPercent = Mathf.Clamp(actionSpeedPercent, 0, 40);
            skillBuffDurationSeconds = Mathf.Max(0, durationSeconds);
        }
        public void EditorSetValue(int value) => baseValue = Mathf.Max(0, value);
        public void EditorSetToolTier(int tier) => toolTier = Mathf.Max(0, tier);
#endif
    }
}
