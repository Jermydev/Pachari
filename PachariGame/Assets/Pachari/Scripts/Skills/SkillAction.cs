using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Localization;
using UnityEngine;

namespace Pachari.Skills
{
    [Serializable]
    public struct RecipeIngredient
    {
        public ItemDefinition item;
        [Min(1)] public int quantity;

        public RecipeIngredient(ItemDefinition item, int quantity) { this.item = item; this.quantity = quantity; }
    }

    /// <summary>One thing a skill can do. Actions can consume recipe inputs, grant loot and award combat XP.</summary>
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
        [Tooltip("Ingredients consumed for each completion.")]
        [SerializeField] private List<RecipeIngredient> ingredients = new();
        [Tooltip("Optional second skill trained by this action, such as Defence in a battle.")]
        [SerializeField] private SkillDefinition secondaryXpSkill;
        [SerializeField, Min(0)] private int secondaryXp;
        [Tooltip("Optional tab in the skill's action list, such as Health Potions. When a skill's actions use more than one, the list shows a tab per category.")]
        [SerializeField] private string category;
        [Tooltip("Tool tier needed in the skill's Tool slot (fishing rods); 0 needs no tool.")]
        [SerializeField, Min(0)] private int requiredToolTier;
        [Tooltip("Other items each completion also gives, such as the meat and feathers from a hunt. The equipment yield bonus applies to them too.")]
        [SerializeField] private List<RecipeIngredient> byproducts = new();

        public string Id => id;
        public string Category => category ?? "";
        public string DisplayName => PachariLocalization.Get($"action.{id}", displayName);
        public SkillDefinition Skill => skill;
        public int RequiredLevel => requiredLevel;
        public int RequiredToolTier => Mathf.Max(0, requiredToolTier);
        public float Duration => duration;
        public int Xp => xp;
        public ItemDefinition Item => item;
        public int Quantity => quantity;
        private static readonly RecipeIngredient[] NoIngredients = Array.Empty<RecipeIngredient>();
        public IReadOnlyList<RecipeIngredient> Ingredients => ingredients != null ? (IReadOnlyList<RecipeIngredient>)ingredients : NoIngredients;
        public IReadOnlyList<RecipeIngredient> Byproducts => byproducts != null ? (IReadOnlyList<RecipeIngredient>)byproducts : NoIngredients;
        public SkillDefinition SecondaryXpSkill => secondaryXpSkill;
        public int SecondaryXp => secondaryXp;
        public bool IsUnlocked(PlayerSkills skills) => skill != null && skills.GetLevel(skill.Id) >= requiredLevel;

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, SkillDefinition newSkill, int newRequiredLevel,
            float newDuration, int newXp, ItemDefinition newItem, int newQuantity = 1)
        {
            id = newId; displayName = newName; skill = newSkill; requiredLevel = newRequiredLevel;
            duration = newDuration; xp = newXp; item = newItem; quantity = newQuantity;
            ingredients = new(); secondaryXpSkill = null; secondaryXp = 0;
        }

        public void EditorSetRecipe(IEnumerable<RecipeIngredient> recipe, SkillDefinition secondSkill = null, int secondXp = 0)
        {
            ingredients = new List<RecipeIngredient>(recipe ?? Array.Empty<RecipeIngredient>());
            secondaryXpSkill = secondSkill;
            secondaryXp = Mathf.Max(0, secondXp);
        }

        public void EditorSetCategory(string newCategory) => category = newCategory ?? "";
        public void EditorSetRequiredToolTier(int tier) => requiredToolTier = Mathf.Max(0, tier);

        public void EditorSetByproducts(IEnumerable<RecipeIngredient> drops) =>
            byproducts = new List<RecipeIngredient>(drops ?? Array.Empty<RecipeIngredient>());

        public void EditorSetBalance(int newRequiredLevel, float newDuration, int newXp)
        { requiredLevel = newRequiredLevel; duration = newDuration; xp = newXp; }
#endif
    }
}
