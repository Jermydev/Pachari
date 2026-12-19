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
    /// feathers) and Leatherworking (stitches hides into tiered light Defence armour). Feathers
    /// also go into Woodworking's arrows. Item icons are Art/Icons/item_&lt;id&gt;.png, drawn by
    /// Art/Icons/build_icons.py (ANIMALS there lists the same animals).
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        public readonly struct HuntAnimal
        {
            public readonly int level;
            public readonly string id;
            public readonly string name;        // "Wild Boar"
            public readonly string leather;     // "Boar Leather"
            public readonly string meatId;
            public readonly string meat;        // "Raw Boar Meat"
            public readonly int feathers;       // feathers per hunt; 0 for beasts

            public HuntAnimal(int level, string id, string name, string leather, string meatId, string meat, int feathers = 0)
            {
                this.level = level; this.id = id; this.name = name; this.leather = leather; this.meatId = meatId;
                this.meat = meat; this.feathers = feathers;
            }

            public string LeatherId => $"{id}_leather";
            public string FeatherId => $"{id}_feather";
            public string Feather => $"{name} Feather";
        }

        // 25 animals, lowest level first, each unlocking at a gathering ladder level
        // (PachariSetup.LadderLevels): farm animals, then game, then predators, and fantasy beasts
        // at the top. Birds also drop feathers.
        public static readonly HuntAnimal[] HuntAnimals =
        {
            new(1, "chicken", "Chicken", "Chicken Leather", "raw_chicken", "Raw Chicken", 3),
            new(5, "rabbit", "Rabbit", "Rabbit Leather", "raw_rabbit", "Raw Rabbit"),
            new(8, "duck", "Duck", "Duck Leather", "raw_duck", "Raw Duck", 3),
            new(10, "pig", "Pig", "Pig Leather", "raw_pork", "Raw Pork"),
            new(15, "turkey", "Turkey", "Turkey Leather", "raw_turkey", "Raw Turkey", 3),
            new(20, "cow", "Cow", "Cow Leather", "raw_beef", "Raw Beef"),
            new(24, "goat", "Goat", "Goat Leather", "raw_goat_meat", "Raw Goat Meat"),
            new(27, "deer", "Deer", "Deer Leather", "raw_venison", "Raw Venison"),
            new(31, "goose", "Goose", "Goose Leather", "raw_goose", "Raw Goose", 3),
            new(35, "boar", "Wild Boar", "Boar Leather", "raw_boar_meat", "Raw Boar Meat"),
            new(38, "fox", "Fox", "Fox Leather", "raw_fox_meat", "Raw Fox Meat"),
            new(42, "hawk", "Hawk", "Hawk Leather", "raw_hawk_meat", "Raw Hawk Meat", 3),
            new(46, "owl", "Owl", "Owl Leather", "raw_owl_meat", "Raw Owl Meat", 3),
            new(50, "bear", "Bear", "Bear Leather", "raw_bear_meat", "Raw Bear Meat"),
            new(53, "elk", "Elk", "Elk Leather", "raw_elk_meat", "Raw Elk Meat"),
            new(57, "eagle", "Eagle", "Eagle Leather", "raw_eagle_meat", "Raw Eagle Meat", 3),
            new(61, "lynx", "Lynx", "Lynx Leather", "raw_lynx_meat", "Raw Lynx Meat"),
            new(65, "direwolf", "Dire Wolf", "Direwolf Leather", "raw_wolf_meat", "Raw Wolf Meat"),
            new(68, "moose", "Moose", "Moose Leather", "raw_moose_meat", "Raw Moose Meat"),
            new(72, "griffin", "Griffin", "Griffin Leather", "raw_griffin_meat", "Raw Griffin Meat", 2),
            new(76, "basilisk", "Basilisk", "Basilisk Leather", "raw_basilisk_meat", "Raw Basilisk Meat"),
            new(80, "wyvern", "Wyvern", "Wyvern Leather", "raw_wyvern_meat", "Raw Wyvern Meat"),
            new(85, "manticore", "Manticore", "Manticore Leather", "raw_manticore_meat", "Raw Manticore Meat"),
            new(90, "phoenix", "Phoenix", "Phoenix Leather", "raw_phoenix_meat", "Raw Phoenix Meat", 2),
            new(95, "thunderbird", "Thunderbird", "Thunderbird Leather", "raw_thunderbird_meat", "Raw Thunderbird Meat", 2),
        };

        private static readonly (string piece, EquipmentSlot slot, int leather, int xpHalves)[] LeatherPieces =
        {
            ("Hood", EquipmentSlot.Helmet, 2, 2),
            ("Boots", EquipmentSlot.Boots, 2, 2),
            ("Chaps", EquipmentSlot.Legs, 3, 3),
            ("Body", EquipmentSlot.Chest, 4, 4)
        };

        public static string LeatherArmourId(HuntAnimal animal, string piece) => $"{animal.id}_leather_{piece.ToLowerInvariant()}";

        /// <summary>The best feather a fletcher at <paramref name="level"/> would use: the last bird hunted at or below it.</summary>
        public static HuntAnimal FeatherForLevel(int level)
        {
            var best = HuntAnimals[0];
            foreach (var animal in HuntAnimals)
                if (animal.feathers > 0 && animal.level <= level) best = animal;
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

        /// <summary>Creates the hunting items and the Hunting skill's actions, one hunt per animal.</summary>
        internal static int OutfitLevel(int level, EquipmentSlot slot)
        {
            int step = level >= 90 ? 1 : 2;
            int offset = slot switch { EquipmentSlot.Helmet => 1, EquipmentSlot.Legs => 2, EquipmentSlot.Chest => 3, _ => 0 };
            return level + step * offset + (level == 95 && slot == EquipmentSlot.Chest ? 1 : 0);
        }

        private static void BuildHunting(SkillDefinition hunting, Dictionary<string, ItemDefinition> itemIndex)
        {
            var hunts = new List<SkillAction>();
            foreach (var animal in HuntAnimals)
            {
                int level = animal.level, xp = PachariSetup.GatheringXpAt(level), value = PachariSetup.GatheringValueAt(level);
                var leather = HuntItem(animal.LeatherId, animal.leather, value, itemIndex);
                var meat = HuntItem(animal.meatId, animal.meat, Math.Max(1, value / 2), itemIndex);
                var drops = new List<RecipeIngredient> { new(meat, 1) };
                if (animal.feathers > 0)
                {
                    int featherValue = 1 + (int)PachariSetup.TierPosition(level) / 3;
                    drops.Add(new RecipeIngredient(HuntItem(animal.FeatherId, animal.Feather, featherValue, itemIndex), animal.feathers));
                }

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

        /// <summary>Leather armour unlocks a full set at each milestone.</summary>
        private static void BuildLeatherworking(SkillDefinition leatherworking, Dictionary<string, ItemDefinition> itemIndex,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var set in ArmourTiers)
            {
                var animal = HuntAnimals.Single(a => a.id == set.leather);
                int level = set.level;
                float tier = PachariSetup.TierPosition(level);
                foreach (var (piece, slot, leather, xpHalves) in LeatherPieces)
                {
                    string id = LeatherArmourId(animal, piece);
                    // Lighter than metal: less guard than smithed armour of the same level, but it
                    // trains Defence faster while worn.
                    int guard = LightGuard(level, LeatherGuardShare, 1 + Mathf.RoundToInt(tier * 2), slot);
                    int value = 6 + Mathf.RoundToInt(tier * 8) + leather * 2;
                    var armour = GetGear(id, $"{animal.leather} {piece}", "defence", slot, 2 + level / 20, 1 + level / 30, 0,
                        value, itemIndex);
                    armour.EditorSetRequiredSkillLevel(level);
                    armour.EditorSetCombatStats(0, guard);
                    armour.EditorSetValue(value);
                    EditorUtility.SetDirty(armour);
                    int xp = Mathf.RoundToInt(CraftXpAt(tier) * xpHalves / 2f);
                    var materials = new List<RecipeIngredient> { need(animal.LeatherId, animal.leather, leather) };
                    string extra = slot == EquipmentSlot.Chest ? set.lining : slot == EquipmentSlot.Boots ? set.soles : null;
                    if (extra != null)
                    {
                        var lining = HuntAnimals.Single(a => a.id == extra);
                        materials.Add(need(lining.LeatherId, lining.leather));
                    }
                    action(leatherworking, $"leatherworking.{id}", $"Stitch {animal.leather} {piece}", OutfitLevel(level, slot), xp, armour,
                        "Armor", 1, materials.ToArray());
                }
            }
        }

        /// <summary>CraftXp at a fractional tier, eased between the whole tiers.</summary>
        private static float CraftXpAt(float tier)
        {
            int lo = Mathf.Clamp(Mathf.FloorToInt(tier), 0, CraftXp.Length - 2);
            float t = Mathf.Clamp01(tier - lo);
            return (float)(CraftXp[lo] * Math.Pow(CraftXp[lo + 1] / (double)CraftXp[lo], t));
        }

        /// <summary>Adds Hunting and Leatherworking (and feathered arrows) without regenerating everything else.</summary>
        [MenuItem("Pachari/Generate Hunting and Leatherworking")]
        public static void GenerateHuntingAndLeatherworking() => GenerateCraftingOnly();
    }
}
