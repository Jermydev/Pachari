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
    /// Uses for the gathering items added between the original tiers: Woodcutting's sticks carve
    /// shortbows, the new ores smelt into bars for new weapon and armour sets, and the gems from
    /// level 50 up are set into rings (two ring slots on every skill) and necklaces (the combat
    /// charm slot). Jade, Amethyst and Topaz are below 50 and are only sold. Icons are
    /// Art/Icons/item_&lt;id&gt;.png from Art/Icons/build_icons.py.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        // New metals: name, ore, bar, smelting level, gear level, place among GearTiers (fractional,
        // so a metal between two tiers gets stats between theirs).
        private static readonly (string name, string oreId, string barId, int barLevel, int gearLevel, float tier)[] NewMetals =
        {
            ("Lead", "lead_ore", "lead_bar", 3, 4, 0.5f),
            ("Zinc", "zinc_ore", "zinc_bar", 24, 35, 3.5f),
            ("Platinum", "platinum_ore", "platinum_bar", 38, 53, 5.5f),
            ("Moonsilver", "moonsilver_ore", "moonsilver_bar", 61, 76, 8.5f),
            ("Celestium", "celestium_ore", "celestium_bar", 95, 98, 12.5f),
        };

        // Gems used for jewellery (level 50 and up): gem, its mining level, the bar it is set in,
        // the ring's XP % and output %, the necklace's power and guard and its XP %.
        private static readonly (string gem, int level, string barId, string barName, int ringXp, int ringYield,
            int necklaceStat, int necklaceXp)[] JewelleryGems =
        {
            ("Sapphire", 53, "silver_bar", "Silver Bar", 1, 0, 16, 1),
            ("Emerald", 68, "gold_bar", "Gold Bar", 2, 1, 20, 2),
            ("Ruby", 76, "gold_bar", "Gold Bar", 3, 2, 23, 3),
            ("Diamond", 85, "platinum_bar", "Platinum Bar", 4, 3, 27, 4),
        };

        /// <summary>A shortbow from each bush's sticks, at the bush's level, between the log bows around it.</summary>
        private static void BuildStickBows(SkillDefinition woodworking, GearFactory gear, CraftAction action, IngredientFactory need)
        {
            foreach (var (level, stickName, _) in PachariSetup.GatheringEntries("woodcutting"))
            {
                if (!stickName.EndsWith(" Sticks")) continue;
                string wood = stickName.Substring(0, stickName.Length - " Sticks".Length);
                float tier = PachariSetup.TierPosition(level);
                string id = $"{wood.ToLowerInvariant()}_shortbow";
                var bow = gear(id, $"{wood} Shortbow", "ranged", EquipmentSlot.Tool, level, 2 + Mathf.RoundToInt(tier * 2), 0,
                    12 + Mathf.RoundToInt(tier * 9));
                action(woodworking, $"woodworking.{id}", $"Carve {wood} Shortbow", level, Mathf.RoundToInt(CraftXpAt(tier)),
                    bow, "Bows", 1, need(PachariSetup.SlugId(stickName), stickName, 6 + Mathf.RoundToInt(tier / 2)));
            }
        }

        /// <summary>Bars from the new ores, and a helmet, chestplate, leggings, boots and sword from each.</summary>
        private static void BuildNewMetals(SkillDefinition smith, GearFactory gear, ItemFactory item, CraftAction action,
            IngredientFactory need)
        {
            string[] pieces = { "Helmet", "Chestplate", "Leggings", "Boots", "Sword" };
            EquipmentSlot[] slots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool };
            foreach (var (name, oreId, barId, barLevel, gearLevel, tier) in NewMetals)
            {
                var bar = item(barId, $"{name} Bar", 6 + barLevel / 3);
                action(smith, $"smithing.{barId}", $"Smelt {name} Bar", barLevel,
                    Mathf.RoundToInt(CraftXpAt(PachariSetup.TierPosition(barLevel))) + 8, bar, "Smelting", 1,
                    need(oreId, $"{name} Ore", 2), need("coal", "Coal"));

                int power = 2 + Mathf.RoundToInt(tier * 3), guard = 1 + Mathf.RoundToInt(tier * 4);
                int value = 8 + Mathf.RoundToInt(tier * 12);
                for (int p = 0; p < pieces.Length; p++)
                {
                    string id = $"{name.ToLowerInvariant()}_{pieces[p].ToLowerInvariant()}";
                    bool sword = p == 4;
                    var output = gear(id, $"{name} {pieces[p]}", sword ? "melee" : "defence", slots[p], gearLevel,
                        sword ? power + 3 : 0, sword ? 0 : guard, value);
                    output.EditorSetValue(value);
                    int cost = p switch { 1 => 8, 2 => 6, 4 => 5, _ => 4 };
                    int xp = Mathf.RoundToInt(CraftXpAt(tier) * (p == 1 ? 3 : sword ? 2 : 1));
                    action(smith, $"smithing.{id}", $"Forge {name} {pieces[p]}", gearLevel, xp, output, $"{name} Gear", 1,
                        need(barId, $"{name} Bar", cost));
                }
            }
        }

        /// <summary>A ring and a necklace from each gem from level 50 up.</summary>
        private static void BuildJewellery(SkillDefinition smith, Dictionary<string, ItemDefinition> itemIndex,
            CraftAction action, IngredientFactory need)
        {
            foreach (var (gem, level, barId, barName, ringXp, ringYield, necklaceStat, necklaceXp) in JewelleryGems)
            {
                string gemId = $"uncut_{gem.ToLowerInvariant()}", gemName = $"Uncut {gem}";
                int gemValue = itemIndex.TryGetValue(gemId, out var gemItem) ? gemItem.BaseValue : PachariSetup.GatheringValueAt(level) * 2;
                float tier = PachariSetup.TierPosition(level);

                // Rings: generic buffs to whichever skill wears them, in either of its two ring slots.
                string ringId = $"{gem.ToLowerInvariant()}_ring";
                var ring = GetGear(ringId, $"{gem} Ring", ItemDefinition.AnySkill, EquipmentSlot.Ring1, ringXp, 0, ringYield,
                    gemValue * 3, itemIndex);
                ring.EditorInitEquipment(ringId, $"{gem} Ring", gemValue * 3, ItemDefinition.AnySkill, EquipmentSlot.Ring1,
                    ringXp, 0, ringYield);
                ring.EditorSetRequiredSkillLevel(level);
                EditorUtility.SetDirty(ring);
                action(smith, $"smithing.{ringId}", $"Set {gem} Ring", level, Mathf.RoundToInt(CraftXpAt(tier) * 2), ring,
                    "Rings", 1, need(barId, barName), need(gemId, gemName));

                // Necklaces: the combat charm slot, with attack and guard and an XP bonus for any style.
                int necklaceLevel = Math.Min(99, level + 2);
                string necklaceId = $"{gem.ToLowerInvariant()}_necklace";
                var necklace = GetGear(necklaceId, $"{gem} Necklace", "combat", EquipmentSlot.Charm, necklaceXp, 0, 0,
                    gemValue * 4, itemIndex);
                necklace.EditorInitEquipment(necklaceId, $"{gem} Necklace", gemValue * 4, "combat", EquipmentSlot.Charm,
                    necklaceXp, 0, 0);
                necklace.EditorSetRequiredSkillLevel(necklaceLevel);
                necklace.EditorSetCombatStats(necklaceStat, necklaceStat);
                EditorUtility.SetDirty(necklace);
                action(smith, $"smithing.{necklaceId}", $"Set {gem} Necklace", necklaceLevel,
                    Mathf.RoundToInt(CraftXpAt(PachariSetup.TierPosition(necklaceLevel)) * 3), necklace, "Necklaces", 1,
                    need(barId, barName, 2), need(gemId, gemName));
            }
        }
    }
}
