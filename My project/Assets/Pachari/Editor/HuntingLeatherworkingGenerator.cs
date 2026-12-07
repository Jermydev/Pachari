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
    /// Hunting (a gathering skill: each hunt gives the animal's leather, its meat and, for birds,
    /// feathers) and Leatherworking (stitches each leather into light Defence armour). Feathers
    /// also go into Woodworking's arrows. Item icons are Art/Icons/item_&lt;id&gt;.png, drawn by
    /// Art/Icons/build_icons.py (ANIMALS there lists the same animals).
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        public readonly struct HuntAnimal
        {
            public readonly string id;
            public readonly string name;        // "Wild Boar"
            public readonly string leather;     // "Boar Leather"
            public readonly string meatId;
            public readonly string meat;        // "Raw Boar Meat"
            public readonly int feathers;       // feathers per hunt; 0 for beasts

            public HuntAnimal(string id, string name, string leather, string meatId, string meat, int feathers = 0)
            { this.id = id; this.name = name; this.leather = leather; this.meatId = meatId; this.meat = meat; this.feathers = feathers; }

            public string LeatherId => $"{id}_leather";
            public string FeatherId => $"{id}_feather";
            public string Feather => $"{name} Feather";
        }

        // One animal per gathering tier (PachariSetup.TierLevels): farm animals first, then game,
        // then predators, and fantasy beasts at the top.
        public static readonly HuntAnimal[] HuntAnimals =
        {
            new("chicken", "Chicken", "Chicken Leather", "raw_chicken", "Raw Chicken", 3),
            new("rabbit", "Rabbit", "Rabbit Leather", "raw_rabbit", "Raw Rabbit"),
            new("pig", "Pig", "Pig Leather", "raw_pork", "Raw Pork"),
            new("turkey", "Turkey", "Turkey Leather", "raw_turkey", "Raw Turkey", 3),
            new("cow", "Cow", "Cow Leather", "raw_beef", "Raw Beef"),
            new("deer", "Deer", "Deer Leather", "raw_venison", "Raw Venison"),
            new("boar", "Wild Boar", "Boar Leather", "raw_boar_meat", "Raw Boar Meat"),
            new("hawk", "Hawk", "Hawk Leather", "raw_hawk_meat", "Raw Hawk Meat", 3),
            new("bear", "Bear", "Bear Leather", "raw_bear_meat", "Raw Bear Meat"),
            new("eagle", "Eagle", "Eagle Leather", "raw_eagle_meat", "Raw Eagle Meat", 3),
            new("direwolf", "Dire Wolf", "Direwolf Leather", "raw_wolf_meat", "Raw Wolf Meat"),
            new("griffin", "Griffin", "Griffin Leather", "raw_griffin_meat", "Raw Griffin Meat", 2),
            new("wyvern", "Wyvern", "Wyvern Leather", "raw_wyvern_meat", "Raw Wyvern Meat"),
            new("phoenix", "Phoenix", "Phoenix Leather", "raw_phoenix_meat", "Raw Phoenix Meat", 2),
        };

        // Leather armour pieces: name, slot, leather used, levels after the leather's tier level,
        // XP multiplier (x2 = 2, as halves), tab.
        private static readonly (string piece, EquipmentSlot slot, int leather, int levelOffset, int xpHalves, string category)[]
            LeatherPieces =
            {
                ("Hood", EquipmentSlot.Helmet, 2, 0, 2, "Hoods"),
                ("Boots", EquipmentSlot.Boots, 2, 1, 2, "Boots"),
                ("Chaps", EquipmentSlot.Legs, 3, 2, 3, "Chaps"),
                ("Body", EquipmentSlot.Chest, 4, 3, 4, "Bodies"),
            };

        public static string LeatherArmourId(HuntAnimal animal, string piece) => $"{animal.id}_leather_{piece.ToLowerInvariant()}";

        /// <summary>The best feather a fletcher at <paramref name="level"/> would use: the last bird hunted at or below it.</summary>
        public static HuntAnimal FeatherForLevel(int level)
        {
            var best = HuntAnimals[0];
            for (int tier = 0; tier < HuntAnimals.Length; tier++)
                if (HuntAnimals[tier].feathers > 0 && PachariSetup.TierLevels[tier] <= level) best = HuntAnimals[tier];
            return best;
        }

        private static ItemDefinition HuntItem(string id, string name, int value, Dictionary<string, ItemDefinition> index)
        {
            if (index.TryGetValue(id, out var existing)) return existing;
            string folder = $"{ItemsRoot}/Hunting";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInit(id, name, value);
                AssetDatabase.CreateAsset(item, path);
            }
            index[id] = item;
            return item;
        }

        /// <summary>Creates the hunting items and the Hunting skill's actions, one hunt per tier.</summary>
        private static void BuildHunting(SkillDefinition hunting, Dictionary<string, ItemDefinition> itemIndex)
        {
            var hunts = new List<SkillAction>();
            for (int tier = 0; tier < HuntAnimals.Length; tier++)
            {
                var animal = HuntAnimals[tier];
                int level = PachariSetup.TierLevels[tier], xp = PachariSetup.TierXp[tier], value = PachariSetup.TierValue[tier];
                var leather = HuntItem(animal.LeatherId, animal.leather, value, itemIndex);
                var meat = HuntItem(animal.meatId, animal.meat, Math.Max(1, value / 2), itemIndex);
                var drops = new List<RecipeIngredient> { new(meat, 1) };
                if (animal.feathers > 0)
                    drops.Add(new RecipeIngredient(HuntItem(animal.FeatherId, animal.Feather, 1 + tier / 3, itemIndex), animal.feathers));

                var action = GetAction(hunting, $"hunting.{animal.id}", $"Hunt {animal.name}", level, PachariSetup.ActionSeconds, xp, leather);
                action.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                action.EditorSetByproducts(drops);
                EditorUtility.SetDirty(action);
                hunts.Add(action);
            }
            var merged = hunts.Concat(hunting.Actions.Where(a => a != null && !hunts.Contains(a)))
                .GroupBy(a => a.Id).Select(g => g.First()).OrderBy(a => a.RequiredLevel).ToList();
            hunting.EditorSetActions(merged);
            EditorUtility.SetDirty(hunting);
        }

        /// <summary>Leather armour: a hood, boots, chaps and body from each leather.</summary>
        private static void BuildLeatherworking(SkillDefinition leatherworking, Dictionary<string, ItemDefinition> itemIndex,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            for (int tier = 0; tier < HuntAnimals.Length; tier++)
            {
                var animal = HuntAnimals[tier];
                int tierLevel = PachariSetup.TierLevels[tier];
                foreach (var (piece, slot, leather, offset, xpHalves, category) in LeatherPieces)
                {
                    int level = Math.Min(99, tierLevel + offset);
                    string id = LeatherArmourId(animal, piece);
                    // Lighter than metal: less guard than smithed armour of the same level, but it
                    // trains Defence faster while worn.
                    int guard = 1 + tier * 2 + (slot == EquipmentSlot.Chest ? 1 : 0);
                    int value = 6 + tier * 8 + leather * 2;
                    var armour = GetGear(id, $"{animal.leather} {piece}", "defence", slot, 2 + level / 20, 1 + level / 30, 0,
                        value, itemIndex);
                    armour.EditorSetRequiredSkillLevel(level);
                    armour.EditorSetCombatStats(0, guard);
                    armour.EditorSetValue(value);
                    EditorUtility.SetDirty(armour);
                    int xp = CraftXp[Math.Min(tier, CraftXp.Length - 1)] * xpHalves / 2;
                    action(leatherworking, $"leatherworking.{id}", $"Stitch {animal.leather} {piece}", level, xp, armour,
                        category, 1, need(animal.LeatherId, animal.leather, leather));
                }
            }
        }

        /// <summary>Adds Hunting and Leatherworking (and feathered arrows) without regenerating everything else.</summary>
        [MenuItem("Pachari/Generate Hunting and Leatherworking")]
        public static void GenerateHuntingAndLeatherworking() => GenerateCraftingOnly();
    }
}
