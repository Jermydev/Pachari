namespace Pachari.Game
{
    /// <summary>
    /// The one switch for the story. While it is off the game keeps every act and quest with its goods, order and rewards, but shows none of the texts, people and
    /// pictures of the story: they rest in this folder and in Resources/Pachari/Faces and Stories. Nothing is deleted, and a save keeps what its player has read.
    /// To let the story rest again, set InThisVersion to false; to put it back, to true. That is all.
    /// </summary>
    public static class StorySwitch
    {
        private const bool InThisVersion = true;

        /// <summary>The tests of the story switch it on for themselves (StorySwitchSetUp).</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
