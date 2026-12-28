using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Where uncommon, rare and legendary gear, geodes and hollow logs come from. The places and chances are those of GearFinds.</summary>
    public static partial class ItemRoutes
    {
        private static void AddFinds(List<ItemRoute> routes, GameSession session, SkillDatabase database, ItemDefinition item)
        {
            if (GearFinds.WorkFindOf(item.Id) is { } find && database.Get(find.SkillId) is { } worker)
                routes.Add(new ItemRoute
                {
                    Text = find.SkillId == "mining" ? "Mine any rock" : "Chop any tree", Icon = worker.Icon, Link = Skill(worker), Open = session.Skills.GetLevel(worker.Id) >= find.FromLevel,
                    Note = $"{Percent(GearFinds.FindPercent)} chance, {worker.DisplayName} level {find.FromLevel} to {find.ToLevel}",
                });

            // The order is that of the list: work first, then fights, then the merchant.
            int order = 400;
            var rarity = item.GearRarity;
            foreach (var (place, detail) in GearFinds.PlacesOf(item, database))
            {
                var route = new ItemRoute { Text = place, Note = "", Icon = GearFinds.IconOf(place, database), Order = order++ };
                switch (place)
                {
                    case "Geodes": Opened(route, "Open a geode", "crystal_geode", "mining"); break;
                    case "Hollow Logs": Opened(route, "Open a hollow log", "mossy_hollow_log", "woodcutting"); break;
                    case "Fishing":
                        var waters = database.Get("fishing").Actions.Where(w => GearFinds.ForWater(w).Of(rarity) > 0).OrderBy(w => w.RequiredLevel).ToList();
                        if (waters.Count == 0) break;
                        route.Text = $"Fish at {waters[0].DisplayName} or deeper waters";
                        route.Note = $"level {waters[0].RequiredLevel}";
                        route.Open = waters[0].IsUnlocked(session.Skills);
                        route.Icon = database.Get("fishing").Icon;
                        route.Link = route.Open ? new SearchEntry { Group = SearchGroup.Recipes, Id = waters[0].Id, Extra = "fishing", Name = waters[0].DisplayName } : Skill(database.Get("fishing"));
                        break;
                    case "Dungeon chests":
                        (route.Text, route.Note, route.Link) = ("Dungeon chests", Chance(Won(GearFinds.DungeonChest)), DungeonLink(database));
                        route.Icon = database.Dungeons.FirstOrDefault(d => d?.Chest != null)?.Chest.Icon ?? route.Icon;
                        break;
                    case "Golden enemies":
                        (route.Text, route.Note, route.Link) = ("A golden enemy, now and then, at every place", Chance(Won(GoldenEnemies.Gear)), Page("fight"));
                        break;
                    case "Raid bosses":
                        (route.Text, route.Note, route.Link) = ("Weekend raids", Chance(Won(GearFinds.RaidBossWin)), Page("party"));
                        route.Icon = null; // the screen knows the picture of the party page
                        break;
                    case "Endless Tower":
                        (route.Text, route.Note) = ("Rewards of the Endless Tower", Chance(Won(GearFinds.TowerReward)));
                        route.Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = "tower", Extra = "tower", Name = "" };
                        route.Open = session.Skills.GetLevel(session.CampStyle) >= TowerCatalog.MinimumLevel;
                        break;
                    case "Treasure maps":
                        (route.Text, route.Note, route.Link) = ("Treasure maps", Chance(Won(TreasureMaps.Gear, false)), Page("journal.map"));
                        break;
                    case "Gloam Peddler":
                        (route.Text, route.Note) = ("The Gloam Peddler, now and then", $"{GearFinds.MerchantPrice(rarity):N0} gold");
                        break;
                    default: // a skill whose work turns it up
                        if (database.Skills.FirstOrDefault(s => s != null && s.DisplayName == place) is not { } skill) { route.Note = detail; break; }
                        (route.Text, route.Note, route.Icon, route.Link) = (skill.Id == "farming" ? "Harvest any crop" : $"Any {skill.DisplayName} work", "a tiny chance each time", skill.Icon, Skill(skill));
                        break;
                }
                routes.Add(route);
            }

            string Chance(GearOdds odds) => $"{Percent(odds.Of(rarity))} chance of a{(rarity == GearRarity.Uncommon ? "n" : "")} {GearPerks.RarityName(rarity).ToLowerInvariant()} piece";
            GearOdds Won(GearOdds odds, bool fight = true) => GearFinds.WithLater(odds, GearFinds.AnyWork, database, fight, GearFinds.IsOnlyFromFights(item));
            void Opened(ItemRoute route, string text, string itemId, string skillId) => (route.Text, route.Note, route.Item) =
                (text, Chance(GearFinds.OpeningNow(skillId, database)) + (item.EquipmentSkillId == skillId ? $", half for {database.Get(skillId)?.DisplayName}" : ""), database.FindItem(itemId));
        }

        private static SearchEntry DungeonLink(SkillDatabase database) => database.Dungeons.FirstOrDefault(d => d != null) is { } first
            ? new SearchEntry { Group = SearchGroup.Dungeons, Id = first.Id, Name = first.DisplayName } : Page("fight");

        /// <summary>What a chest, geode or hollow log can hold besides its own list: gold and gear.</summary>
        public static List<ItemRoute> GearInside(SkillDatabase database, ItemDefinition item)
        {
            var inside = new List<ItemRoute>();
            var find = GearFinds.WorkFindOf(item?.Id);
            var odds = find != null ? GearFinds.OpeningNow(find.SkillId, database)
                : item != null && database.DungeonForChest(item.Id) != null ? GearFinds.WithLater(GearFinds.DungeonChest, GearFinds.AnyWork, database, fight: true) : default;
            if (find != null) inside.Add(new ItemRoute { Text = "Gold", Note = $"{find.LeastGold:N0} to {find.MostGold:N0}, every time" });
            foreach (var rarity in new[] { GearRarity.Uncommon, GearRarity.Rare, GearRarity.Legendary })
                if (odds.Of(rarity) > 0)
                    inside.Add(new ItemRoute { Text = $"{(rarity == GearRarity.Uncommon ? "An" : "A")} {GearPerks.RarityName(rarity).ToLowerInvariant()} piece of gear", Note = $"{(find == null ? "up to " : "")}{Percent(odds.Of(rarity))} chance", Rarity = rarity });
            return inside;
        }
    }
}
