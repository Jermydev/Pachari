using System;

namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the five mauls, the heavy blunt weapons of a knight for both hands: four in dungeon chests and the anchor of the Tidemother.
    /// While it is off nobody meets them: the chests keep their old table (DungeonDefinition.ChestDrops), the raid its old pieces (RaidBoss.GearIds),
    /// the database does not know the items, and no text names a maul. It may only be on in a version once every picture is there; NewMaulsTests watches over that.
    /// </summary>
    public static class NewMauls
    {
        internal const bool InThisVersion = false;

        /// <summary>The tests and the generators switch it on for themselves.</summary>
        public static bool IsOn { get; set; } = InThisVersion;

        /// <summary>An item that nobody may meet yet.</summary>
        internal static bool Hides(string itemId) => !IsOn && itemId != null && itemId.EndsWith("_maul", StringComparison.Ordinal);
    }
}
