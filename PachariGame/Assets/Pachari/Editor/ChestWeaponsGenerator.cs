using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The second weapons and shields in the dungeon chests. Every one has 3% like the older ones, and the most common line of the chest pays for it,
    /// so nothing special gets rarer. The generators that write the chests from scratch call <see cref="Apply"/> at their end. Safe to run again.
    /// </summary>
    public static class ChestWeaponsGenerator
    {
        public const int Percent = 3;
        private const string ItemsRoot = "Assets/Pachari/Data/Items";

        public static readonly (string dungeon, string id, string name, string skill, int level, int power, int guard)[] Weapons =
        {
            ("hobgoblin_camp", "goblin_toasting_fork", "Goblin Toasting Fork", "melee", 10, 12, 0),
            ("sunken_mine", "geode_crossbow", "Geode Crossbow", "ranged", 15, 12, 0),
            ("sunken_mine", "mine_door_shield", "Mine Door Shield", "defence", 16, 0, 4), // 16 as the Bulwark Shield, or it would block less than that one
            ("ashen_sanctum", "cinder_wand", "Karn's Cinder Wand", "magic", 30, 16, 0),
            ("tidal_court", "sea_court_trident", "Sea Court Trident", "melee", 45, 24, 0),
            ("clockwork_cellar", "minute_hand_greatsword", "Tock's Minute Hand", "melee", 45, 22, 0),
            ("clockwork_cellar", "cuckoo_crossbow", "Cuckoo Crossbow", "ranged", 45, 22, 0),
            ("spiritwood_hollow", "antler_greatsword", "Antler Greatsword", "melee", 60, 31, 0),
            ("frostbound_crypt", "long_winter_greatsword", "Long Winter Greatsword", "melee", 65, 32, 0),
            ("void_citadel", "black_sun_spear", "Black Sun Spear", "melee", 75, 42, 0),
            ("void_citadel", "blackguard_crossbow", "Blackguard Crossbow", "ranged", 75, 32, 0),
            ("void_citadel", "black_sun_wand", "Black Sun Wand", "magic", 75, 27, 0),
            ("buried_sun", "noonday_greatsword", "Noonday Greatsword", "melee", 88, 43, 0),
            ("starfall_raid", "ninefold_spear", "Ninefold Spear", "melee", 90, 50, 0),
            ("starfall_raid", "casting_vote_wand", "Casting Vote", "magic", 90, 30, 0),
            ("hollow_throne", "high_table_greatsword", "High Table Greatsword", "melee", 95, 44, 0),
            ("hollow_throne", "long_evening_wand", "Long Evening Wand", "magic", 95, 31, 0),
        };

        /// <summary>The mauls of the chests, which wait behind <see cref="NewMauls"/>. The fifth is the anchor of the Tidemother (RaidContentGenerator).</summary>
        public static readonly (string dungeon, string id, string name, string skill, int level, int power, int guard)[] Mauls =
        {
            ("ashen_sanctum", "karns_forge_maul", "Karn's Forge Maul", "melee", 30, 18, 0),
            ("frostbound_crypt", "icebreaker_maul", "Icebreaker Maul", "melee", 65, 32, 0),
            ("void_citadel", "gatekeepers_maul", "Gatekeeper's Maul", "melee", 75, 38, 0),
            ("hollow_throne", "last_word_maul", "Last Word Maul", "melee", 95, 44, 0),
        };

        /// <summary>After a change in the tables: the raid pieces, the chests, the texts.</summary>
        [MenuItem("Pachari/Refresh New Weapons")]
        public static void Refresh()
        {
            var db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            bool mauls = NewMauls.IsOn;
            NewMauls.IsOn = true; // or their texts find no items
            try
            {
                RaidContentGenerator.Apply(db);
                Apply(db);
                ItemTexts.Apply(db); // the story's texts, which no generator writes itself
            }
            finally { NewMauls.IsOn = mauls; }
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase db)
        {
            var catalog = db.EditorCatalog.Where(i => i != null).ToList();
            foreach (var dungeon in db.Dungeons)
            {
                var ready = Weapons.Where(w => w.dungeon == dungeon.Id).Select(w => Item(w.id, w.name, w.skill, w.level, w.power, w.guard)).ToList();
                catalog.AddRange(ready.Where(i => !catalog.Contains(i)));
                dungeon.EditorSetChestDrops(With(dungeon, ready));
                var later = Mauls.Where(w => w.dungeon == dungeon.Id).Select(w => Item(w.id, w.name, w.skill, w.level, w.power, w.guard)).ToList();
                catalog.AddRange(later.Where(i => !catalog.Contains(i)));
                dungeon.EditorSetLaterChestDrops(later.Select(i => new CombatDropDefinition(i, Percent)));
            }
            db.EditorSetCombatContent(catalog, db.CombatAreas, db.Dungeons.ToList(), db.CombatBackdrop, db.DungeonBackdrop);
            EditorUtility.SetDirty(db);
        }

        /// <summary>The table of the chest with exactly these of its new weapons, whichever it had before.</summary>
        public static List<CombatDropDefinition> With(DungeonDefinition dungeon, IReadOnlyList<ItemDefinition> weapons)
        {
            var table = dungeon.WrittenChestDrops.Where(d => !Weapons.Any(w => w.dungeon == dungeon.Id && w.id == d.Item.Id)).ToList();
            var common = table[0]; // the lists are sorted by chance
            int free = common.ChancePercent + Percent * (dungeon.WrittenChestDrops.Count - table.Count - weapons.Count);
            table[0] = new CombatDropDefinition(common.Item, free, common.MinimumQuantity, common.MaximumQuantity);
            return table.Concat(weapons.Select(w => new CombatDropDefinition(w, Percent))).ToList();
        }

        // They sell for little, as Karn's Kilnblade does: at the price of the first weapons a chest of the last dungeons would be worth twice as much.
        private static ItemDefinition Item(string id, string name, string skill, int level, int power, int guard)
        {
            string path = $"{ItemsRoot}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null) AssetDatabase.CreateAsset(item = ScriptableObject.CreateInstance<ItemDefinition>(), path);
            item.EditorInitEquipment(id, name, 6 * level, skill, EquipmentSlot.Tool, 4 + level / 15, 3 + level / 20, 0);
            item.EditorSetRequiredSkillLevel(level);
            item.EditorSetCombatStats(power, guard);
            if (!PaintedIcons.Assign(item)) throw new InvalidOperationException("No painted icon for " + id);
            EditorUtility.SetDirty(item);
            return item;
        }
    }
}
