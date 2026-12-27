using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The gear that dungeon chests and raids had until save version 32. Only a save from before version 33 needs it: that one does not say which
    /// sets were finished (SaveData.itemSetsReady), so its sets are asked for nothing newer than this. Whatever joins a chest or a raid later is newer
    /// by itself, so this list never grows. Newer saves name their finished sets, and those stay finished however much a set grows (ItemSets).
    /// </summary>
    public static class FirstTreasure
    {
        private static readonly HashSet<string> Ids = new(StringComparer.Ordinal)
        {
            "moonfang_blade", "deepstrike", "pyre_staff", "kilnblade", "coral_bow", "mainspring_sabre", "coilspring_bow", "pendulum_staff", "thorn_lance",
            "winterbite", "whitewind_bow", "rime_crosier", "eclipse_fang", "sunfang_khopesh", "dunewind_bow", "sun_scepter", "solstice",
            "mirejaw_cleaver", "mirejaw_bow", "mirejaw_staff", "mirejaw_shield", "tidemother_sabre", "tidemother_bow", "tidemother_staff", "tidemother_charm",
            "galeshriek_spear", "galeshriek_bow", "galeshriek_staff", "galeshriek_shield", "cinderhorn_greatsword", "cinderhorn_bow", "cinderhorn_staff", "cinderhorn_shield",
            "nightmaw_blade", "nightmaw_bow", "nightmaw_staff", "nightmaw_charm", "duskwyrm_greatsword", "duskwyrm_bow", "duskwyrm_staff", "duskwyrm_shield",
        };

        public static IReadOnlyCollection<string> All => Ids;
        public static bool Contains(string itemId) => Ids.Contains(itemId);
    }
}
