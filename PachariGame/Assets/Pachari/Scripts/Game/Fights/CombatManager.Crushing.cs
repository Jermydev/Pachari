using System;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Crushing blows: who goes far too badly armoured into a fight can lose all health with one blow, whatever potions there are.
    /// It takes three sets of armour too low, or none at all from the enemies of level 18 on. The set of the player's own level
    /// and the two before it are never crushed (CrushingBlowTests). Every place that shows a fight says it before (CrushingText).
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>No enemy below this level lands one: the first evenings are safe, also without armour.</summary>
        public const int CrushingFromLevel = 18;
        /// <summary>That many levels an enemy has to be above the armour.</summary>
        public const int CrushingLevels = 30;
        /// <summary>An empty place counts as armour of this level: worse than the plainest piece.</summary>
        private const int EmptyPlaceLevel = -20;
        private const int LeastCrushing = 4, MoreCrushing = 3, MostCrushing = 60;

        public const string CrushingText = "One blow can take all your health here: your armor is far too weak. Better potions do not help.";
        public const string CrushedText = "Crushing blow: your armor is far too weak.";

        /// <summary>Of a hundred blows of this enemy that get through, so many take all health. 0 with armour that is not far too old.</summary>
        /// <param name="dungeon">Where it stands. The armour that is right for the dungeon is right for its strongest enemies too, so its own level counts there.</param>
        public int CrushingChance(CombatEnemyDefinition enemy, string styleId, DungeonDefinition dungeon = null)
        {
            if (enemy == null) return 0;
            int level = enemy.IsBoss ? enemy.Level - BossLevelsAbove : enemy.Level;
            if (dungeon != null) level = Math.Min(level, dungeon.RecommendedLevel);
            string style = ValidStyle(styleId);
            float armour = (Worn(style, WornSum.Level, piece => piece.RequiredSkillLevel - 1) + Worn(style, WornSum.Pieces, _ => 1 - EmptyPlaceLevel)) / (float)ArmourSlots.Length + EmptyPlaceLevel;
            float behind = level - armour - CrushingLevels;
            return level < CrushingFromLevel || behind < 0 ? 0 : Math.Min(MostCrushing, LeastCrushing + (int)(behind * MoreCrushing));
        }

        public bool CanBeCrushed(CombatEnemyDefinition enemy, string style) => CrushingChance(enemy, style) > 0;
        public bool CanBeCrushed(DungeonDefinition dungeon, string style) => dungeon != null && dungeon.Waves.Any(w => CrushingChance(w.Enemy, style, dungeon) > 0);
        /// <summary>In a raid or a dungeon done together.</summary>
        public bool CanBeCrushed(RaidBoss boss, string style) => boss != null && (boss.IsDungeon ? CanBeCrushed(boss.Dungeon, style) : Enumerable.Range(0, boss.Phases).Any(p => CanBeCrushed(boss.Foe(p, StyleLevel(style)), style)));
        /// <summary>In the fight that runs, or anywhere in the dungeon of now.</summary>
        public bool CanBeCrushedHere => CurrentEnemy != null && (activeDungeon != null ? CanBeCrushed(activeDungeon, ActiveSkillId) : CanBeCrushed(CurrentEnemy, ActiveSkillId));
        /// <summary>In the last fight that was begun: going back into it needs better armour, not potions.</summary>
        public bool CanBeCrushedInLastFight => LastFight.enemy != null ? CanBeCrushed(LastFight.enemy, LastFight.style) : CanBeCrushed(LastFight.dungeon, LastFight.style);

        /// <summary>The last blow was a crushing one.</summary>
        public bool WasCrushed { get; private set; }

        private bool RollsCrushing()
        {
            int chance = CrushingChance(CurrentEnemy, ActiveSkillId, activeDungeon);
            return chance > 0 && (unlucky || UnityEngine.Random.Range(0, 100) < chance);
        }

        /// <summary>The crushing blows to expect in an hour against this enemy: the blows that get through, by their chance.</summary>
        private double CrushesPerHour(CombatEnemyDefinition enemy, string style, DungeonDefinition dungeon = null) => CrushingChance(enemy, style, dungeon) is > 0 and var chance
            ? As(enemy, style, () => Forecast.Blows * Math.Max(.05, 1 - (BlockChancePercent + EvasionPercent) / 100.0) * 3600 / (EstimatedFightSeconds + RespawnDelaySeconds)) * chance / 100 : 0;
    }
}
