using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>One way to get an item or one thing it is used for, and the page that opens for it.</summary>
    public sealed class ItemRoute
    {
        public string Text = "", Note = "";
        /// <summary>The player can go there and do it now.</summary>
        public bool Open = true;
        public Texture2D Icon;
        /// <summary>The page; null when there is none.</summary>
        public SearchEntry Link;
        /// <summary>Another item to read about, such as the chest it is in.</summary>
        public ItemDefinition Item;
        /// <summary>For a line about gear in general: its colour.</summary>
        public GearRarity Rarity;
        internal double Order;
    }

    /// <summary>
    /// Where an item comes from and what it is for, read from the live game data, so new items, chests and recipes show up by
    /// themselves. What the player can do now comes first.
    /// </summary>
    public static partial class ItemRoutes
    {
        public static List<ItemRoute> Sources(GameSession session, SkillDatabase database, ItemDefinition item)
        {
            var routes = new List<ItemRoute>();
            if (session == null || database == null || item == null) return routes;
            bool workFind = GearFinds.WorkFindOf(item.Id) != null; // any rock or tree: one line in AddFinds says it all
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    string how = null;
                    if (action.Item == item && !action.CatchesFromTool) how = "";
                    else if (action.Byproducts.Any(b => b.item == item)) how = "comes along with it";
                    else if (!workFind && action.ChanceDrops.Where(d => d.item == item).Select(d => d.chancePercent).DefaultIfEmpty(0).Max() is > 0 and var chance) how = $"{Percent(chance)} chance";
                    else if (action.RodTables.Any(t => t.catches != null && t.catches.Any(c => c.item == item))) how = "with the right rod";
                    if (how != null) routes.Add(Action(session, action, how, action.Item != null && how.Length == 0 ? action.Item.Icon : skill.Icon, how.Length == 0 ? 0 : 200));
                }
                foreach (var action in skill.SecretActions.Where(a => a != null && a.Item == item))
                    routes.Add(session.Secrets.Knows(action.Id) ? Action(session, action, "", item.Icon, 0)
                        : new ItemRoute { Text = "Made with a secret recipe", Note = "you have not found it yet", Icon = skill.Icon, Order = 10, Link = Page("journal.recipes") });
                foreach (var crop in skill.Crops.Where(c => c != null && c.ProduceItem == item))
                {
                    bool open = session.Skills.GetLevel(skill.Id) >= crop.RequiredLevel;
                    routes.Add(new ItemRoute { Text = $"Grow {crop.DisplayName}", Note = $"{skill.DisplayName} level {crop.RequiredLevel}", Open = open, Icon = skill.Icon, Order = crop.RequiredLevel, Link = Skill(skill) });
                }
            }
            if (ShopCatalog.FindOffer(item.Id, database) is { } offer)
                routes.Add(new ItemRoute { Text = "Buy it in the Shop", Open = session.WhyNotSold(offer.Item).Length == 0, Note = session.WhyNotSold(offer.Item).Length > 0 ? offer.Item.IsRune ? $"from Mage level {offer.Item.RequiredSkillLevel}" : $"from Alchemy level {PotionPlaces.BrewLevel(database, offer.Item)}" : offer.UnitsPerPurchase > 1 ? $"{offer.UnitsPerPurchase:N0} for {offer.GoldCost:N0} gold" : $"{offer.GoldCost:N0} gold", Order = 50,
                    Link = new SearchEntry { Group = SearchGroup.Shop, Id = item.Id, Name = item.DisplayName, Extra = ShopTabs.KeyFor(offer) } });

            if (item.Id == TravelingMerchant.RelicId)
            {
                int from = TravelingMerchant.RelicLevel - TravelingMerchant.LevelRange;
                routes.Add(new ItemRoute { Text = "The Gloam Peddler, now and then", Note = $"{TravelingMerchant.RelicPrice:N0} gold" + (session.Combat.CombatLevel < from ? $", from Combat level {from}" : ""),
                    Open = TravelingMerchant.SellsRelicAt(session.Combat.CombatLevel) });
            }

            string style = session.CampStyle;
            foreach (var area in database.CombatAreas.Where(a => a != null))
                foreach (var enemy in area.Enemies.Where(e => e != null))
                    if (enemy.Drops.Where(d => d?.Item == item).OrderByDescending(d => d.ChancePercent).FirstOrDefault() is { } drop)
                        routes.Add(new ItemRoute { Text = $"{enemy.DisplayName} in {area.DisplayName}", Note = $"{Percent(drop.ChancePercent)} chance, level {Math.Max(enemy.Level, area.RequiredLevel)}", Icon = enemy.Icon, Order = 100 - drop.ChancePercent + enemy.Level / 100.0,
                            Open = session.Combat.CanEnter(Math.Max(enemy.Level, area.RequiredLevel), style) && session.Combat.Gate(area.Id).Length == 0,
                            Link = new SearchEntry { Group = SearchGroup.Areas, Id = area.Id, Name = area.DisplayName } });
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
            {
                string how = null;
                if (dungeon.Chest == item) how = "the chest at the end";
                else if (dungeon.ChestDrops.Where(d => d?.Item == item).Select(d => (double)d.ChancePercent).DefaultIfEmpty(0).Max() is > 0 and var chest) how = $"{Percent(chest)} chance from its chest";
                else if (dungeon.Waves.Where(w => w?.Enemy != null).SelectMany(w => w.Enemy.Drops).Any(d => d?.Item == item)) how = "dropped on the way";
                if (how != null)
                    routes.Add(new ItemRoute { Text = dungeon.DisplayName, Note = $"{how}, level {dungeon.RecommendedLevel}", Icon = dungeon.Chest != null ? dungeon.Chest.Icon : null, Order = 120 + dungeon.RecommendedLevel,
                        Open = string.IsNullOrEmpty(session.Combat.WhyNotDungeon(dungeon, style)), Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = dungeon.Id, Name = dungeon.DisplayName } });
            }
            foreach (var chest in database.AllItems.Where(i => i != null && i.IsChest && i != item))
                if (chest.ChestLoot.Where(d => d.item == item).Select(d => (double)d.chancePercent).DefaultIfEmpty(0).Max() is > 0 and var chance)
                    routes.Add(new ItemRoute { Text = $"Open {ItemCatalog.WithArticle(chest.DisplayName)}", Note = $"{Percent(chance)} chance", Icon = chest.Icon, Item = chest, Order = 150, Open = session.Inventory.Count(chest.Id) > 0 });
            if ((RaidCatalog.ForShard(item.Id) ?? RaidCatalog.ForGear(item.Id)) is { } boss)
                routes.Add(new ItemRoute { Text = boss.Name, Note = $"weekend raid, level {boss.MinimumLevel}", Order = 160, Open = session.Raids.InCamp, Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = boss.Id, Name = boss.Name, Extra = "raid" } });
            AddFinds(routes, session, database, item);
            if (Contracts.Goods.FirstOrDefault(g => g.ItemId == item.Id) is { } reward)
                routes.Add(new ItemRoute { Text = $"{Contracts.HunterName}'s rewards", Note = $"{reward.Price:N0} contract marks", Order = 60, Open = session.Contracts.IsOpen, Link = Page("contracts") });
            foreach (var quest in session.Quests.Definitions)
                if (session.Quests.GetProgress(quest.Id)?.claimed != true && session.Quests.GetResolvedRewards(quest).Any(r => r.item == item))
                    routes.Add(new ItemRoute { Text = session.Quests.IsAhead(quest) ? $"A later quest of act {quest.ActNumber}" : $"Quest: {quest.Title}", Note = "reward", Order = 300 + quest.ActNumber, Open = session.Quests.GetProgress(quest.Id) != null || session.Quests.IsUnlocked(quest),
                        Link = session.Quests.IsAhead(quest) ? null : new SearchEntry { Group = SearchGroup.Quests, Id = quest.Id, Name = quest.Title } });
            return Sorted(routes);
        }

        /// <summary>The gathering work for this item, when that is the only open place that gives it; null when there are more, or another kind.</summary>
        public static SkillAction OnlyWork(GameSession session, SkillDatabase database, ItemDefinition item)
        {
            // Opening a chest is no place, and a quest pays once.
            var open = Sources(session, database, item).Where(r => r.Open && r.Link != null && r.Link.Group != SearchGroup.Quests).ToList();
            if (open.Count != 1 || open[0].Link.Group != SearchGroup.Recipes) return null;
            var work = database.FindAction(open[0].Link.Id);
            return work != null && work.Item == item && work.Skill.Group == SkillGroup.Gathering && !work.CatchesFromTool ? work : null;
        }

        /// <summary>"Used in: Herbed Fillet Parcel": what is made with an item, the first of it by level; empty when nothing is.</summary>
        public static string UsedInLine(SkillDatabase database, ItemDefinition item)
        {
            const int named = 2;
            if (database == null || item == null) return "";
            var made = database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat).SelectMany(s => s.Actions)
                .Where(a => a?.Item != null && a.Item != item && a.Category != "Relics" && a.Ingredients.Any(i => i.Accepts(item)))
                .OrderBy(a => a.RequiredLevel).Select(a => a.Item.DisplayName).Distinct().ToList();
            return made.Count == 0 ? "" : "Used in: " + string.Join(", ", made.Take(named)) + (made.Count > named ? $" and {made.Count - named} more" : "");
        }

        public static List<ItemRoute> Uses(GameSession session, SkillDatabase database, ItemDefinition item)
        {
            var routes = new List<ItemRoute>();
            if (session == null || database == null || item == null) return routes;
            if (item.IsEquipment && !item.IsForAnySkill && database.Get(item.EquipmentSkillId) is { } wearer)
            {
                bool fights = wearer.Group == SkillGroup.Combat;
                string note = item.RequiredSkillLevel > 1 ? $"{(item.WearStyle != null ? item.WearStyleName + " " : "")}level {item.RequiredSkillLevel}" : "";
                if (item.ArmourStyle is { } style && session.Combat.EquipLevel(wearer.Id, item) >= item.RequiredSkillLevel && GearPath.WaitsBehind(session, database, style, item) is { } set)
                    note = $"your {set.Name} set is better until you have more pieces";
                routes.Add(new ItemRoute { Text = item.IsRune ? AmmoWords.CastWith : fights ? $"Wear it as a {ItemDefinition.ClassName(wearer.Id)}" : $"Wear it for {wearer.DisplayName}", Note = note, Icon = wearer.Icon, Order = -10, Open = session.Combat.EquipLevel(wearer.Id, item) >= item.RequiredSkillLevel,
                    Link = fights ? Skill(wearer) : new SearchEntry { Group = SearchGroup.Pages, Id = "equipment." + wearer.Id } });
            }
            else if (item.IsForAnySkill) routes.Add(new ItemRoute { Text = "Wear it in a ring slot", Note = "fits any skill", Order = -10 });
            if (BrewCatalog.Of(item.Id) is { } brew) routes.Add(new ItemRoute { Text = "Drink it", Note = brew.Line, Order = -9, Link = Page("bank") });
            if (item.HasSkillBuff) routes.Add(new ItemRoute { Text = "Eat it for a bonus", Note = database.Get(item.SkillBuffSkillId)?.DisplayName ?? "", Order = -9, Link = Page("bank") });
            if (item.HealingAmount > 0) routes.Add(new ItemRoute { Text = "Heals you in a fight", Note = $"{item.HealingAmount:N0} health", Order = -8, Link = Page("fight") });
            if (item.IsChest || database.DungeonForChest(item.Id) != null) routes.Add(new ItemRoute { Text = "Open it in your bank", Order = -7, Link = Page("bank") });

            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null && a.Ingredients.Any(i => i.Accepts(item))))
                    routes.Add(Action(session, action, "", action.Item != null ? action.Item.Icon : skill.Icon, action.Category == "Relics" ? 500 : 0));
                foreach (var crop in skill.Crops.Where(c => c != null && c.SeedItem == item))
                    routes.Add(new ItemRoute { Text = $"Plant it for {crop.DisplayName}", Note = $"{skill.DisplayName} level {crop.RequiredLevel}", Icon = skill.Icon, Open = session.Skills.GetLevel(skill.Id) >= crop.RequiredLevel, Link = Skill(skill) });
            }
            foreach (var quest in session.Quests.Shown)
                if (quest.Parts.FirstOrDefault(p => p.Kind == QuestPartKind.Bring && p.TargetId == item.Id) is { } part && session.Quests.LeftOf(quest, part) is > 0 and var left)
                    routes.Add(new ItemRoute { Text = $"Quest: {quest.Title}", Note = $"needs {left:N0}", Order = 100 + quest.Stop / 10.0, Open = session.Quests.IsUnlocked(quest),
                        Link = new SearchEntry { Group = SearchGroup.Quests, Id = quest.Id, Name = quest.Title } });
            foreach (var building in TownCatalog.Buildings)
            {
                // The first level still to come that asks for it: the next one is open, a later one is something to save for.
                int next = session.Town.GetLevel(building.Id) + 1;
                var waits = TownConditions.Holding(session, building.Id);
                for (int level = next; level <= TownCatalog.MaxLevel; level++)
                {
                    var need = TownNeeds.For(building.Id, level).FirstOrDefault(n => n.ItemId == item.Id);
                    if (need.ItemId == null) continue;
                    routes.Add(new ItemRoute { Text = $"Build the {building.Name}", Note = $"level {level} needs {need.Count:N0}{(waits == null ? "" : $", first {waits.Short(session)}")}", Order = 110 + level, Open = level == next && waits == null, Link = new SearchEntry { Group = SearchGroup.Town, Id = building.Id, Name = building.Name } });
                    break;
                }
            }
            foreach (var upgrade in ToolUpgrades.All(database).Where(u => !session.Tools.Owns(u.Id) && u.Materials.Any(m => m.ItemId == item.Id)))
                routes.Add(new ItemRoute { Text = $"Upgrade: {upgrade.DisplayName}", Note = $"needs {upgrade.Materials.First(m => m.ItemId == item.Id).Count:N0}", Order = 120 + upgrade.RequiredLevel, Open = session.UpgradeLevel(upgrade) >= upgrade.RequiredLevel,
                    Link = new SearchEntry { Group = SearchGroup.Shop, Id = upgrade.Id, Extra = "upgrade", Name = upgrade.DisplayName } });
            foreach (var boss in RaidCatalog.Bosses.Where(b => b.Supplies.Any(s => s.ItemId == item.Id)))
                routes.Add(new ItemRoute { Text = $"Supplies for {ItemCatalog.InText(boss.Name)}", Note = $"weekend raid, level {boss.MinimumLevel}", Order = 160, Open = session.Raids.InCamp, Link = new SearchEntry { Group = SearchGroup.Dungeons, Id = boss.Id, Name = boss.Name, Extra = "raid" } });
            if (RaidCatalog.ForShard(item.Id) is { } shard)
                routes.Add(new ItemRoute { Text = $"Make a piece of {ItemCatalog.InText(shard.Name)}'s gear", Note = $"{RaidCatalog.ShardsForGear} shards, in your bank", Order = -5, Link = Page("bank") });
            return Sorted(routes);
        }

        private static ItemRoute Action(GameSession session, SkillAction action, string how, Texture2D icon, double order)
        {
            bool open = action.IsUnlocked(session.Skills);
            string level = $"{action.Skill.DisplayName} level {action.RequiredLevel}";
            return new ItemRoute
            {
                Text = action.DisplayName, Note = how.Length > 0 ? $"{how}, {level}" : level, Open = open, Icon = icon, Order = order + action.RequiredLevel,
                Link = open ? new SearchEntry { Group = SearchGroup.Recipes, Id = action.Id, Extra = action.Skill.Id, Name = action.DisplayName } : Skill(action.Skill),
            };
        }

        private static List<ItemRoute> Sorted(List<ItemRoute> routes) => routes.OrderByDescending(r => r.Open).ThenBy(r => r.Order).ToList();
        private static SearchEntry Skill(SkillDefinition skill) => new() { Group = SearchGroup.Skills, Id = skill.Id, Name = skill.DisplayName };
        private static SearchEntry Page(string id) => new() { Group = SearchGroup.Pages, Id = id };
        private static string Percent(double chance) => chance >= 1 ? $"{chance:0.#}%" : $"{chance:0.##}%";
    }
}
