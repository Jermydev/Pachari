using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The town's buildings and their upgrade levels. Every building goes from level 0
    /// (destroyed) to level 5 (grand); the art for each level is rendered by
    /// Art/Town/build_town.py, which uses the same ids. To add a building, add it here and to the
    /// town plan in build_town.py, then re-run the script.
    /// </summary>
    public static class TownCatalog
    {
        public const int MaxLevel = 5;

        /// <summary>The name of each level, 0 to <see cref="MaxLevel"/>.</summary>
        public static readonly IReadOnlyList<string> LevelNames = new[]
        {
            "Destroyed", "Run down", "Patched up", "Restored", "Fine", "Grand",
        };

        /// <summary>What each level looks like, 0 to <see cref="MaxLevel"/>.</summary>
        public static readonly IReadOnlyList<string> LevelDescriptions = new[]
        {
            "In ruins. Nothing in it works until it is rebuilt.",
            "Standing again, but in desperate need of repairs.",
            "Patched up: still rough, but holding together.",
            "Fully repaired and kept in good order.",
            "Well kept, with a few fine touches.",
            "As complete and grand as it can be.",
        };

        public sealed class Building
        {
            public string Id { get; }
            public string Name { get; }
            public string Description { get; }
            /// <summary>The level a new profile starts with.</summary>
            public int StartLevel { get; }
            /// <summary>What already works while the building is still in ruins, or null when nothing does.</summary>
            public string WorksInRuins { get; }

            public Building(string id, string name, string description, int startLevel, string worksInRuins = null)
            {
                Id = id;
                Name = name;
                Description = description;
                StartLevel = startLevel;
                WorksInRuins = worksInRuins;
            }
        }

        public static readonly IReadOnlyList<Building> Buildings = new[]
        {
            new Building("inn", "Inn", "Food, beds and news for travellers: the heart of the town.", 1),
            new Building("town_hall", "Town Hall", "Where the town is run: its records, its laws and its council.", 0),
            new Building("library", "Library", "Old books, maps and records, kept for anyone who can read them.", 0, "Research and the item library work from the Library / Research button above."),
            new Building("blacksmith", "Blacksmith", "A forge and an anvil for tools, nails, horseshoes and arms.", 0),
            new Building("tavern", "Tavern", "The town's bar: ale, music and a seat after a long day's work.", 0),
            new Building("apothecary", "Apothecary", "Herbs, salves and remedies, mixed by the town's healer.", 0),
            new Building("bakery", "Bakery", "A big stone oven that bakes bread for the whole town.", 0),
            new Building("market", "Market", "Stalls where farmers and traders sell their goods.", 0),
            new Building("chapel", "Chapel", "A small stone chapel with a bell tower, beside the old graveyard.", 0),
            new Building("watchtower", "Watchtower", "A lookout just outside town, keeping watch over the forest road.", 0),
        };

        private static Dictionary<string, Building> byId;

        /// <summary>The building with this id, or null.</summary>
        public static Building Find(string id)
        {
            if (id == null) return null;
            if (byId == null)
            {
                var map = new Dictionary<string, Building>();
                foreach (var building in Buildings) map[building.Id] = building;
                byId = map;
            }
            return byId.TryGetValue(id, out var found) ? found : null;
        }

        public static string LevelName(int level) =>
            level >= 0 && level < LevelNames.Count ? LevelNames[level] : "";

        public static string LevelDescription(int level) =>
            level >= 0 && level < LevelDescriptions.Count ? LevelDescriptions[level] : "";

        /// <summary>
        /// What the building card says about the building at a level. A ruin says what still works there,
        /// so the text is true for every building.
        /// </summary>
        public static string StateText(Building building, int level)
        {
            if (level == 0 && building?.WorksInRuins != null)
                return $"{LevelName(0)}: In ruins, but not out of use. {building.WorksInRuins}";
            return $"{LevelName(level)}: {LevelDescription(level)}";
        }
    }
}
