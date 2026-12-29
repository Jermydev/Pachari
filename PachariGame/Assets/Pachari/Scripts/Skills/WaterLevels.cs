using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>
    /// A new fishing rod opens the shallows of a new water at once, and four levels later the deep spot of the water before (December 28, 2026; both came
    /// together before, and then nothing for seven to nine levels). The shallows of the new water pay more XP, so the way to 99 takes as long as it did.
    /// Whoever had such a deep spot open then keeps it (see PlayerSkills.KeepOpenWaters). The last deep spot is alone with its rod and comes with it.
    /// </summary>
    public static class WaterLevels
    {
        public const int Later = 4;

        // The level of the rod, where the water opened before.
        private static readonly Dictionary<string, int> Rods = new()
        {
            ["fishing.creek.deep"] = 8, ["fishing.millpond.deep"] = 15, ["fishing.pond.deep"] = 24, ["fishing.river.deep"] = 31, ["fishing.falls.deep"] = 38,
            ["fishing.coast.deep"] = 46, ["fishing.grotto.deep"] = 53, ["fishing.kelp.deep"] = 61, ["fishing.sea.deep"] = 68, ["fishing.reef.deep"] = 76,
            ["fishing.lagoon.deep"] = 85,
        };

        /// <summary>The level at which a spot opens whose rod is for this level.</summary>
        public static int Of(string spotId, int rodLevel) => rodLevel + (Rods.ContainsKey(spotId) ? Later : 0);

        /// <summary>The waters that were open at this level before and are not any more.</summary>
        internal static IEnumerable<string> WereOpenAt(int level) => Rods.Where(w => level >= w.Value && level < w.Value + Later).Select(w => w.Key);

        // Bait that is made of a fish from such a spot opens no sooner than the spot does: the Cooking level before, and the one now.
        private static readonly Dictionary<string, (int before, int now)> Chum = new()
        {
            ["cooking.chum.perch"] = (16, 19), ["cooking.chum.barracuda"] = (78, 80),
        };

        /// <summary>The bait that could be made at this Cooking level before and cannot any more.</summary>
        internal static IEnumerable<string> ChumWasOpenAt(int level) => Chum.Where(c => level >= c.Value.before && level < c.Value.now).Select(c => c.Key);
    }
}
