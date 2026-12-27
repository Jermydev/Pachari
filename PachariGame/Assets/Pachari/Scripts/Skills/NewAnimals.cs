namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the five animals of December 2026 (Sheep, Ibex, Snapping Turtle, Badger and Salamander), the meals, brews and blankets made of their goods
    /// (AnimalContent.txt), the Inn that asks for the blankets, and the Hawk Feather in Obsidian Bolts. While it is off nobody meets any of it: the actions rest
    /// in SkillDefinition's list of later animals, and the bolts and the Inn take what they always did.
    /// It may only be on in a version once every picture is there; NewAnimalsTests watches over that. With it the save and the messages of the camp get their next
    /// numbers by themselves (SaveData.CurrentVersion, VersionSync.Current), because an older game would drop the new goods.
    /// </summary>
    public static class NewAnimals
    {
        internal const bool InThisVersion = false;

        /// <summary>The tests of the new animals switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
