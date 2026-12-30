using System;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The sell-price rules that keep the economy honest, applied to the item assets. The content
    /// generators set a starting value; run this after them (or from the menu) so these rules win:
    ///  - A tree's sticks sell for about a third of its logs (at least 1), not more than the logs.
    ///  - Finished armour and weapons sell for 1.0 to 1.3 times what their ingredients sell for.
    /// EconomyTests checks the same rules on the assets.
    /// </summary>
    public static class EconomyPricing
    {
        public const double GearLow = 1.0, GearHigh = 1.3, GearTarget = 1.15;

        /// <summary>Each tree's sticks and the logs they come with.</summary>
        public static readonly (string sticks, string logs)[] Sticks =
        {
            ("hazel_sticks", "pine_logs"), ("juniper_sticks", "birch_logs"), ("holly_sticks", "oak_logs"),
            ("hawthorn_sticks", "yew_logs"), ("briar_sticks", "maple_logs"), ("boxwood_sticks", "ash_logs"),
            ("sumac_sticks", "redwood_logs"), ("duskthorn_sticks", "cedar_logs"), ("emberbriar_sticks", "ironwood_logs"),
            ("starthorn_sticks", "elderwood_logs"), ("starwood_sticks", "starwood_logs"),
        };

        public static readonly string[] CraftingSkillIds = { "smithing", "woodworking", "leatherworking", "weaving", "runecarving" };

        /// <summary>True for finished weapons, armor and shields (not jewellery, skill tools or ammunition).</summary>
        public static bool IsWeaponOrArmour(ItemDefinition item) => item != null && item.IsEquipment && CombatSkills.Contains(item.EquipmentSkillId)
            && item.EquipmentSlot is EquipmentSlot.Helmet or EquipmentSlot.Chest or EquipmentSlot.Legs or EquipmentSlot.Boots or EquipmentSlot.Tool;

        [MenuItem("Pachari/Apply Economy Prices")]
        private static void Run()
        {
            var db = AssetDatabase.LoadAssetAtPath<SkillDatabase>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase")[0]));
            Debug.Log($"Economy prices: {Apply(db)} values changed.");
        }

        public static int Apply(SkillDatabase db)
        {
            int changed = 0;
            void Set(ItemDefinition item, int value)
            {
                value = Math.Max(1, value);
                if (item == null || item.BaseValue == value) return;
                item.EditorSetValue(value);
                EditorUtility.SetDirty(item);
                changed++;
            }
            foreach (var (sticks, logs) in Sticks)
            {
                var stick = db.FindItem(sticks); var log = db.FindItem(logs);
                if (stick != null && log != null) Set(stick, (int)Math.Round(log.BaseValue / 3.0));
            }
            foreach (var skillId in CraftingSkillIds)
                foreach (var action in db.Get(skillId).Actions.Where(a => a != null && IsWeaponOrArmour(a.Item) && a.Ingredients.Count > 0))
                {
                    double ingredients = action.Ingredients.Sum(g => (double)g.item.BaseValue * g.quantity) / action.Quantity;
                    if (action.Item.BaseValue < ingredients * GearLow || action.Item.BaseValue > ingredients * GearHigh)
                        Set(action.Item, (int)Math.Round(ingredients * GearTarget));
                }
            AssetDatabase.SaveAssets();
            return changed;
        }
    }
}
