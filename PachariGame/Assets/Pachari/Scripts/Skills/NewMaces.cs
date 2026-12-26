namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the eleven maces of Smithing, one for each metal: the blunt weapon of a knight (see MageWeapons.HitType).
    /// While it is off nobody meets them: the recipes rest in SkillDefinition's list of later maces, no text names a mace, and Smithing 15, 25, 54, 64, 76 and 88 bring nothing for fights.
    /// It may only be on in a version once every picture is there; NewMacesTests watches over that.
    /// </summary>
    public static class NewMaces
    {
        internal const bool InThisVersion = false;

        /// <summary>The tests of the maces switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
