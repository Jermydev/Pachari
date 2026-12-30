using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Items taken out of the game since combat gear moved to 10-level tiers (2026-12-12): the
    /// metals and woods only the in-between weapons used, those weapons and their ammo, and
    /// everything else there is no longer a way to get.
    /// Old saves may still hold them; on load each one is sold for the gold value it had.
    /// The content generators also skip these ids so they never come back.
    /// </summary>
    public static class RetiredItems
    {
        private static readonly Dictionary<string, int> Values = new()
        {
            // Mining and smelting.
            ["lead_ore"] = 1, ["lead_bar"] = 7, ["lead_sword"] = 14,
            ["tin_ore"] = 4, ["tin_bar"] = 11,
            ["bronze_bar"] = 12, ["bronze_sword"] = 32,
            ["zinc_ore"] = 8, ["zinc_bar"] = 14, ["zinc_sword"] = 50,
            ["platinum_ore"] = 14, ["platinum_bar"] = 18, ["platinum_sword"] = 74,
            ["gold_ore"] = 20, ["gold_bar"] = 22, ["gold_sword"] = 92,
            ["moonsilver_ore"] = 31, ["moonsilver_bar"] = 26, ["moonsilver_sword"] = 110,
            ["voidstone"] = 46, ["voidstone_bar"] = 30, ["voidstone_sword"] = 128,
            ["celestium_ore"] = 92, ["celestium_bar"] = 37, ["celestium_sword"] = 158,
            // Woodcutting and woodworking.
            ["willow_logs"] = 2, ["willow_bow"] = 21, ["willow_crossbow"] = 24, ["willow_spear"] = 18,
            ["willow_staff"] = 21, ["willow_arrows"] = 2, ["willow_bolts"] = 2,
            ["elm_logs"] = 4, ["elm_bow"] = 39, ["elm_crossbow"] = 44, ["elm_spear"] = 34,
            ["elm_staff"] = 39, ["elm_arrows"] = 4, ["elm_bolts"] = 4,
            ["blackthorn_logs"] = 16, ["blackthorn_bow"] = 75, ["blackthorn_crossbow"] = 84, ["blackthorn_spear"] = 66,
            ["blackthorn_staff"] = 75, ["blackthorn_arrows"] = 8, ["blackthorn_bolts"] = 8,
            ["ghostwood_logs"] = 46, ["ghostwood_bow"] = 111, ["ghostwood_crossbow"] = 124, ["ghostwood_spear"] = 98,
            ["ghostwood_staff"] = 111, ["ghostwood_arrows"] = 12, ["ghostwood_bolts"] = 12,
            // Shortbows carved from sticks (2026-12-15): bows now come every 10 levels, like staves.
            ["hazel_shortbow"] = 26, ["juniper_shortbow"] = 53, ["holly_shortbow"] = 62, ["hawthorn_shortbow"] = 70,
            ["briar_shortbow"] = 80, ["boxwood_shortbow"] = 88, ["sumac_shortbow"] = 98, ["duskthorn_shortbow"] = 106,
            ["silverleaf_shortbow"] = 116, ["emberbriar_shortbow"] = 124, ["starthorn_shortbow"] = 134,
            // Herbs no recipe used, which made room for Weaving's fibre plants (2026-12-15).
            ["yarrow"] = 10, ["valerian"] = 18, ["spiritmoss"] = 53,
            // Armour no recipe made any more: a set per metal and per hide became one per 10 levels (2026-12-15).
            ["bronze_boots"] = 32, ["bronze_chestplate"] = 32, ["bronze_helmet"] = 32, ["bronze_leggings"] = 32,
            ["celestium_boots"] = 158, ["celestium_chestplate"] = 158, ["celestium_helmet"] = 158, ["celestium_leggings"] = 158,
            ["gold_boots"] = 92, ["gold_chestplate"] = 92, ["gold_helmet"] = 92, ["gold_leggings"] = 92,
            ["lead_boots"] = 14, ["lead_chestplate"] = 14, ["lead_helmet"] = 14, ["lead_leggings"] = 14,
            ["moonsilver_boots"] = 110, ["moonsilver_chestplate"] = 110, ["moonsilver_helmet"] = 110, ["moonsilver_leggings"] = 110,
            ["platinum_boots"] = 74, ["platinum_chestplate"] = 74, ["platinum_helmet"] = 74, ["platinum_leggings"] = 74,
            ["starforged_boots"] = 164, ["starforged_chestplate"] = 164, ["starforged_helmet"] = 164, ["starforged_leggings"] = 164,
            ["voidstone_boots"] = 128, ["voidstone_chestplate"] = 128, ["voidstone_helmet"] = 128, ["voidstone_leggings"] = 128,
            ["zinc_boots"] = 50, ["zinc_chestplate"] = 50, ["zinc_helmet"] = 50, ["zinc_leggings"] = 50,
            ["basilisk_leather_body"] = 106, ["basilisk_leather_boots"] = 102, ["basilisk_leather_chaps"] = 104, ["basilisk_leather_hood"] = 102,
            ["boar_leather_body"] = 62, ["boar_leather_boots"] = 58, ["boar_leather_chaps"] = 60, ["boar_leather_hood"] = 58,
            ["direwolf_leather_body"] = 94, ["direwolf_leather_boots"] = 90, ["direwolf_leather_chaps"] = 92, ["direwolf_leather_hood"] = 90,
            ["duck_leather_body"] = 27, ["duck_leather_boots"] = 23, ["duck_leather_chaps"] = 25, ["duck_leather_hood"] = 23,
            ["elk_leather_body"] = 81, ["elk_leather_boots"] = 77, ["elk_leather_chaps"] = 79, ["elk_leather_hood"] = 77,
            ["goat_leather_body"] = 51, ["goat_leather_boots"] = 47, ["goat_leather_chaps"] = 49, ["goat_leather_hood"] = 47,
            ["goose_leather_body"] = 58, ["goose_leather_boots"] = 54, ["goose_leather_chaps"] = 56, ["goose_leather_hood"] = 54,
            ["griffin_leather_body"] = 102, ["griffin_leather_boots"] = 98, ["griffin_leather_chaps"] = 100, ["griffin_leather_hood"] = 98,
            ["hawk_leather_body"] = 70, ["hawk_leather_boots"] = 66, ["hawk_leather_chaps"] = 68, ["hawk_leather_hood"] = 66,
            ["lynx_leather_body"] = 90, ["lynx_leather_boots"] = 86, ["lynx_leather_chaps"] = 88, ["lynx_leather_hood"] = 86,
            ["manticore_leather_body"] = 114, ["manticore_leather_boots"] = 110, ["manticore_leather_chaps"] = 112, ["manticore_leather_hood"] = 110,
            ["owl_leather_body"] = 74, ["owl_leather_boots"] = 70, ["owl_leather_chaps"] = 72, ["owl_leather_hood"] = 70,
            ["rabbit_leather_body"] = 22, ["rabbit_leather_boots"] = 18, ["rabbit_leather_chaps"] = 20, ["rabbit_leather_hood"] = 18,
            ["turkey_leather_body"] = 38, ["turkey_leather_boots"] = 34, ["turkey_leather_chaps"] = 36, ["turkey_leather_hood"] = 34,
            // Starter pieces for fighters the shop never sold (2026-12-15).
            ["defence_accessory_kit"] = 14, ["defence_boots_kit"] = 14, ["defence_chest_kit"] = 14,
            ["defence_helmet_kit"] = 14, ["defence_legs_kit"] = 14, ["magic_accessory_kit"] = 14,
            ["magic_tool_kit"] = 14, ["melee_accessory_kit"] = 14, ["melee_tool_kit"] = 14,
            ["ranged_accessory_kit"] = 14, ["ranged_tool_kit"] = 14,
            // The spell books: a mage holds nothing beside the staff or the wand any more (2026-12-30).
            ["apprentice_spell_book"] = 11, ["book_of_sparks"] = 32, ["frostbound_tome"] = 63, ["book_of_whispering_winds"] = 94,
            ["emberscript_tome"] = 146, ["tome_of_the_deep_tide"] = 190, ["book_of_thorns"] = 244, ["stormcaller_codex"] = 405,
            ["voidbound_grimoire"] = 715, ["worldheart_codex"] = 953,
        };

        private static readonly HashSet<string> Books = new()
        {
            "apprentice_spell_book", "book_of_sparks", "frostbound_tome", "book_of_whispering_winds", "emberscript_tome",
            "tome_of_the_deep_tide", "book_of_thorns", "stormcaller_codex", "voidbound_grimoire", "worldheart_codex",
        };

        public static bool IsSpellBook(string itemId) => itemId != null && Books.Contains(itemId);

        /// <summary>The ten books were a set of the journal. Whoever had finished it and not taken its gold yet gets it with the update (ItemSets).</summary>
        public const string BookSet = "weaving.Spell Books";
        public static long BookSetGold => Books.Count * ItemSet.GoldEach(95);

        /// <summary>Told once, when an old save held a book or that gold.</summary>
        public static string BooksNote(long gold) => $"Spell books are gone from the game. You got {gold:N0} gold for yours.";

        public static IEnumerable<string> Ids => Values.Keys;

        public static bool Contains(string itemId) => itemId != null && Values.ContainsKey(itemId);

        /// <summary>The gold one of this item sells for, or 0 if it was never retired.</summary>
        public static int ValueOf(string itemId) => itemId != null && Values.TryGetValue(itemId, out int value) ? value : 0;
    }

    /// <summary>
    /// Items swapped one for another; old saves get the new item on load, worn or banked. When Weaving
    /// arrived (2026-12-15) twine became thread, and Frostlace grows where Silkgrass did. A twine took two
    /// plants and a thread takes one, so each twine becomes two threads, enough for the string a bow needs.
    /// Worldheart took over from Starforged as the level 99 metal (2026-12-16).
    /// </summary>
    public static class ReplacedItems
    {
        private static readonly Dictionary<string, (string id, int count)> Replacements = new()
        {
            ["silkgrass"] = ("frostlace", 1),
            ["flax_twine"] = ("linen_thread", 2),
            ["hemp_twine"] = ("hemp_thread", 2),
            ["silkgrass_twine"] = ("frostlace_thread", 2),
            ["moonreed_twine"] = ("moonweave_thread", 2),
            ["spidervine_twine"] = ("spidersilk_thread", 2),
            ["starsilk_twine"] = ("starsilk_thread", 2),
            ["starforged_bar"] = ("worldheart_bar", 1),
            ["starforged_sword"] = ("worldheart_sword", 1),
            ["starforged_arrowheads"] = ("worldheart_arrowheads", 1),
            ["starforged_arrows"] = ("worldheart_arrows", 1),
            ["starforged_bolt_heads"] = ("worldheart_bolt_heads", 1),
            ["starforged_bolts"] = ("worldheart_bolts", 1),
        };

        public static IEnumerable<string> Ids => Replacements.Keys;

        public static bool Contains(string itemId) => itemId != null && Replacements.ContainsKey(itemId);

        /// <summary>The name an item goes by now: its own, unless another took over.</summary>
        public static string NameNow(string itemId) => TryGet(itemId, out var now) ? now.id : itemId;

        /// <summary>What one of an old item is now, and how many.</summary>
        public static bool TryGet(string itemId, out (string id, int count) now)
        {
            now = default;
            return itemId != null && Replacements.TryGetValue(itemId, out now);
        }
    }

    /// <summary>
    /// The words a player reads for the top tree, the top metal and the first gem (a pink Tourmaline since December 29, 2026: Jade looked too much like Emerald).
    /// Ids, asset files and the old words in the generators stay as they were (starwood_*, worldheart_*, jade_*): saves, trades between players and quests hang on the ids.
    /// Old saves show the new names and lose nothing. Only what is shown goes through here.
    /// </summary>
    public static class ShownNames
    {
        public const string Wood = "Heartwood";
        public const string Metal = "Nightfall";
        public const string Gem = "Tourmaline";

        // Names that got another spelling (December 27, 2026). The generators and the files keep the old one, so no second item is made.
        private static readonly (string old, string now)[] Spelled =
        {
            ("Hunt Dire Wolf", "Hunt Direwolf"), ("Carve Ash Staff", "Carve Ashen Staff"), ("Smelt Glass", "Melt Glass"), ("Miner's Handpie", "Miner's Hand Pie"), ("Philosopher Stone", "Philosopher's Stone"),
            ("Acid Burned", "Acid-Burned"), ("Burr Covered", "Burr-Covered"), ("Cork Soled", "Cork-Soled"), ("Crystal Studded", "Crystal-Studded"), ("Flour Dusted", "Flour-Dusted"), ("Flour-dusted", "Flour-Dusted"),
            ("Grass Stained", "Grass-Stained"), ("Iron Toed", "Iron-Toed"), ("Lure Covered", "Lure-Covered"), ("Sap Stained", "Sap-Stained"), ("Soot Covered", "Soot-Covered"), ("Tincture-stained", "Tincture-Stained"), ("Two Man", "Two-Man"),
        };

        /// <summary>The old word of a name turned into the one shown: "Starwood Bar" -> "Heartwood Bar".</summary>
        public static string Of(string name)
        {
            if (name == null) return null;
            foreach (var (old, now) in Spelled) name = name.Replace(old, now);
            return name.Replace("Starwood", Wood).Replace("Worldheart", Metal).Replace("Jade", Gem);
        }
    }
}
