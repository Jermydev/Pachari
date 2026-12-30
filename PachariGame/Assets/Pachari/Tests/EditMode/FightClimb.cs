using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>
    /// The way of a fighter from level 1 to 99 without any bonus, worked out with the game's own estimates: always the enemy
    /// that pays the most XP among those that can be held all night, in gear that a crafter makes for that level. Used by
    /// FightClimbTests; its long tables are explicit tests there.
    /// </summary>
    public static class FightClimb
    {
        /// <summary>An hour of one fight. The XP is the written one: no gear, no upgrade and no meal adds to it.</summary>
        public struct Hour
        {
            public string Name;
            public int EnemyLevel;
            public double Xp, DefenceXp, Kills, EnemyGold, Loot, Potions, PotionCost;
            public ItemDefinition Potion;
            public double Gain => EnemyGold + Loot - PotionCost;
        }

        /// <summary>The levels of the crafted armour sets.</summary>
        public static readonly int[] Tiers = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };

        /// <summary>A fighter of one style in crafted gear of the level, or in armour this many sets older. Every place is open.</summary>
        public static GameSession Fighter(SkillDatabase database, int level, int defence, int olderArmour = 0, int olderWeapon = 0)
        {
            int Older(int from, int steps)
            {
                int tier = Array.FindLastIndex(Tiers, t => t <= from);
                return steps <= 0 ? from : Tiers[Math.Max(0, tier - steps)];
            }
            var session = RaidSimulation.Crafted(database, Older(level, olderWeapon), 0);
            var armour = RaidSimulation.Crafted(database, Older(level, olderArmour), 0); // armour goes by the fighting style
            foreach (string style in RaidFighter.Styles)
                foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                {
                    session.Equipment.Unequip(style, slot, session.Inventory);
                    session.Equipment.Restore(style, slot, armour.Equipment.GetItemId(style, slot), database, 99);
                }
            session.Equipment.Unequip("defence", EquipmentSlot.Tool, session.Inventory);
            if (armour.Equipment.GetItemId("defence", EquipmentSlot.Tool) is { } shield) session.Equipment.Restore("defence", EquipmentSlot.Tool, shield, database, 99);
            foreach (string id in RaidFighter.Styles) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            session.Skills.SetXp("defence", XpTable.XpForLevel(defence));
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id)))
                session.Combat.Records[gate] = 1000;
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
            return session;
        }

        /// <summary>The potions a fighter of this level can have, with Alchemy as high: those of the shop at its price, or brewed at what they would sell for.</summary>
        public static List<(ItemDefinition potion, double price)> Potions(SkillDatabase database, int level, bool brews)
        {
            var kinds = ShopCatalog.GetOffers(database).Where(o => o.Category == ShopCatalog.PotionsCategory && (PotionPlaces.BrewLevel(database, o.Item) is var needs && (needs < GameSession.PotionsForAll || needs <= level)))
                .Select(o => (o.Item, o.GoldCost / (double)o.UnitsPerPurchase)).ToList();
            if (brews)
                foreach (var brew in database.Get("alchemy").Actions.Where(a => a?.Item != null && a.Item.Id.EndsWith("_health_potion") && a.RequiredLevel <= level))
                {
                    kinds.RemoveAll(k => k.Item == brew.Item);
                    kinds.Add((brew.Item, brew.Item.BaseValue));
                }
            return kinds;
        }

        private static double LootOf(CombatEnemyDefinition enemy) =>
            enemy.Drops.Where(d => d?.Item != null).Sum(d => d.ChancePercent / 100.0 * (d.MinimumQuantity + d.MaximumQuantity) / 2 * d.Item.ValueEach);

        private static double ChestOf(DungeonDefinition dungeon) =>
            dungeon.ChestDrops.Where(d => d?.Item != null).Sum(d => d.ChancePercent / 100.0 * (d.MinimumQuantity + d.MaximumQuantity) / 2 * d.Item.BaseValue);

        private static double PlainDefence(GameSession session, SkillDatabase database, string style) =>
            session.Combat.EstimatedXpPerHour("defence") * 100 / (100 + session.Equipment.SkillXpBonusPercent("defence", database) + (session.Combat.SetFor(style)?.XpPercent ?? 0));

        /// <summary>Puts the cheapest potion that is strong enough into the hour. False when there is none.</summary>
        private static bool Drink(GameSession session, List<(ItemDefinition potion, double price)> kinds, Func<ItemDefinition, bool> strong, ref Hour hour)
        {
            var weakest = kinds.OrderBy(k => k.potion.HealingAmount).First().potion;
            if (session.Combat.PotionsForTime(weakest, 3600) == 0) return true;
            double cheapest = double.MaxValue;
            foreach (var (potion, price) in kinds)
            {
                double each = session.Combat.PotionsForTime(potion, 360000) / 115.0; // the shop's 15% to spare is not drunk
                if (each * price >= cheapest || !strong(potion)) continue;
                cheapest = each * price;
                (hour.Potion, hour.Potions, hour.PotionCost) = (potion, each, cheapest);
            }
            return hour.Potion != null;
        }

        private static void Fill(GameSession session, SkillDatabase database, string best)
        {
            var potion = database.FindItem(best);
            session.Inventory.Set(best, 1000000);
            session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory);
        }

        /// <summary>Who changes to the right kind for each enemy: a mage does. A ranger who changes the points is as quick, but the tables go by one who never does.</summary>
        internal static string[] WhoChanges = { "magic" };

        private static void Bring(GameSession session, string style, Func<CombatDamageType, double> hits)
        {
            if (!WhoChanges.Contains(style)) return;
            session.Combat.Stop();
            session.Combat.TakeType(DamageTypes.Of(style).Where(session.Combat.IsOpen).OrderBy(hits).First());
        }

        private static void Bring(GameSession session, string style, CombatEnemyDefinition enemy) =>
            Bring(session, style, t => 1 / (1 + enemy.Spot.Bonus(t) / 100.0) / enemy.Spot.HitChance(t));

        /// <summary>Every enemy of the areas that can be held all night, the best XP first. Who buys the potions leaves out those that eat more than half of the gold.</summary>
        public static List<Hour> Fights(SkillDatabase database, GameSession session, string style, bool brews, int most = 1, string only = null)
        {
            var found = new List<(CombatAreaDefinition area, CombatEnemyDefinition enemy, double kills)>();
            Fill(session, database, "divine_health_potion"); // strong enough for all: only the time a fight takes counts here
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies.Where(e => only == null || e.Id == only))
                {
                    Bring(session, style, enemy);
                    if (session.Combat.StartAreaCombat(area, enemy, style)) found.Add((area, enemy, session.Combat.EstimatedKillsPerHour));
                }
            var kinds = Potions(database, session.Combat.StyleLevel(style), brews);
            var hours = new List<Hour>();
            foreach (var (area, enemy, kills) in found.OrderByDescending(f => f.kills * f.enemy.ExperienceReward))
            {
                Bring(session, style, enemy);
                if (!session.Combat.StartAreaCombat(area, enemy, style)) continue;
                var hour = new Hour
                {
                    Name = enemy.Id, EnemyLevel = enemy.Level, Kills = kills, Xp = kills * enemy.ExperienceReward * GuardRules.StyleXpPercent(session.Combat.StanceOf(style)) / 100, DefenceXp = PlainDefence(session, database, style),
                    EnemyGold = kills * CombatManager.GoldFor(enemy), Loot = kills * LootOf(enemy),
                };
                if (!Drink(session, kinds, p => session.Combat.IsStrongEnough(p, enemy, style), ref hour)) continue;
                if (!brews && only == null && hour.PotionCost > (hour.EnemyGold + hour.Loot) / 2) continue;
                hours.Add(hour);
                if (hours.Count >= most) break;
            }
            session.Combat.Stop();
            return hours;
        }

        /// <summary>The same for the dungeons, run after run, with what their chests hold.</summary>
        public static List<Hour> Dungeons(SkillDatabase database, GameSession session, string style, bool brews)
        {
            Fill(session, database, "divine_health_potion");
            var kinds = Potions(database, session.Combat.StyleLevel(style), brews);
            var hours = new List<Hour>();
            foreach (var dungeon in database.Dungeons)
            {
                Bring(session, style, t => CombatManager.HitsToClear(dungeon, t));
                if (!session.Combat.StartDungeon(dungeon, style)) continue;
                int wins = dungeon.Waves.Sum(w => w.Count);
                double kills = session.Combat.EstimatedKillsPerHour, runs = kills / wins;
                var hour = new Hour
                {
                    Name = dungeon.Id, EnemyLevel = dungeon.RecommendedLevel, Kills = kills, DefenceXp = PlainDefence(session, database, style),
                    Xp = runs * dungeon.Waves.Sum(w => (double)w.Count * w.Enemy.ExperienceReward),
                    EnemyGold = runs * dungeon.Waves.Sum(w => (double)w.Count * CombatManager.GoldFor(w.Enemy)),
                    Loot = runs * (dungeon.Waves.Sum(w => w.Count * LootOf(w.Enemy)) + ChestOf(dungeon)),
                };
                if (Drink(session, kinds, p => session.Combat.IsStrongEnough(p, dungeon, style), ref hour)) hours.Add(hour);
                session.Combat.Stop();
            }
            return hours.OrderByDescending(h => h.Xp).ToList();
        }

        /// <summary>The whole way: the best hour at every level from 1 to 98, and the hours it takes to come there.</summary>
        public static (Hour[] best, double[] hours, int[] defence) Climb(SkillDatabase database, string style, bool brews = true, int olderArmour = 0, Stance stance = Stance.Attack)
        {
            var key = (style, brews, olderArmour, stance);
            return climbs.TryGetValue(key, out var climb) ? climb : climbs[key] = Walk(database, style, brews, olderArmour, stance);
        }

        // Several tests look at the same way to 99. It hangs on the data of the game only, and a change of that starts the editor's code anew or is a new run.
        private static readonly Dictionary<(string, bool, int, Stance), (Hour[] best, double[] hours, int[] defence)> climbs = new();

        private static (Hour[] best, double[] hours, int[] defence) Walk(SkillDatabase database, string style, bool brews, int olderArmour, Stance stance)
        {
            var best = new Hour[99];
            var hours = new double[100];
            var defence = new int[100];
            double defenceXp = 0;
            for (int level = 1; level < 99; level++)
            {
                defence[level] = Math.Clamp(Enumerable.Range(1, 99).Last(l => XpTable.XpForLevel(l) <= defenceXp), 1, 99);
                var session = Fighter(database, level, defence[level], olderArmour);
                session.Combat.SetStance(style, stance);
                best[level] = Fights(database, session, style, brews).FirstOrDefault();
                double time = (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / best[level].Xp;
                hours[level + 1] = hours[level] + time;
                defenceXp += best[level].DefenceXp * time;
            }
            defence[99] = Enumerable.Range(1, 99).Last(l => XpTable.XpForLevel(l) <= defenceXp);
            return (best, hours, defence);
        }

        /// <summary>The hours to each level in gathering without any bonus, the five skills on average.</summary>
        public static double[] GatheringHours(SkillDatabase database)
        {
            var hours = new double[100];
            var skills = new[] { "mining", "woodcutting", "fishing", "herbalism", "hunting" };
            for (int level = 1; level < 99; level++)
                hours[level + 1] = hours[level] + skills.Average(id => (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level))
                    / (3600 * UpgradeBuyer.Gathering(database.Get(id), level).Max(w => w.Xp / w.OwnSeconds)));
            return hours;
        }

        /// <summary>The gold an hour of gathering is worth at a level: the best of the five skills, and the five on average.</summary>
        public static (double best, double average) GatheringGold(SkillDatabase database, int level)
        {
            var each = new[] { "mining", "woodcutting", "fishing", "herbalism", "hunting" }
                .Select(id => 3600 * UpgradeBuyer.Gathering(database.Get(id), level).Max(w => w.Gold / w.OwnSeconds)).ToList();
            return (each.Max(), each.Average());
        }

        // Tables --------------------------------------------------------------------------------------

        public static string ClimbTable(SkillDatabase database, string style, bool brews = true)
        {
            var text = new StringBuilder();
            var gathering = GatheringHours(database);
            var (best, hours, defence) = Climb(database, style, brews);
            text.AppendLine($"{style}: {hours[99] / 24:0.0} days to 99 ({(brews ? "brewed" : "bought")} potions), Defense {defence[99]} then; hours to 10/15/20/30/40/50: " +
                string.Join(" / ", new[] { 10, 15, 20, 30, 40, 50 }.Select(l => $"{hours[l]:0.0}")));
            text.AppendLine("bands 1-15 15-30 30-40 40-50 50-60 60-70 70-80 80-90 90-99 in % of the time, fights / gathering: " +
                string.Join("  ", new[] { (1, 15), (15, 30), (30, 40), (40, 50), (50, 60), (60, 70), (70, 80), (80, 90), (90, 99) }
                    .Select(b => $"{100 * (hours[b.Item2] - hours[b.Item1]) / hours[99]:0.0}/{100 * (gathering[b.Item2] - gathering[b.Item1]) / gathering[99]:0.0}")));
            foreach (int level in new[] { 1, 3, 5, 8, 10, 12, 15, 18, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 98 })
            {
                var hour = best[level];
                var gold = GatheringGold(database, level);
                text.AppendLine($"{level} (def {defence[level]}) {hour.Name} {hour.EnemyLevel}: {hour.Xp / 1000:N1}k xp, def {hour.DefenceXp / 1000:N1}k, {hour.Kills:0} wins | gold {hour.EnemyGold:N0} + loot {hour.Loot:N0} - {hour.Potions:0} {hour.Potion?.Id.Replace("_health_potion", "")} {hour.PotionCost:N0} = {hour.Gain:N0} | gathering {gold.best:N0} avg {gold.average:N0} = {hour.Gain / gold.best:0.00}");
            }
            return text.ToString();
        }

        /// <summary>The XP with what the gear adds, the health lost in an hour and the potion for one enemy, in armour and a weapon some sets older. No name: every potion is too weak.</summary>
        public static (string name, double xp, double lost, ItemDefinition potion) InGear(SkillDatabase database, string style, int level, string enemyId, int olderArmour, int olderWeapon, bool brews = true)
        {
            var session = Fighter(database, level, level, olderArmour, olderWeapon);
            var hour = Fights(database, session, style, brews, 1, enemyId).FirstOrDefault();
            if (hour.Name == null) return default;
            double gear = 1 + (session.Equipment.SkillXpBonusPercent(style, database) + (session.Combat.SetFor(style)?.XpPercent ?? 0)) / 100.0;
            return (hour.Name, hour.Xp * gear, hour.Potions * (hour.Potion?.HealingAmount ?? 0), hour.Potion);
        }

        /// <summary>The best enemy for a level, in the gear of the level and in older gear.</summary>
        public static string ArmourTable(SkillDatabase database, string style)
        {
            var text = new StringBuilder();
            foreach (int level in new[] { 25, 35, 45, 55, 65, 75, 85, 93, 98 })
            {
                string foe = Fights(database, Fighter(database, level, level), style, true).First().Name;
                var now = InGear(database, style, level, foe, 0, 0);
                text.Append($"{style} {level} {foe}: {now.xp / 1000:N0}k, lost {now.lost:N0} {now.potion?.Id.Replace("_health_potion", "")}");
                foreach (var (armour, weapon, name) in new[] { (1, 1, "all -1"), (1, 0, "armour -1"), (2, 0, "armour -2"), (3, 0, "armour -3") })
                {
                    var old = InGear(database, style, level, foe, armour, weapon);
                    var bought = InGear(database, style, level, foe, armour, weapon, false);
                    text.Append(old.name == null ? $" | {name} TOO WEAK" : $" | {name} xp {100 * old.xp / now.xp:0}% lost {(now.lost > 0 ? old.lost / now.lost : 0):0.0}x {old.potion?.Id.Replace("_health_potion", "")}{(bought.name == null ? " (bought: TOO WEAK)" : "")}");
                }
                text.AppendLine();
            }
            return text.ToString();
        }

        /// <summary>The best dungeon beside the best area.</summary>
        public static string DungeonTable(SkillDatabase database, string style)
        {
            var text = new StringBuilder();
            foreach (int level in new[] { 15, 30, 45, 60, 75, 90, 98 })
            {
                var session = Fighter(database, level, level);
                var area = Fights(database, session, style, true).First();
                text.AppendLine($"{style} {level} area {area.Name} {area.Xp / 1000:N1}k, gain {area.Gain:N0}: " + string.Join(", ", Dungeons(database, session, style, true).Take(4)
                    .Select(d => $"{d.Name} {100 * d.Xp / area.Xp:0}% xp, gold {d.EnemyGold:N0}+{d.Loot:N0}-{d.PotionCost:N0} = {d.Gain / area.Gain:0.0}x")));
            }
            return text.ToString();
        }
    }
}
