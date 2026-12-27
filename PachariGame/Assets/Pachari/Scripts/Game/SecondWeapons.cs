using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The 30 weapons and shields that joined the raids and dungeon chests on December 27, 2026. Only a save from before needs to know them:
    /// a set of raid gear or treasure that was finished without them stays finished (ItemSets).
    /// </summary>
    public static class SecondWeapons
    {
        private static readonly HashSet<string> Ids = new(StringComparer.Ordinal)
        {
            "mirejaw_greatsword", "mirejaw_crossbow", // Mirejaw
            "tidemother_wand", "tidemother_shield", // The Tidemother
            "galeshriek_crossbow", "galeshriek_wand", // Galeshriek
            "cinderhorn_spear", "cinderhorn_crossbow", // Cinderhorn
            "nightmaw_crossbow", "nightmaw_shield", // Nightmaw
            "duskwyrm_spear", "duskwyrm_crossbow", "duskwyrm_wand", // Duskwyrm
            "goblin_toasting_fork", // Ghelbak's Camp
            "geode_crossbow", "mine_door_shield", // Sunken Mine
            "cinder_wand", // Ashen Sanctum
            "sea_court_trident", // Tidal Court
            "minute_hand_greatsword", "cuckoo_crossbow", // The Clockmaker's Cellar
            "antler_greatsword", // Spiritwood Hollow
            "long_winter_greatsword", // The Frostbound Crypt
            "black_sun_spear", "blackguard_crossbow", "black_sun_wand", // Citadel of the Black Sun
            "noonday_greatsword", // Temple of the Buried Sun
            "ninefold_spear", "casting_vote_wand", // Starfall Nest
            "high_table_greatsword", "long_evening_wand", // The Hollow Throne
        };

        public static IReadOnlyCollection<string> All => Ids;
        public static bool Contains(string itemId) => Ids.Contains(itemId);
    }
}
