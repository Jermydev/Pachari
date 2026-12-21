namespace Pachari.Game
{
    /// <summary>What other parts of the game need to know about the last quest of the story (its text stands in StoryPartThree).</summary>
    public static class LastAct
    {
        public const string Finale = "quest.act4.hollow-throne";
        /// <summary>The note in the combat records that opens the dungeon; set while the finale is taken or filed.</summary>
        public const string DungeonOpenRecord = "hollow_throne_open";
        public const string LanternId = "sealkeepers_lantern";
    }
}
