using System;
using Pachari.Skills;
using Random = UnityEngine.Random;

namespace Pachari.Game
{
    /// <summary>
    /// Now and then a normal enemy of a combat area comes back golden: just as strong, but it carries much more. The numbers
    /// keep it a nice surprise: with several hundred enemies an hour it is one every hour or two, about 2% more gold, and the
    /// legendary gear it adds is a small part of what chests and work find in the same time (GoldenEnemyTests measures it).
    /// </summary>
    public static class GoldenEnemies
    {
        public const int OneIn = 500, GoldTimes = 10;
        /// <summary>Drops of at most this chance are this much more likely.</summary>
        public const int RareDropPercent = 10, DropTimes = 10;
        /// <summary>The chance of a found piece of gear, like from a chest, with every golden enemy.</summary>
        public static readonly GearOdds Gear = new(20, 3, .1);

        /// <summary>Where the combat records count the golden ones of an enemy.</summary>
        internal static string RecordOf(string enemyId) => "golden." + enemyId;

        /// <summary>The chance, in percent, that the next enemy is golden.</summary>
        public static double ChancePercent(int luckPercent) => 100.0 / OneIn * (100 + Math.Max(0, luckPercent)) / 100;

        /// <summary>How likely a golden enemy drops something that a normal one drops with this chance.</summary>
        public static float DropChance(float percent) => percent <= RareDropPercent ? Math.Min(100, percent * DropTimes) : percent;
    }

    public sealed partial class CombatManager
    {
        private string goldenNext;
        private bool goldenLoot;

        /// <summary>The enemy in front of the player is a golden one.</summary>
        public bool IsGolden { get; private set; }
        /// <summary>How much likelier golden enemies are, in percent (the contract shop).</summary>
        public Func<int> GoldenLuckPercent;
        /// <summary>A golden enemy stands in front of the player.</summary>
        public event Action<CombatEnemyDefinition> GoldenCame;
        /// <summary>A golden enemy was beaten, and the gold it carried.</summary>
        public event Action<CombatEnemyDefinition, int> GoldenBeaten;

        public long GoldenCount(string enemyId) => Record(GoldenEnemies.RecordOf(enemyId));

        /// <summary>One of any kind was beaten before.</summary>
        public bool HasBeatenGolden
        {
            get
            {
                foreach (var record in Records) if (record.Value > 0 && record.Key.StartsWith(GoldenEnemies.RecordOf(""), StringComparison.Ordinal)) return true;
                return false;
            }
        }

        // Only an enemy that comes back after a win can be golden, so starting a fight again and again finds none.
        private void RollGolden(CombatEnemyDefinition next) =>
            goldenNext = next != null && !next.IsBoss && Random.value * 100 < GoldenEnemies.ChancePercent(GoldenLuckPercent?.Invoke() ?? 0) ? next.Id : null;

        private void ShowGolden(CombatEnemyDefinition enemy)
        {
            IsGolden = activeArea != null && enemy != null && goldenNext == enemy.Id;
            goldenNext = null;
            if (IsGolden) GoldenCame?.Invoke(enemy);
        }

        /// <summary>Counts a golden enemy that was just beaten.</summary>
        private void BeatGolden(CombatEnemyDefinition enemy, int gold)
        {
            IsGolden = false;
            string key = GoldenEnemies.RecordOf(enemy.Id);
            Records[key] = Record(key) + 1;
            if (away != null) away.Golden++;
            GoldenBeaten?.Invoke(enemy, gold);
        }
    }
}
