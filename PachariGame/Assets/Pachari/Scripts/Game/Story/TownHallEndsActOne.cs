namespace Pachari.Game
{
    /// <summary>
    /// The one switch for the end of act 1: after Ghelbak the Town Hall is rebuilt to level 1, and only then the act is over. The words of the quest are in StoryTexts, and how
    /// the act ends there tells of the new hall. A save from before is never sent back (QuestJournal.Restore).
    /// </summary>
    public static class TownHallEndsActOne
    {
        private const bool InThisVersion = true;
        public const string QuestId = "quest.act1.town-hall", After = "quest.act1.last-stand";

        /// <summary>The tests switch it on for themselves and build the story again (QuestJournal.BuildStory).</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
