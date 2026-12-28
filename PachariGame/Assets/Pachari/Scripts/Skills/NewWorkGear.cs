#define NEW_WORK_GEAR
// The line above is the switch: with two slashes in front of it the new work gear is not in this version.
using System;
using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the work gear of December 2026 that is only found: 24 pieces for Mining, Woodcutting, Hunting and Fishing,
    /// with three small sets. While it is off nobody meets any of it: the pieces rest in the later list of the SkillDatabase, and
    /// every chance is what it was. It may only be on in a version once every picture is there; NewWorkGearTests watches over that.
    /// Whoever switches it on after save version 34 or online version 15 was published raises both numbers in the same commit (SaveData.CurrentVersion, VersionSync.Current), because the published game does not know the new goods; as long as neither was ever published, 34 and 15 stay right.
    /// </summary>
    public static class NewWorkGear
    {
        internal const bool InThisVersion =
#if NEW_WORK_GEAR
            true;
#else
            false;
#endif

        /// <summary>The tests of the new work gear switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }

    public partial class SkillDatabase
    {
        // Whatever a list of a stored object points at goes into the built game with it. So while the switch is off only the editor has this list,
        // or the game would carry 24 pictures (and hold them in memory) that nobody can see.
#if UNITY_EDITOR || NEW_WORK_GEAR
        [SerializeField] private List<ItemDefinition> laterItems = new();
#else
        private readonly ItemDefinition[] laterItems = Array.Empty<ItemDefinition>();
#endif
        /// <summary>What waits for its pictures (see <see cref="NewWorkGear"/>).</summary>
        internal IReadOnlyList<ItemDefinition> LaterItems => laterItems;
    }
}
