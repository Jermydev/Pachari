namespace Pachari.Skills
{
    /// <summary>
    /// The one switch for enemies that dodge. On: every enemy has its own dodge chance, the right kind of damage hits more often and harder, the wrong one less
    /// often and softer, and the enemies have less health for it (<see cref="WeakSpots"/>, <see cref="DamageTypes"/>). Off: nothing ever misses, no kind is wrong,
    /// the right one does 20 or 30% more, and every enemy, raid and tower floor has the health it had (WeakSpots.Before.cs). EnemiesDodgeTests watches over that.
    /// Groups fight by the same numbers, and the save remembers who was told (SaveData.dodgeTold): so if a version went out with it off, VersionSync.Current and
    /// SaveData.CurrentVersion have to grow when it is switched on.
    /// </summary>
    public static class EnemiesDodge
    {
        internal const bool InThisVersion = false;

        /// <summary>The tests switch it on for themselves, before they make a session.</summary>
        public static bool IsOn { get; internal set; } = InThisVersion;
    }
}
