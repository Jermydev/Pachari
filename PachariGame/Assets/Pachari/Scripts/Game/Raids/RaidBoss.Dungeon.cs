using System;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// A dungeon as the raid engine sees it: one long fight whose parts are the waves. Its health is that of all its
    /// enemies, once for every player in the group, and the enemy that hits and can be hit is the one of the wave. No
    /// temper, no rage, no time limit and no recovering: the enemies are just the ones from the dungeon.
    /// </summary>
    public sealed partial class RaidBoss
    {
        private const string DungeonPrefix = "dungeon.";

        private readonly DungeonWaveDefinition[] waves;
        /// <summary>One player's part of the health of the waves up to and with this one.</summary>
        private readonly double[] doneAfter;

        public DungeonDefinition Dungeon { get; }
        public bool IsDungeon => Dungeon != null;

        public static string DungeonBossId(string dungeonId) => DungeonPrefix + dungeonId;

        internal RaidBoss(DungeonDefinition dungeon)
        {
            Dungeon = dungeon;
            waves = dungeon.Waves.Where(w => w?.Enemy != null).ToArray();
            Id = DungeonBossId(dungeon.Id);
            name = dungeon.DisplayName;
            Level = dungeon.RecommendedLevel;
            weaknesses = waves.Select(w => w.Enemy.Weakness).ToArray();
            doneAfter = new double[waves.Length];
            double sum = 0;
            for (int i = 0; i < waves.Length; i++) doneAfter[i] = sum += (double)waves[i].Enemy.MaximumHealth * waves[i].Count;
            HealthPerPlayer = (int)sum;
            AttackSeconds = waves.Length > 0 ? waves[0].Enemy.AttackInterval : 1;
            ShardId = "";
            GearIds = Array.Empty<string>();
            Supplies = Array.Empty<RaidSupply>();
        }

        public DungeonWaveDefinition Wave(int phase) => waves[Math.Clamp(phase, 0, waves.Length - 1)];

        /// <summary>One player's part of the health of the first waves, this many of them.</summary>
        public double HealthOfWaves(int count) => count <= 0 ? 0 : doneAfter[Math.Min(count, waves.Length) - 1];

        private int WaveAt(double healthShare)
        {
            double done = (1 - healthShare) * HealthPerPlayer;
            for (int i = 0; i < waves.Length - 1; i++) if (done < doneAfter[i] - 1e-6) return i;
            return waves.Length - 1;
        }

        /// <summary>The health left in the wave that is fought now, its full health, and how many of its enemies still stand.</summary>
        public (double left, double full, int enemies) WaveHealth(int phase, double health, double maximum)
        {
            double players = HealthPerPlayer > 0 ? maximum / HealthPerPlayer : 1;
            phase = Math.Clamp(phase, 0, waves.Length - 1);
            double full = (HealthOfWaves(phase + 1) - HealthOfWaves(phase)) * players;
            double left = Math.Clamp(health - (HealthPerPlayer - HealthOfWaves(phase + 1)) * players, 0, full);
            return (left, full, full > 0 ? (int)Math.Ceiling(left / full * waves[phase].Count - 1e-9) : 0);
        }

        /// <summary>The part of its health that the enemy fought now has left, from 0 to 1.</summary>
        public double FoeHealthLeft(int phase, double health, double maximum)
        {
            if (maximum <= 0) return 1;
            if (!IsDungeon) return Math.Clamp(health / maximum, 0, 1);
            var (left, full, enemies) = WaveHealth(phase, health, maximum);
            return full <= 0 || enemies <= 0 ? 0 : Math.Clamp(left / full * Wave(phase).Count - (enemies - 1), 0, 1);
        }

        /// <summary>Which enemy is being fought, as a number that changes with each one. A raid boss is always the same one.</summary>
        public int EnemyNumber(int phase, double health, double maximum) => IsDungeon ? phase * 1000 + WaveHealth(phase, health, maximum).enemies : 0;

        /// <summary>The style to fight this part with, or null when its weakness is none of the three.</summary>
        public string WeakStyle(int phase) =>
            WeaknessIn(phase) is CombatDamageType.Melee or CombatDamageType.Ranged or CombatDamageType.Magic ? RaidCatalog.StyleOf(WeaknessIn(phase)) : null;
    }
}
