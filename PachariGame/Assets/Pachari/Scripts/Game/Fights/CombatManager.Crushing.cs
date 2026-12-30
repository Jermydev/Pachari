using System;
using System.Linq;
using Pachari.Items;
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
        /// <summary>
        /// The same for a dungeon and a style. A fall can take a worn piece, and then good armour is suddenly far too weak: the empty places are
        /// named, so that nobody looks for a better set. Not when all of it is far too weak: a piece like the others would not help then.
        /// </summary>
        private string CrushingTextFor(DungeonDefinition dungeon, string style)
        {
            var empty = ArmourSlots.Where(slot => equipment?.GetItemId(style, slot) is not { Length: > 0 }).Select(PlaceName).ToList();
            int worn = ArmourSlots.Length - empty.Count;
            return empty.Count == 0 || worn == 0 || dungeon.Waves.Any(w => w.Enemy != null && ChanceAgainst(CrushingLevelOf(w.Enemy, dungeon), 1f + (ArmourLevel(style) - 1f) * ArmourSlots.Length / worn) > 0) ? CrushingText
                : $"One blow can take all your health here: you wear no {string.Join(" and no ", empty)}. Better potions do not help.";
        }

        private static string PlaceName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Helmet => "helmet", EquipmentSlot.Chest => "chest armor", EquipmentSlot.Legs => "leg armor", _ => "boots"
        };

        public const string CrushedText = "Crushing blow: your armor is far too weak.";

        /// <summary>Of a hundred blows of this enemy that get through, so many take all health. 0 with armour that is not far too old.</summary>
        /// <param name="dungeon">Where it stands. The armour that is right for the dungeon is right for its strongest enemies too, so its own level counts there.</param>
        public int CrushingChance(CombatEnemyDefinition enemy, string styleId, DungeonDefinition dungeon = null) =>
            enemy == null ? 0 : CrushingChance(CrushingLevelOf(enemy, dungeon), styleId);

        private static int CrushingLevelOf(CombatEnemyDefinition enemy, DungeonDefinition dungeon)
        {
            int level = enemy.IsBoss ? enemy.Level - BossLevelsAbove : enemy.Level;
            return dungeon != null ? Math.Min(level, dungeon.RecommendedLevel) : level;
        }

        private int CrushingChance(int level, string styleId)
        {
            string style = ValidStyle(styleId);
            float armour = (Worn(style, WornSum.Level, piece => piece.RequiredSkillLevel - 1) + Worn(style, WornSum.Pieces, _ => 1 - EmptyPlaceLevel)) / (float)ArmourSlots.Length + EmptyPlaceLevel;
            return ChanceAgainst(level, armour);
        }

        private static int ChanceAgainst(int level, float armour)
        {
            float behind = level - armour - CrushingLevels;
            return level < CrushingFromLevel || behind < 0 ? 0 : Math.Min(MostCrushing, LeastCrushing + (int)(behind * MoreCrushing));
        }

        public bool CanBeCrushed(CombatEnemyDefinition enemy, string style) => CrushingChance(enemy, style) > 0;
        public bool CanBeCrushed(DungeonDefinition dungeon, string style) => dungeon != null && dungeon.Waves.Any(w => CrushingChance(w.Enemy, style, dungeon) > 0);
        /// <summary>In a raid or a dungeon done together.</summary>
        public bool CanBeCrushed(RaidBoss boss, string style) => boss != null && (boss.IsDungeon ? CanBeCrushed(boss.Dungeon, style) : Enumerable.Range(0, boss.Phases).Any(p => CanBeCrushed(boss.Foe(p, BestStyleLevel), style)));
        /// <summary>The highest of the three fighting styles. The weekend giant is as strong as this, also for a weaker style.</summary>
        public int BestStyleLevel => Math.Max(skills.GetLevel("melee"), Math.Max(skills.GetLevel("ranged"), skills.GetLevel("magic")));

        /// <summary>
        /// What the pages of raids, the giant and group dungeons say about crushing blows: for the style of now, and for the others the
        /// player could change to, because every style has armour of its own. Empty when there is nothing to fear.
        /// </summary>
        public string CrushingWarning(RaidBoss boss, string style) => CrushingWarning(s => CanBeCrushed(boss, s), style);
        /// <summary>The same in the fight, where the class can not be changed any more.</summary>
        public string CrushingNow(RaidBoss boss, string style) => CanBeCrushed(boss, style) ? CrushingText : "";
        /// <summary>The same for one enemy, as on a floor of the tower.</summary>
        public string CrushingWarning(CombatEnemyDefinition enemy, string style) => CrushingWarning(s => CanBeCrushed(enemy, s), style);

        private string CrushingWarning(Func<string, bool> isCrushed, string style)
        {
            var others = RaidFighter.Styles.Where(s => s != style && CanFightWith(s) && isCrushed(s)).Select(StyleName).ToList();
            if (!isCrushed(style)) return others.Count == 0 ? "" : $"Do not change to {string.Join(" or ", others)}: your armor for it is far too weak, and one blow can take all your health.";
            return others.Count == 0 ? CrushingText : $"{CrushingText} The same as a {string.Join(" or a ", others)}.";
        }

        /// <summary>From this level of a style on a fighter without armour is told what waits for them: their own enemies are strong enough for it soon.</summary>
        public const int NoArmourFromLevel = 8;

        /// <summary>For somebody who wears no armour at all for this style: from which enemies on that is deadly. Empty for beginners and with a piece on.</summary>
        public string NoArmourNote(string styleId)
        {
            string style = ValidStyle(styleId);
            if (StyleLevel(style) < NoArmourFromLevel || Worn(style, WornSum.Pieces, _ => 1 - EmptyPlaceLevel) > 0) return "";
            int first = CrushingFromLevel;
            while (first < XpTable.MaxLevel && CrushingChance(first, style) == 0) first++;
            return $"You wear no armor. From enemies of level {first} on, one blow can take all your health.";
        }

        /// <summary>The first floor of the Endless Tower with crushing blows for this style; 0 when there is none.</summary>
        public int FirstCrushingFloor(string style)
        {
            for (int floor = 1; ; floor++)
            {
                bool boss = TowerCatalog.IsBossFloor(floor);
                int level = TowerCatalog.LevelOf(floor);
                if (CrushingChance(boss ? level - BossLevelsAbove : level, style) > 0) return floor;
                if (level >= XpTable.MaxLevel && !boss) return 0; // the levels rise no further
            }
        }

        /// <summary>What the gate of the tower says before the climb.</summary>
        public string TowerWarning(string style) => FirstCrushingFloor(style) switch
        {
            0 => "", 1 => CrushingText,
            var floor => $"From floor {floor} on one blow can take all your health: your {StyleName(style)} armor is far too weak there. Better potions do not help."
        };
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
