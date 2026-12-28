using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Which fights are open: what was beaten so far, what a fight asks for, and the maps that lead to a dungeon.</summary>
    public sealed partial class CombatManager
    {
        private const int DungeonMapRollSize = 1000;
        private const string DungeonMapOdds = "0.1%";
        /// <summary>Whoever beat its enemy this often gets the map with the next win. Without this one player in ten was still without it
        /// after 2,300 wins, and one in a hundred after 4,600.</summary>
        public const int MapForSure = 1000;
        private string MapWins(string enemyId) => $"for sure after {MapForSure:N0} wins, {System.Math.Min(Record(enemyId), MapForSure):N0} done";
        private static readonly (string DungeonId, string DungeonName, string EnemyId, string EnemyName)[] DungeonMaps =
        {
            ("ashen_sanctum", "Ashen Sanctum", "cave_troll", "Cave Troll"),
            ("tidal_court", "Tidal Court", "veil_jelly", "Veil Jelly"),
            ("clockwork_cellar", "The Clockmaker's Cellar", "reef_marauder", "Reef Marauder"),
            ("spiritwood_hollow", "Spiritwood Hollow", "frost_owl", "Frostveil Owl"),
            ("frostbound_crypt", "The Frostbound Crypt", "basalt_gargoyle", "Basalt Gargoyle"),
            ("void_citadel", "Citadel of the Black Sun", "dusk_wraith", "Dusk Wraith"),
            ("buried_sun", "Temple of the Buried Sun", "night_drake", "Night Drake"),
            ("starfall_raid", "Starfall Nest", "void_weaver", "Abyss Weaver")
        };

        // What opens an area or a dungeon: so many wins over an enemy, or one clear of a dungeon.
        private static readonly Dictionary<string, (string key, int goal, string names)> GateNeeds = new()
        {
            ["blight_acres"] = ("goblin_scout", 3, "Goblin Scouts"),
            ["bandit_trail"] = ("goblin_scout", 5, "Goblin Scouts"),
            ["misty_marsh"] = ("bandit_scout", 8, "Bandit Scouts"),
            ["ancient_caves"] = ("hobgoblin_camp", 1, "Ghelbak's Camp"),
            ["ember_crater"] = ("sunken_mine", 1, "Sunken Mine"),
            ["sunken_ruins"] = ("ash_drake", 20, "Ash Drakes"),
            ["spiritwood"] = ("tidal_court", 1, "Tidal Court"),
            ["obsidian_citadel"] = ("moon_stag", 30, "Moonlit Stags"),
            ["voidreach"] = ("spiritwood_hollow", 1, "Spiritwood Hollow"),
            ["sunken_mine"] = ("marsh_wolf", 10, "Marsh Wolves"),
            ["ashen_sanctum"] = ("crystal_golem", 15, "Crystal Golems"),
            ["tidal_court"] = ("ashen_sanctum", 1, "Ashen Sanctum"),
            ["clockwork_cellar"] = ("bell_crab", 20, "Bell Tower Crabs"),
            ["spiritwood_hollow"] = ("thorn_treant", 25, "Thorn Treants"),
            ["frostbound_crypt"] = ("obsidian_golem", 30, "Obsidian Golems"),
            ["void_citadel"] = ("blackguard", 35, "Veyra's Blackguards"),
            ["buried_sun"] = ("veil_magus", 45, "Veil Magi"),
            ["starfall_raid"] = ("night_drake", 50, "Night Drakes"),
        };

        internal readonly Dictionary<string,long> Records = new();
        /// <summary>How many times this enemy was defeated, or this dungeon cleared.</summary>
        /// <summary>
        /// The name a win is counted under everywhere: records, quests, gates, bounties, contracts and the monster book. The white stag stands in
        /// Spiritwood Hollow where one of his herd stood before the story was written anew, so he counts as one of them.
        /// </summary>
        public static string CountsAs(string enemyId) => enemyId == WhiteStag ? "moon_stag" : enemyId;
        internal const string WhiteStag = "white_stag";
        public long DefeatedCount(string id) => Record(CountsAs(id));
        /// <summary>Notes that a story step has been taken, which some dungeon gates wait for.</summary>
        public void Note(string key) => Records[key] = 1;
        private long Record(string key) => Records.TryGetValue(key, out long count) ? count : 0;
        public string Gate(string id)
        {
            string progressGate = GateNeeds.TryGetValue(id ?? "", out var need) ? Record(need.key) >= need.goal ? "" : need.goal == 1 ? $"Clear {ItemCatalog.DungeonInText(need.names)}" : $"Beat {need.goal} {need.names}: {Record(need.key)} done"
            : id switch
            {
                "starfall_summit" => Record("summit_map") > 0 ? "" : $"Find its map in the Citadel of the Black Sun: 25% each time, for sure on the 4th ({Record("void_citadel")} of 4 done)",
                "hollow_throne" => Record(LastAct.DungeonOpenRecord) > 0 ? "" : "Reach the last quest of the story",
                _ => ""
            };

            foreach (var map in DungeonMaps)
            {
                if (map.DungeonId != id) continue;
                // Existing profiles that completed this dungeon already earned access.
                if (Record(id) > 0) return "";
                if (Record(MapRecordId(id)) > 0) break;
                string mapGate = $"Find its map: {map.EnemyName} drops it ({DungeonMapOdds}, {MapWins(map.EnemyId)})";
                return progressGate.Length == 0 ? mapGate : $"{progressGate} · {mapGate}";
            }
            return progressGate;
        }

        /// <summary>
        /// The one thing to do now for a place that is still closed: what to beat, or who carries its map, with the id of the enemy
        /// or dungeon to go to. When that one is closed too, what opens it comes first. Null when the place is open, or when only
        /// the story opens it.
        /// </summary>
        public (string text, string targetId)? StepTo(string id)
        {
            for (int depth = 0; depth < 12; depth++) // deeper than any chain of the game
            {
                if (Gate(id).Length == 0) return null;
                (string text, string targetId) step;
                if (GateNeeds.TryGetValue(id, out var need) && Record(need.key) < need.goal)
                    step = (need.goal == 1 ? $"First clear {ItemCatalog.DungeonInText(need.names)}" : $"First beat {need.goal} {need.names}: {Record(need.key)} of {need.goal}", need.key);
                else if (System.Array.Find(DungeonMaps, m => m.DungeonId == id) is { DungeonId: not null } map)
                    step = ($"Find the map of {ItemCatalog.DungeonInText(map.DungeonName)}: the {map.EnemyName} carries it, for sure after {MapForSure:N0} wins ({System.Math.Min(Record(map.EnemyId), MapForSure):N0} done)", map.EnemyId);
                else if (id == "starfall_summit") step = ("Find the map of the summit in the Citadel of the Black Sun", "void_citadel");
                else return null;
                string place = PlaceOf(step.targetId);
                if (place == null || Gate(place).Length == 0) return step;
                id = place;
            }
            return null;
        }

        // The area an enemy lives in, or the dungeon itself.
        private string PlaceOf(string targetId) => database == null ? null
            : database.Dungeons.Any(d => d != null && d.Id == targetId) ? targetId
            : database.CombatAreas.FirstOrDefault(a => a != null && a.Enemies.Any(e => e != null && e.Id == targetId))?.Id;

        /// <summary>Gives the map of the dungeon where this enemy is the boss, if it has one.</summary>
        public void ShowTheWayTo(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId)) return;
            foreach (var map in DungeonMaps)
                if (database.Dungeons.Any(d => d != null && d.Id == map.DungeonId && d.Waves.LastOrDefault()?.Enemy?.Id == enemyId)) Records[MapRecordId(map.DungeonId)] = 1;
        }

        private static string MapRecordId(string dungeonId) => dungeonId + "_map";

        private bool IsMapMissing(string dungeonId) => Record(dungeonId) <= 0 && Record(MapRecordId(dungeonId)) <= 0;

        /// <summary>The map this area enemy can still drop, or an empty string when none is needed.</summary>
        public string MapHint(CombatEnemyDefinition enemy)
        {
            if (enemy == null) return "";
            foreach (var map in DungeonMaps)
                if (map.EnemyId == enemy.Id && IsMapMissing(map.DungeonId))
                    return $"{map.DungeonName} map · {DungeonMapOdds} each win, {MapWins(enemy.Id)}";
            return "";
        }

        /// <summary>A dungeon's map was found: its id and its name.</summary>
        public event System.Action<string, string> MapFound;

        private void TellMap(string dungeonId, string dungeonName)
        {
            away?.Maps.Add(dungeonName);
            MapFound?.Invoke(dungeonId, dungeonName);
        }

        private string DiscoverDungeonMap(CombatEnemyDefinition enemy)
        {
            foreach (var map in DungeonMaps)
            {
                if (map.EnemyId != enemy.Id || !IsMapMissing(map.DungeonId)) continue;
                if (Record(enemy.Id) < MapForSure && Random.Range(0, DungeonMapRollSize) != 0) break;
                Records[MapRecordId(map.DungeonId)] = 1;
                TellMap(map.DungeonId, map.DungeonName);
                return $" You found the map of {ItemCatalog.DungeonInText(map.DungeonName)}!";
            }
            return "";
        }

        /// <summary>Areas, enemies and dungeons check the level of the style used, so Defence 90 with Ranged 1 gets nowhere.</summary>
        public bool CanEnter(int requiredLevel, string style) => StyleLevel(style) >= requiredLevel;
    }
}
