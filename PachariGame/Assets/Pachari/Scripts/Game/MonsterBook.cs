using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A hunting ground in the monster book: a combat area or a dungeon, with the enemies met there.</summary>
    public sealed class MonsterPlace
    {
        public string Id { get; }
        public string Name { get; }
        public bool IsDungeon { get; }
        public IReadOnlyList<CombatEnemyDefinition> Enemies { get; }
        public MonsterPlace(string id, string name, bool dungeon, IEnumerable<CombatEnemyDefinition> enemies)
        { Id = id; Name = name; IsDungeon = dungeon; Enemies = enemies.Where(e => e != null).GroupBy(e => e.Id).Select(g => g.First()).ToList(); }
    }

    /// <summary>
    /// The monster book. Every enemy has four steps by kills (10, 100, 500 and 2,000; a boss 1, 5, 20 and 50). An enemy that
    /// only lives in dungeons goes by the steps of a boss: some stand there once a run, and nobody runs a dungeon 2,000 times.
    /// When every enemy of an area (or dungeon) has all four, that place is finished and pays +1% gold from its
    /// enemies for good. Gold only: never damage, defence or health. Nothing is saved: the kills come from the
    /// combat records, so a profile from before this feature has its steps at once.
    /// </summary>
    public sealed class MonsterBook
    {
        public static readonly int[] Steps = { 10, 100, 500, 2000 };
        public static readonly int[] BossSteps = { 1, 5, 20, 50 };
        /// <summary>The gold bonus for each finished place the enemy lives in.</summary>
        public const int PlaceGoldPercent = 1;

        private readonly Func<string, long> kills;
        private readonly List<MonsterPlace> places = new();
        private readonly Dictionary<string, List<MonsterPlace>> placesOf = new(StringComparer.Ordinal);
        private readonly HashSet<string> inAreas = new(StringComparer.Ordinal);

        public IReadOnlyList<MonsterPlace> Places => places;

        public MonsterBook(SkillDatabase database, Func<string, long> kills)
        {
            this.kills = kills ?? (_ => 0);
            if (database == null) return;
            foreach (var area in database.CombatAreas)
                if (area != null)
                {
                    Add(new MonsterPlace(area.Id, area.DisplayName, false, area.Enemies));
                    foreach (var enemy in area.Enemies) if (enemy != null) inAreas.Add(enemy.Id);
                }
            foreach (var dungeon in database.Dungeons)
                if (dungeon != null) Add(new MonsterPlace(dungeon.Id, dungeon.DisplayName, true, dungeon.Waves.Select(w => w?.Enemy)));
        }

        private void Add(MonsterPlace place)
        {
            places.Add(place);
            foreach (var enemy in place.Enemies)
            {
                string counted = CombatManager.CountsAs(enemy.Id);
                if (!placesOf.TryGetValue(counted, out var list)) placesOf[counted] = list = new List<MonsterPlace>();
                list.Add(place);
            }
        }

        public int[] StepsFor(CombatEnemyDefinition enemy) => enemy != null && (enemy.IsBoss || !inAreas.Contains(CombatManager.CountsAs(enemy.Id))) ? BossSteps : Steps;

        public int StepsDone(CombatEnemyDefinition enemy, long killed)
        {
            int done = 0;
            foreach (int step in StepsFor(enemy)) if (killed >= step) done++;
            return done;
        }

        /// <summary>The kills for the next step, or 0 when all four are done.</summary>
        public int NextStep(CombatEnemyDefinition enemy, long killed)
        {
            foreach (int step in StepsFor(enemy)) if (killed < step) return step;
            return 0;
        }

        public long Kills(string enemyId) => kills(enemyId);

        public IReadOnlyList<MonsterPlace> PlacesOf(string enemyId) =>
            placesOf.TryGetValue(CombatManager.CountsAs(enemyId) ?? "", out var list) ? list : (IReadOnlyList<MonsterPlace>)Array.Empty<MonsterPlace>();

        /// <summary>How many of the place's enemies have all four steps.</summary>
        public int FinishedEnemies(MonsterPlace place) => place.Enemies.Count(e => StepsDone(e, kills(e.Id)) >= 4);

        // The titles ask this every second, so plain loops that stop at the first enemy still missing.
        public bool IsFinished(MonsterPlace place)
        {
            for (int i = 0; i < place.Enemies.Count; i++)
                if (StepsDone(place.Enemies[i], kills(place.Enemies[i].Id)) < 4) return false;
            return place.Enemies.Count > 0;
        }

        public int FinishedPlaces
        {
            get
            {
                int finished = 0;
                for (int i = 0; i < places.Count; i++) if (IsFinished(places[i])) finished++;
                return finished;
            }
        }

        /// <summary>The gold bonus from this enemy: 1% for each finished place it lives in.</summary>
        public int GoldPercent(string enemyId)
        {
            int percent = 0;
            foreach (var place in PlacesOf(enemyId)) if (IsFinished(place)) percent += PlaceGoldPercent;
            return percent;
        }

        /// <summary>All the bonuses together, for the page: the most gold bonus a single enemy can give if every place is finished is the same for each place.</summary>
        public int TotalGoldPercentFromPlaces => FinishedPlaces * PlaceGoldPercent;

        public static string WeaknessText(CombatEnemyDefinition enemy) =>
            KindsText(enemy.WeakTo);
        /// <summary>What hits it less often and does less.</summary>
        public static string ResistsText(CombatEnemyDefinition enemy) => KindsText(enemy.Spot.Wrong);
        private static string KindsText(IReadOnlyList<CombatDamageType> kinds) => kinds.Count > 0 ? DamageWords.Upper(DamageWords.Kinds(kinds)) : "Nothing";
    }
}
