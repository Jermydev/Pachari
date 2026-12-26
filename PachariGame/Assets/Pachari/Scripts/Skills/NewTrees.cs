namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the six trees of December 2026 (Alder, Linden, Cherry, Walnut, Silverleaf and Whisperwood), the town parts
    /// built from their wood, the Smoker and the new meals in Cooking (SmokerContent.txt), and the jewelry of Jade, Amethyst and Topaz. While it is off nobody meets any of it: the actions rest in
    /// SkillDefinition's later list, no page, chance or save knows them, and the town asks for what it always did.
    /// It may only be on in a version once every picture is there; NewTreesTests and SmokerTests watch over that.
    /// </summary>
    public static class NewTrees
    {
        internal const bool InThisVersion = false;

        /// <summary>The tests of the new trees switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
