namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the rings and necklaces of Tourmaline (its ids say jade), Amethyst and Topaz. They fill levels of Smithing that nothing else fills (see CraftLevels).
    /// While it is off nobody meets them: the recipes rest in SkillDefinition's list of later jewelry, and Smithing 9, 13, 33, 49 and 51 bring nothing for fights.
    /// It may only be on in a version once every picture is there; NewJewelryTests watches over that.
    /// </summary>
    public static class NewJewelry
    {
        internal const bool InThisVersion = true;

        /// <summary>The tests of the jewelry switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
