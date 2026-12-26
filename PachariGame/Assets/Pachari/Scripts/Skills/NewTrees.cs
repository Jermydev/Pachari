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

        /// <summary>The old meal boar_supper, "Smoked Boar Ribs", sounds like the new Smoked Boar and never saw a smoker. Once the Smoker is there it is called
        /// "Honeyed Boar Ribs", in every name and in the one quest that speaks of it. Its id stays, so nobody loses one.</summary>
        internal const string RibsBefore = "Smoked Boar Ribs", RibsNow = "Honeyed Boar Ribs";
        internal static string NameNow(string name) => IsOn && name == RibsBefore ? RibsNow : name;
        internal static string TextNow(string text) => IsOn && text != null ? text.Replace("smoked boar ribs", "honeyed boar ribs") : text;
    }
}
