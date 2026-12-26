using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// A mace for every metal, made from the sword of that metal: worn at the same level, with the same power, bars, work, XP and price, for one hand. Only the
    /// Smithing level is its own (see CraftLevels). They wait in Smithing's list of later maces (see NewMaces). Safe to run again: it only sets its own items and
    /// recipes, and gives them their pictures as soon as those are there.
    /// </summary>
    public static class MaceGenerator
    {
        private static readonly string[] Metals = { "stone", "copper", "iron", "steel", "silver", "obsidian", "bloodstone", "cobalt", "starmetal", "aetherite", "worldheart" };
        public const string Category = "Maces";

        [MenuItem("Pachari/Refresh Maces")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            database.ClearIndex();
            var smithing = database.Get("smithing");
            smithing.EditorSetLaterMaces(Metals.Select(metal => Forged(database, smithing, metal)).ToList());
            EditorUtility.SetDirty(smithing);
            database.ClearIndex();
        }

        private static SkillAction Forged(SkillDatabase database, SkillDefinition smithing, string metal)
        {
            var recipe = database.FindAction($"smithing.{metal}_sword");
            var sword = recipe.Item;
            // The name goes with the metal: it can change, the id never does. The last metal is called Nightfall now.
            string id = $"{metal}_mace", name = sword.DisplayName.Replace(" Sword", " Mace"), file = $"{char.ToUpperInvariant(metal[0])}{metal.Substring(1)} Mace";
            var mace = GreatswordGenerator.Asset<ItemDefinition>(GreatswordGenerator.GearFolder, file);
            mace.EditorInitEquipment(id, name, sword.BaseValue, "melee", EquipmentSlot.Tool, sword.SkillXpBonusPercent, sword.ActionSpeedBonusPercent, sword.YieldBonusPercent);
            mace.EditorSetRequiredSkillLevel(sword.RequiredSkillLevel);
            mace.EditorSetCombatStats(sword.CombatPower, 0);
            PaintedIcons.Assign(mace);
            EditorUtility.SetDirty(mace);
            var forge = GreatswordGenerator.Asset<SkillAction>(GreatswordGenerator.ActionFolder, $"Forge {file}");
            forge.EditorInit($"smithing.{id}", $"Forge {name}", smithing, CraftLevels.Of($"smithing.{id}"), recipe.Duration, GreatswordGenerator.Written(recipe), mace);
            forge.EditorSetRecipe(recipe.Ingredients.Select(i => new RecipeIngredient(i.item, i.quantity)).ToArray());
            forge.EditorSetCategory(Category);
            EditorUtility.SetDirty(forge);
            return forge;
        }
    }
}
