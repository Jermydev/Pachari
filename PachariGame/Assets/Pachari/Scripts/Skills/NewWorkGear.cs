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
        internal const bool InThisVersion = false;

        /// <summary>The tests of the new work gear switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
