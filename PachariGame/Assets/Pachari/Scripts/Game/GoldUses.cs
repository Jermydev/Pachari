using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Where something can be got, and the page that opens for it.</summary>
    public sealed class ItemPlace
    {
        /// <summary>"Ironjaw Hound in Bandit Trail", "Mining, level 27".</summary>
        public string Text = "";
        /// <summary>The player can go there now.</summary>
        public bool Open;
        public SearchEntry Link;

        /// <summary>The words for a line that names the item already: "Farming" and not "Wheat in Farming" after "Wheat".</summary>
        public string Beside(ItemDefinition item) =>
            item != null && Text.StartsWith(item.DisplayName + " in ", System.StringComparison.Ordinal) ? Text.Substring(item.DisplayName.Length + 4) : Text;
    }

    /// <summary>Finds the best place for a material: one that is open to the player before one that is not yet.</summary>
    public static class ItemPlaces
    {
        public static ItemPlace Find(GameSession session, SkillDatabase database, string itemId)
        {
            var item = database?.FindItem(itemId);
            if (session == null || item == null) return null;
            ItemPlace best = null;
            double bestWorth = double.MinValue;
            void Consider(ItemPlace place, double worth)
            {
                if (place.Open) worth += 1e6; // whatever is open comes first
                if (worth > bestWorth) (best, bestWorth) = (place, worth);
            }

            // Gathered or crafted. The fights among a combat skill's own actions are from an old version and have no page.
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    bool main = action.Item == item;
                    if (!main && action.Byproducts.All(b => b.item != item) && action.ChanceDrops.All(d => d.item != item)) continue;
                    bool open = action.IsUnlocked(session.Skills);
                    Consider(new ItemPlace { Open = open, Text = open ? $"{action.DisplayName} in {skill.DisplayName}" : $"{skill.DisplayName}, level {action.RequiredLevel}",
                        Link = new SearchEntry { Group = open ? SearchGroup.Recipes : SearchGroup.Skills, Id = open ? action.Id : skill.Id, Extra = skill.Id, Name = action.DisplayName } },
                        (main ? 5000 : 1000) - action.RequiredLevel);
                }

            // Fish come up in a water, crops grow on a plot.
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                ItemPlace On(bool open, string text) => new() { Open = open, Text = text, Link = new SearchEntry { Group = SearchGroup.Skills, Id = skill.Id, Extra = skill.Id, Name = skill.DisplayName } };
                foreach (var water in skill.Actions.Where(a => a != null && a.RodTables.Any(t => t.catches.Any(c => c.item == item))))
                {
                    bool open = water.IsUnlocked(session.Skills);
                    Consider(On(open, open ? $"{water.DisplayName} in {skill.DisplayName}" : $"{skill.DisplayName}, level {water.RequiredLevel}"), 5000 - water.RequiredLevel);
                }
                foreach (var crop in skill.Crops.Where(c => c != null && c.ProduceItem == item))
                {
                    bool open = session.Skills.GetLevel(skill.Id) >= crop.RequiredLevel;
                    Consider(On(open, open ? $"{crop.DisplayName} in {skill.DisplayName}" : $"{skill.DisplayName}, level {crop.RequiredLevel}"), 5000 - crop.RequiredLevel);
                }
            }

            string style = BestStyle(session);
            if (GearFinds.IsFound(item)) ConsiderFinds(session, database, item, style, Consider);
            foreach (var area in database.CombatAreas.Where(a => a != null))
                foreach (var enemy in area.Enemies.Where(e => e != null))
                    if (enemy.Drops.FirstOrDefault(d => d?.Item == item) is { } drop)
                    {
                        bool open = session.Combat.CanEnter(area.RequiredLevel, style) && session.Combat.CanEnter(enemy.Level, style) && session.Combat.Gate(area.Id).Length == 0;
                        double each = drop.ChancePercent / 100.0 * (drop.MinimumQuantity + drop.MaximumQuantity) / 2;
                        Consider(new ItemPlace { Open = open, Text = $"{enemy.DisplayName} in {area.DisplayName}" + (open ? "" : $" (level {System.Math.Max(enemy.Level, area.RequiredLevel)})"),
                            Link = new SearchEntry { Group = SearchGroup.Areas, Id = area.Id, Name = area.DisplayName } }, open ? each * 10 - enemy.Level / 10.0 : -enemy.Level);
                    }
            foreach (var dungeon in database.Dungeons.Where(d => d != null && d.ChestDrops.Any(c => c?.Item == item)))
            {
                bool open = string.IsNullOrEmpty(session.Combat.WhyNotDungeon(dungeon, style));
                Consider(new ItemPlace { Open = open, Text = $"the chest of {dungeon.DisplayName}" + (open ? "" : $" (level {dungeon.RecommendedLevel})"),
                    Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = dungeon.Id, Name = dungeon.DisplayName } }, -dungeon.RecommendedLevel - .5);
            }
            return best;
        }

        // Gear that is found while working, in geodes and hollow logs, or in the chests of dungeons. Its own skill comes first.
        private static void ConsiderFinds(GameSession session, SkillDatabase database, ItemDefinition item, string style, System.Action<ItemPlace, double> consider)
        {
            void Skill(string id, string text, double worth)
            {
                if (database.Get(id) is { } skill)
                    consider(new ItemPlace { Open = true, Text = text, Link = new SearchEntry { Group = SearchGroup.Skills, Id = id, Extra = id, Name = skill.DisplayName } }, worth);
            }
            if (item.EquipmentSkillId == "fishing")
            {
                var waters = database.Get("fishing").Actions.Where(a => GearFinds.ForWater(a).Of(item.GearRarity) > 0).OrderBy(a => a.RequiredLevel).ToList();
                if (waters.LastOrDefault(a => a.IsUnlocked(session.Skills)) is { } water)
                    Skill("fishing", $"{water.DisplayName} in Fishing, now and then", 900);
            }
            else if (item.EquipmentSkillId == "farming") Skill("farming", "a Farming harvest, now and then", 900);
            else if (GearFinds.FindsWhileWorking(item.EquipmentSkillId))
                Skill(item.EquipmentSkillId, $"working in {database.Get(item.EquipmentSkillId)?.DisplayName}, now and then", 900);
            if (item.EquipmentSkillId != GearFinds.Fighters)
                Skill(item.EquipmentSkillId == "woodcutting" ? "woodcutting" : "mining", item.EquipmentSkillId == "woodcutting" ? "Hollow Logs from Woodcutting" : "Geodes from Mining", 800);
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
            {
                bool open = string.IsNullOrEmpty(session.Combat.WhyNotDungeon(dungeon, style));
                consider(new ItemPlace { Open = open, Text = $"dungeon chests, such as {dungeon.DisplayName}" + (open ? "" : $" (level {dungeon.RecommendedLevel})"),
                    Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = dungeon.Id, Name = dungeon.DisplayName } }, open ? 100 + dungeon.RecommendedLevel : -dungeon.RecommendedLevel - .5);
            }
        }

        private static string BestStyle(GameSession session) =>
            RaidFighter.Styles.OrderByDescending(s => session.Skills.GetLevel(s)).First();
    }

    /// <summary>One good thing to do with gold now.</summary>
    public sealed class GoldUse
    {
        public string Title = "", Detail = "", Button = "";
        public SearchEntry Link;
        /// <summary>Set when a click can buy it at once.</summary>
        public ToolUpgrade Buy;
    }

    /// <summary>
    /// A few things worth the gold a player has now: an upgrade that can be bought, one that only waits for a material and
    /// where that is found, the town building that is nearest, more bank space when the bank is nearly full, and a new look.
    /// </summary>
    public static class GoldUses
    {
        public const int Most = 3;

        public static bool CanBuy(GameSession session, ToolUpgrade upgrade) => Waits(session, upgrade) &&
            upgrade.Materials.All(c => !session.IsLocked(c.ItemId) && session.Inventory.Count(c.ItemId) >= c.Count);

        // Everything but the materials is there.
        private static bool Waits(GameSession session, ToolUpgrade upgrade) =>
            !session.Tools.Owns(upgrade.Id) && session.Gold >= upgrade.GoldCost && session.UpgradeLevel(upgrade) >= upgrade.RequiredLevel &&
            (upgrade.PreviousId == null || session.Tools.Owns(upgrade.PreviousId));

        public static IEnumerable<ToolUpgrade> Ready(GameSession session, SkillDatabase database) =>
            session == null ? Enumerable.Empty<ToolUpgrade>() : ToolUpgrades.All(database).Where(u => CanBuy(session, u));

        public static List<GoldUse> For(GameSession session, SkillDatabase database)
        {
            var uses = new List<GoldUse>();
            if (session == null || database == null) return uses;
            // Space comes first once the bank is nearly full, and is not mentioned before.
            if (BankSpace.IsNearlyFull(session.Inventory) && BankSpace.CheapestFor(session, database) is { } space)
                uses.Add(new GoldUse { Title = space.FullName, Detail = $"{space.EffectSummary}. {session.Inventory.UsedSlots:N0} of {session.Inventory.Capacity:N0} slots are in use.", Button = $"Buy · {space.GoldCost:N0} gold", Buy = space });
            var open = ToolUpgrades.All(database).Where(u => !u.IsBankSpace && Waits(session, u)).ToList();
            // The dearest one that can be paid is the one the player has been saving for.
            if (open.Where(u => CanBuy(session, u)).OrderByDescending(u => u.GoldCost).FirstOrDefault() is { } ready)
                uses.Add(new GoldUse { Title = ready.DisplayName, Detail = $"{ready.EffectSummary}.", Button = $"Buy · {ready.GoldCost:N0} gold", Buy = ready });
            if (Nearest(session, database, open) is { } material) uses.Add(material);
            if (Building(session, database) is { } building) uses.Add(building);
            if (Wardrobe.Items.Where(l => !session.Wardrobe.Owns(l.Id) && l.GoldCost * 4 <= session.Gold).OrderByDescending(l => l.GoldCost).FirstOrDefault() is { } look)
                uses.Add(new GoldUse { Title = look.Name, Detail = $"A new look for {look.GoldCost:N0} gold. It changes nothing but how you look.", Button = "Show me",
                    Link = new SearchEntry { Group = SearchGroup.Shop, Extra = "outfit", Id = look.Id, Name = look.Name } });
            return uses.Take(Most).ToList();
        }

        // An upgrade that is paid for but for some loot, when that loot can be had now.
        private static GoldUse Nearest(GameSession session, SkillDatabase database, List<ToolUpgrade> open)
        {
            foreach (var upgrade in open.Where(u => !CanBuy(session, u)).OrderBy(u => u.GoldCost).ThenByDescending(u => session.UpgradeLevel(u)))
            {
                var missing = upgrade.Materials.Where(c => session.Inventory.Count(c.ItemId) < c.Count).ToList();
                var places = missing.Select(c => ItemPlaces.Find(session, database, c.ItemId)).ToList();
                if (missing.Count == 0 || places.Any(p => p == null || !p.Open)) continue;
                string needs = string.Join(" and ", missing.Select((c, i) => $"{c.Count - session.Inventory.Count(c.ItemId):N0} more {database.FindItem(c.ItemId)?.DisplayName} ({places[i].Beside(database.FindItem(c.ItemId))})"));
                return new GoldUse { Title = upgrade.DisplayName, Detail = $"{upgrade.EffectSummary}. {upgrade.GoldCost:N0} gold and {needs}.", Button = "Go there", Link = places[0].Link };
            }
            return null;
        }

        private static GoldUse Building(GameSession session, SkillDatabase database)
        {
            TownCatalog.Building best = null;
            double most = -1;
            foreach (var building in TownCatalog.Buildings)
            {
                var needs = session.Town.NextNeeds(building.Id);
                if (needs.Count == 0 || session.Gold < session.Town.Remaining(building.Id, 0)) continue;
                double share = 0;
                for (int i = 1; i < needs.Count; i++)
                    share += System.Math.Min(1.0, (session.Town.Given(building.Id, i) + session.Inventory.Count(needs[i].ItemId)) / (double)needs[i].Count);
                share = share / System.Math.Max(1, needs.Count - 1) - session.Town.GetLevel(building.Id) * .01; // the lower level first
                if (share > most) (best, most) = (building, share);
            }
            if (best == null) return null;
            int level = session.Town.GetLevel(best.Id) + 1;
            var left = new List<string>();
            var all = session.Town.NextNeeds(best.Id);
            for (int i = 0; i < all.Count; i++)
                if (session.Town.Remaining(best.Id, i) is > 0 and var rest)
                    left.Add(all[i].IsGold ? $"{rest:N0} gold" : $"{rest:N0} {database.FindItem(all[i].ItemId)?.DisplayName}");
            return new GoldUse { Title = $"{best.Name}, level {level}", Detail = $"{TownBonuses.Describe(best.Id, level)}. Give {string.Join(", ", left)}.", Button = "Go to town",
                Link = new SearchEntry { Group = SearchGroup.Town, Id = best.Id, Name = best.Name } };
        }
    }
}
