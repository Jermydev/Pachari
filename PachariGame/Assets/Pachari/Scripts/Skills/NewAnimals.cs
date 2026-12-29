namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for the five animals of December 2026 (Sheep, Ibex, Snapping Turtle, Badger and Salamander), the meals, brews and blankets made of their goods
    /// (AnimalContent.txt), the Inn that asks for the blankets, and the Hawk Feather in Obsidian Bolts. While it is off nobody meets any of it: the actions rest
    /// in SkillDefinition's list of later animals, and the bolts and the Inn take what they always did.
    /// It may only be on in a version once every picture is there; NewAnimalsTests watches over that.
    /// Published on, with save version 34 and online version 15. Whoever turns it off or adds goods from now on raises both numbers in the same commit (SaveData.CurrentVersion, VersionSync.Current), because the published game does not know the new goods.
    /// </summary>
    public static class NewAnimals
    {
        internal const bool InThisVersion = true;
        /// <summary>The first save version that is written with the switch on. A job in an older save may lack what its recipe takes now (GameSession.SupplyOldJob),
        /// so this stays 34 when the two numbers above go up: a save of version 34 has had that help.</summary>
        internal const int FirstSaveVersion = 34;

        /// <summary>The tests of the new animals switch it on for themselves.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;

        /// <summary>What the Hunting page says: the new animals also give wool, horn, shell, honeycomb and oil.</summary>
        internal const string HuntBefore = "Hunt animals for leather, meat and feathers.", HuntNow = "Hunt animals for meat, leather, feathers and more.";
        internal static string TextNow(string text) => IsOn && text == HuntBefore ? HuntNow : text;
    }
}
