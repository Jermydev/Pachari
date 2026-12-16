using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Items taken out of the game when combat gear moved to 10-level tiers (2026-12-12): the
    /// metals and woods only the in-between weapons used, and those weapons and their ammo.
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
        };

        public static IEnumerable<string> Ids => Values.Keys;

        public static bool Contains(string itemId) => itemId != null && Values.ContainsKey(itemId);

        /// <summary>The gold one of this item sells for, or 0 if it was never retired.</summary>
        public static int ValueOf(string itemId) => itemId != null && Values.TryGetValue(itemId, out int value) ? value : 0;
    }
}
