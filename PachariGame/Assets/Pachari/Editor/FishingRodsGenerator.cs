using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Fibre plants (Herbalism) are spun into twine (Leatherworking); twine strings Woodworking's
    /// bows and crossbows and its fishing rods. A rod sits in Fishing's Tool slot and only decides
    /// which fish can be caught: each fish needs a rod of its tier or better, and there is no
    /// fishing without one. Icons are Art/Icons/item_&lt;id&gt;.png from Art/Icons/build_icons.py.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        // Fibre plant (Herbalism, at its level) -> "<name> Twine". Levels match PachariSetup.ExtraGathering.
        internal static readonly (string plant, int level)[] Fibres =
        {
            ("Flax", 8), ("Hemp", 24), ("Silkgrass", 38), ("Moonreed", 53), ("Spidervine", 68), ("Starsilk", 85),
        };

        // Rod tiers: the Wooden Rod (no twine) and one rod per twine, each from a wood whose logs are
        // cut by then. The rod's level is both its Woodworking level and the Fishing level to wear it,
        // and the first fish it unlocks.
        private static readonly (string id, string name, int level, string logsId, string logsName, int logs, string twine)[] Rods =
        {
            ("wooden_rod", "Wooden Rod", 1, "pine_logs", "Pine Logs", 3, null),
            ("willow_rod", "Willow Rod", 8, "willow_logs", "Willow Logs", 4, "Flax"),
            ("oak_rod", "Oak Rod", 24, "oak_logs", "Oak Logs", 4, "Hemp"),
            ("maple_rod", "Maple Rod", 38, "maple_logs", "Maple Logs", 5, "Silkgrass"),
            ("ash_rod", "Ash Rod", 53, "ash_logs", "Ash Logs", 5, "Moonreed"),
            ("cedar_rod", "Cedar Rod", 68, "cedar_logs", "Cedar Logs", 6, "Spidervine"),
            ("ironwood_rod", "Ironwood Rod", 85, "ironwood_logs", "Ironwood Logs", 6, "Starsilk"),
        };

        public const string TwineCategory = "Twine";
        public const string FishingRodsCategory = "Fishing Rods";

        internal static string TwineId(string plant) => $"{plant.ToLowerInvariant()}_twine";

        /// <summary>The rod tier a fish of this level needs: 1 for the Wooden Rod, up to 7.</summary>
        internal static int RodTierFor(int fishLevel)
        {
            int tier = 1;
            for (int i = 1; i < Rods.Length; i++)
                if (fishLevel >= Rods[i].level) tier = i + 1;
            return tier;
        }

        /// <summary>The best twine at or below a level, for bows and crossbows; none below Flax.</summary>
        private static (string plant, int level)? TwineFor(int level)
        {
            (string, int)? best = null;
            foreach (var fibre in Fibres)
                if (fibre.level <= level) best = fibre;
            return best;
        }

        /// <summary>Bows and crossbows from Flax's level up take one twine of their level.</summary>
        private static RecipeIngredient[] WithTwine(string skillId, string category, int level, RecipeIngredient[] recipe,
            IngredientFactory need)
        {
            if (skillId != "woodworking" || (category != "Bows" && category != "Crossbows")) return recipe;
            if (TwineFor(level) is not { } twine) return recipe;
            string id = TwineId(twine.plant);
            if (recipe.Any(r => r.item != null && r.item.Id == id)) return recipe;
            return recipe.Append(need(id, $"{twine.plant} Twine")).ToArray();
        }

        /// <summary>Leatherworking spins two of a fibre plant into one twine at the plant's level.</summary>
        private static void BuildTwine(SkillDefinition leatherworking, ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var (plant, level) in Fibres)
            {
                float tier = PachariSetup.TierPosition(level);
                var twine = item(TwineId(plant), $"{plant} Twine", PachariSetup.GatheringValueAt(level) * 3);
                twine.EditorSetValue(PachariSetup.GatheringValueAt(level) * 3);
                action(leatherworking, $"leatherworking.{TwineId(plant)}", $"Spin {plant} Twine", level,
                    Mathf.RoundToInt(CraftXpAt(tier)), twine, TwineCategory, 1, need(PachariSetup.SlugId(plant), plant, 2));
            }
        }

        /// <summary>Woodworking's fishing rods, and the rod tier on every fishing action.</summary>
        private static void BuildFishingRods(SkillDefinition woodworking, SkillDefinition fishing,
            Dictionary<string, ItemDefinition> itemIndex, CraftAction action, IngredientFactory need)
        {
            for (int i = 0; i < Rods.Length; i++)
            {
                var (id, name, level, logsId, logsName, logs, twine) = Rods[i];
                float tier = PachariSetup.TierPosition(level);
                int value = 6 + Mathf.RoundToInt(tier * 14);
                // Unlock only: no XP, speed or yield bonus (lures and bait are for that).
                var rod = GetGear(id, name, "fishing", EquipmentSlot.Tool, 0, 0, 0, value, itemIndex);
                rod.EditorInitEquipment(id, name, value, "fishing", EquipmentSlot.Tool, 0, 0, 0);
                rod.EditorSetRequiredSkillLevel(level);
                rod.EditorSetToolTier(i + 1);
                EditorUtility.SetDirty(rod);
                var recipe = twine == null
                    ? new[] { need(logsId, logsName, logs) }
                    : new[] { need(logsId, logsName, logs), need(TwineId(twine), $"{twine} Twine", 2) };
                action(woodworking, $"woodworking.{id}", $"Carve {name}", level, Mathf.RoundToInt(CraftXpAt(tier) * 1.5f), rod,
                    FishingRodsCategory, 1, recipe);
            }

            // The Moonlit Rod (Fishing's level-10 kit) fishes like a Willow Rod and keeps its kit bonus.
            if (itemIndex.TryGetValue("fishing_tool_kit", out var moonlit))
            {
                moonlit.EditorSetToolTier(2);
                EditorUtility.SetDirty(moonlit);
            }

            if (fishing == null) return;
            foreach (var catchAction in fishing.Actions.Where(a => a != null))
            {
                catchAction.EditorSetRequiredToolTier(RodTierFor(catchAction.RequiredLevel));
                EditorUtility.SetDirty(catchAction);
            }
        }
    }
}
