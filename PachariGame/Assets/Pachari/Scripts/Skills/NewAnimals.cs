namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the five animals of December 2026 (Sheep, Ibex, Snapping Turtle, Badger and Salamander), the meals, brews and blankets made of their goods
    /// (AnimalContent.txt), the Inn that asks for the blankets, and the Hawk Feather in Obsidian Bolts. While it is off nobody meets any of it: the actions rest
    /// in SkillDefinition's list of later animals, and the bolts and the Inn take what they always did.
    /// It may only be on in a version once every picture is there; NewAnimalsTests watches over that.
    /// Whoever switches it on after save version 34 or online version 15 was published raises both numbers in the same commit (SaveData.CurrentVersion, VersionSync.Current), because the published game does not know the new goods; as long as neither was ever published, 34 and 15 stay right.
    /// </summary>
    public static class NewAnimals
    {
        internal const bool InThisVersion = true;
        /// <summary>The first save version that is written with the switch on. A job in an older save may lack what its recipe takes now (GameSession.SupplyOldJob),
        /// so this goes up together with the two numbers above.</summary>
        internal const int FirstSaveVersion = 34;

        /// <summary>The tests of the new animals switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;

        /// <summary>What the Hunting page says: the new animals also give wool, horn, shell, honeycomb and oil.</summary>
        internal const string HuntBefore = "Hunt animals for leather, meat and feathers.", HuntNow = "Hunt animals for meat, leather, feathers and more.";
        internal static string TextNow(string text) => IsOn && text == HuntBefore ? HuntNow : text;
    }
}
