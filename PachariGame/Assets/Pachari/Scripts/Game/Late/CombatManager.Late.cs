namespace Pachari.Game
{
    /// <summary>What the treasure maps, the growing companions and the story pages need to know about a fight.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>The area or dungeon the player fights in alone, or empty.</summary>
        public string PlaceId => activeDungeon?.Id ?? activeArea?.Id ?? "";

        /// <summary>A dungeon was cleared, alone or together.</summary>
        public event System.Action<string> DungeonCleared;

        // Time in fights, the pauses between two enemies included. Handed on with every defeat.
        private double foughtSeconds;

        internal double TakeFoughtSeconds()
        {
            double seconds = foughtSeconds;
            foughtSeconds = 0;
            return seconds;
        }
    }
}
