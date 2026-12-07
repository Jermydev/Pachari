using System;
using System.Collections.Generic;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// How far each town building has been rebuilt, for one profile. A new profile starts every
    /// building at its <see cref="TownCatalog.Building.StartLevel"/>: the inn at level 1, the rest
    /// destroyed (level 0). Ids that are not in <see cref="TownCatalog"/> are ignored.
    /// </summary>
    public class TownState
    {
        private readonly Dictionary<string, int> levels = new();

        /// <summary>Raised with the building's id and its new level whenever a level changes.</summary>
        public event Action<string, int> LevelChanged;

        public TownState()
        {
            foreach (var building in TownCatalog.Buildings) levels[building.Id] = building.StartLevel;
        }

        /// <summary>The building's level; 0 for an unknown id.</summary>
        public int GetLevel(string id) => id != null && levels.TryGetValue(id, out int level) ? level : 0;

        /// <summary>
        /// Sets a building's level, clamped to 0..<see cref="TownCatalog.MaxLevel"/>.
        /// True if the level changed; false for an unknown id or the same level.
        /// </summary>
        public bool SetLevel(string id, int level)
        {
            if (id == null || !levels.TryGetValue(id, out int current)) return false;
            level = Math.Max(0, Math.Min(TownCatalog.MaxLevel, level));
            if (level == current) return false;
            levels[id] = level;
            LevelChanged?.Invoke(id, level);
            return true;
        }

        /// <summary>Puts a building back to the level a new profile starts with.</summary>
        public bool ResetLevel(string id)
        {
            var building = TownCatalog.Find(id);
            return building != null && SetLevel(id, building.StartLevel);
        }

        /// <summary>Puts every building back to the level a new profile starts with.</summary>
        public void ResetAll()
        {
            foreach (var building in TownCatalog.Buildings) SetLevel(building.Id, building.StartLevel);
        }

        /// <summary>Every building's level added up.</summary>
        public int TotalLevels
        {
            get
            {
                int total = 0;
                foreach (int level in levels.Values) total += level;
                return total;
            }
        }

        public int MaxTotalLevels => TownCatalog.Buildings.Count * TownCatalog.MaxLevel;

        /// <summary>Every building and its level, in catalog order, for saving.</summary>
        public IEnumerable<TownBuildingEntry> All
        {
            get
            {
                foreach (var building in TownCatalog.Buildings)
                    yield return new TownBuildingEntry { id = building.Id, level = levels[building.Id] };
            }
        }

        /// <summary>
        /// Loads saved levels. Buildings missing from the save (an older save, or one added since)
        /// keep their start level; unknown ids are skipped. Raises no events.
        /// </summary>
        public void Restore(IEnumerable<TownBuildingEntry> entries)
        {
            if (entries == null) return;
            foreach (var entry in entries)
                if (entry.id != null && levels.ContainsKey(entry.id))
                    levels[entry.id] = Math.Max(0, Math.Min(TownCatalog.MaxLevel, entry.level));
        }
    }
}
