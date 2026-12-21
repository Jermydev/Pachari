using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Who asks for an item beside the recipes: the town, the tool upgrades and the raids. Read from their own lists, so a new
    /// need shows up by itself. The same for every player: what is still open for one of them is in ItemRoutes.
    /// </summary>
    public static class GoodsUses
    {
        public const string Town = "Town", Tools = "Tool upgrades", Raids = "Raids";

        public static IEnumerable<(string place, string detail)> Of(string itemId, SkillDatabase database)
        {
            if (string.IsNullOrEmpty(itemId) || database == null) yield break;
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    foreach (var need in TownNeeds.For(building.Id, level))
                        if (need.ItemId == itemId) yield return (Town, $"{building.Name} level {level} needs {need.Count:N0}");
            foreach (var upgrade in ToolUpgrades.All(database))
                foreach (var cost in upgrade.Materials)
                    if (cost.ItemId == itemId) yield return (Tools, $"{upgrade.DisplayName} needs {cost.Count:N0}");
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                foreach (var supply in boss.Supplies)
                    if (supply.ItemId == itemId) yield return (Raids, $"{boss.Name} needs {supply.PerPlayer:N0} from each player");
        }
    }
}
