using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The chance of each rarity, in percent, for one opening, one win or one action.</summary>
    public readonly struct GearOdds
    {
        public readonly double Uncommon, Rare, Legendary;
        public GearOdds(double uncommon, double rare, double legendary) { Uncommon = uncommon; Rare = rare; Legendary = legendary; }
        public double Of(GearRarity rarity) => rarity switch
        { GearRarity.Uncommon => Uncommon, GearRarity.Rare => Rare, GearRarity.Legendary => Legendary, _ => 0 };
        public double Total => Uncommon + Rare + Legendary;
        public GearOdds Times(double factor) => new(Uncommon * factor, Rare * factor, Legendary * factor);
        public bool IsNone => Total <= 0;
    }

    /// <summary>
    /// Where uncommon, rare and legendary gear comes from, with every chance in one place. The crafted sets come from recipes;
    /// everything else is found here. A busy player sees an uncommon piece every hour or two, a rare
    /// one about every 10 hours and a legendary one about every 60 to 100 hours (GearFindTests measures it).
    /// </summary>
    public static class GearFinds
    {
        /// <summary>Something to open that turns up at work: a geode in a rock, a hollow log among the trees.</summary>
        public sealed class WorkFind
        {
            public readonly string Id, SkillId;
            public readonly int FromLevel, ToLevel, LeastGold, MostGold;
            public WorkFind(string id, string skillId, int from, int to, int leastGold, int mostGold)
            { Id = id; SkillId = skillId; FromLevel = from; ToLevel = to; LeastGold = leastGold; MostGold = mostGold; }
        }

        /// <summary>The chance of a geode or hollow log with every action.</summary>
        public const float FindPercent = 1f;

        public static readonly IReadOnlyList<WorkFind> WorkFinds = new[]
        {
            new WorkFind("dusty_geode", "mining", 1, 29, 40, 120),
            new WorkFind("crystal_geode", "mining", 30, 59, 150, 450),
            new WorkFind("starlit_geode", "mining", 60, 99, 400, 1200),
            new WorkFind("small_hollow_log", "woodcutting", 1, 29, 40, 120),
            new WorkFind("mossy_hollow_log", "woodcutting", 30, 59, 150, 450),
            new WorkFind("glowing_hollow_log", "woodcutting", 60, 99, 400, 1200),
        };

        public static WorkFind WorkFindFor(string skillId, int level) =>
            WorkFinds.FirstOrDefault(f => f.SkillId == skillId && level >= f.FromLevel && level <= f.ToLevel);
        public static WorkFind WorkFindOf(string itemId) => WorkFinds.FirstOrDefault(f => f.Id == itemId);

        // ---- Chances ----

        /// <summary>One opened geode or hollow log.</summary>
        public static readonly GearOdds Opening = new(6, .8, .1);
        /// <summary>
        /// Whose gear one of them holds: half of the time that of the skill that turned it up, else that of any skill. Miners and
        /// woodcutters find gear in no other way while they work.
        /// </summary>
        public static string OwnerIn(WorkFind find, Random random) => find != null && random.Next(2) == 0 ? find.SkillId : AnyWork;
        /// <summary>
        /// One dungeon chest. A dungeon can run again and again by itself, 20 to 65 times an hour in gear of its level, so one chest
        /// holds little: over the hours it comes to the pace above (GearFindTests).
        /// </summary>
        public static readonly GearOdds DungeonChest = new(2, .25, .04);
        /// <summary>A dungeon this far below the fighter still pays in full; a lighter one goes by quickly, so its chests hold less.</summary>
        public const int ChestLevelsBelow = 15;
        public static GearOdds ChestOf(DungeonDefinition dungeon, int fightLevel) => dungeon == null ? default
            : DungeonChest.Times(Math.Min(1.0, (dungeon.RecommendedLevel + ChestLevelsBelow) / (double)Math.Max(1, fightLevel)));
        public static readonly GearOdds RaidBossWin = new(15, 2, .1);
        /// <summary>The weekend giant comes once a week, so it is more generous.</summary>
        public static readonly GearOdds GiantWin = new(40, 5, .1);
        /// <summary>Each reward of the Endless Tower: for floors reached the first time, and for the week.</summary>
        public static readonly GearOdds TowerReward = new(25, 4, .1);

        // Finds while working, in percent per hour of the action's own time. Faster work finds more.
        private static readonly GearOdds WorkPerHour = new(60, 9, 1.2);
        // Crops grow on six plots at once, day and night, so an hour of one plot counts for little.
        private static readonly GearOdds PlotPerHour = new(3, .4, .05);
        private static readonly GearOdds WaterPerHour = new(70, 10, 1.3);
        /// <summary>Fishing spots below these levels never bring up rare or legendary gear.</summary>
        public const int RareWaterLevel = 24, LegendaryWaterLevel = 53;

        private static readonly HashSet<string> WorkSkills = new(StringComparer.Ordinal)
            { "herbalism", "hunting", "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving" };
        public static bool FindsWhileWorking(string skillId) => skillId != null && WorkSkills.Contains(skillId);

        // All chances here are written for the kinds there were in December 2026. Kinds that joined later (NewWorkGear) come on top: see WithLater.

        /// <summary>The chance, in percent, that one round of an action turns up a piece of that skill's gear.</summary>
        public static GearOdds ForAction(SkillAction action)
        {
            if (action?.Skill == null || action.IsOneOff) return default;
            if (action.CatchesFromTool) return ForWater(action);
            if (!FindsWhileWorking(action.Skill.Id)) return default;
            return WorkPerHour.Times(action.Duration / 3600.0);
        }

        /// <summary>Only the deep spots bring up gear, better pieces in the higher ones.</summary>
        public static GearOdds ForWater(SkillAction water)
        {
            if (water == null || !water.CatchesFromTool || !water.IsDeepSpot) return default;
            int level = water.RequiredLevel;
            return new GearOdds(WaterPerHour.Uncommon, level >= RareWaterLevel ? WaterPerHour.Rare : 0,
                level >= LegendaryWaterLevel ? WaterPerHour.Legendary : 0).Times(water.Duration / 3600.0);
        }

        /// <param name="hours">How long the crop was on its plot.</param>
        public static GearOdds ForHarvest(double hours) => PlotPerHour.Times(hours);

        // ---- What can come up ----

        private static SkillDatabase builtFor;
        private static int builtItems;
        private static readonly Dictionary<(string owner, GearRarity rarity), List<ItemDefinition>> pools = new();
        private static readonly Dictionary<(string owner, GearRarity rarity), int> laterKinds = new();

        /// <summary>The key for gear of any gathering or crafting skill; a skill's own id gives only that skill's.</summary>
        public const string AnyWork = "";
        public const string Fighters = "combat";

        /// <summary>True for a piece that is found, not made.</summary>
        public static bool IsFound(ItemDefinition item) =>
            item != null && item.GearRarity != GearRarity.None && SkillSets.Of(item) is not { IsCrafted: true };

        // Rare work gear that no work turns up, so that a fighter wins something for every work.
        private static readonly HashSet<string> FightFinds = new(StringComparer.Ordinal)
            { "trollhide_mantle", "thornbark_trousers", "bogstalker_trousers", "drowned_sailor_trousers" };
        /// <summary>True for rare work gear that only comes from fights, treasure maps and the Gloam Peddler, and only to somebody who does not have it.</summary>
        public static bool IsOnlyFromFights(ItemDefinition item) => item != null && FightFinds.Contains(item.Id);
        private static List<ItemDefinition> MissingFightFinds(SkillDatabase database, Func<ItemDefinition, bool> has) =>
            has == null || !NewWorkGear.IsOn ? NothingMissing : FightFinds.OrderBy(id => id, StringComparer.Ordinal).Select(database.FindItem).Where(i => i != null && !has(i)).ToList();
        private static readonly List<ItemDefinition> NothingMissing = new();

        // ---- More kinds, and none gets rarer ----

        // What one roll of a rarity brings, in parts of its written chance: gear for fighters, gear for work, and work gear that is only won. The first two
        // were one whole together. Every later kind adds the part of an older one, as the pieces of a raid do, and what is only won adds half of what
        // work gear had, as long as one of them is missing.
        private static (double fighters, double work, double won) Parts(SkillDatabase database, string owner, GearRarity rarity, double fighters, bool misses)
        {
            int all = Pool(database, owner, rarity).Count, later = laterKinds.GetValueOrDefault((owner ?? AnyWork, rarity));
            double work = 1 - fighters;
            return (fighters, later > 0 && later < all ? work * all / (all - later) : work, misses && rarity == GearRarity.Rare && string.IsNullOrEmpty(owner) ? work / 2 : 0);
        }

        private static GearOdds WithLater(GearOdds odds, string owner, SkillDatabase database, double fighters, bool misses)
        {
            double Now(GearRarity rarity) => odds.Of(rarity) <= 0 ? 0 : Parts(database, owner, rarity, fighters, misses) is var (f, w, won) ? odds.Of(rarity) * (f + w + won) : 0;
            return new GearOdds(Now(GearRarity.Uncommon), Now(GearRarity.Rare), Now(GearRarity.Legendary));
        }

        /// <summary>The chances as they are now, with the kinds that joined later: what is rolled and what the pages say.</summary>
        /// <param name="misses">For somebody who misses a piece that is only won (<see cref="IsOnlyFromFights"/>).</param>
        public static GearOdds WithLater(GearOdds odds, string owner, SkillDatabase database, bool fight = false, bool misses = false) =>
            WithLater(odds, owner, database, fight ? .5 : 0, misses);

        /// <summary>The same for one opened geode or hollow log, whose gear is half of the time for the skill that found it.</summary>
        public static GearOdds OpeningNow(string skillId, SkillDatabase database)
        {
            GearOdds own = WithLater(Opening, skillId, database), any = WithLater(Opening, AnyWork, database);
            return new GearOdds((own.Uncommon + any.Uncommon) / 2, (own.Rare + any.Rare) / 2, (own.Legendary + any.Legendary) / 2);
        }

        public static IReadOnlyList<ItemDefinition> Pool(SkillDatabase database, string owner, GearRarity rarity)
        {
            if (database == null) return Array.Empty<ItemDefinition>();
            int count = database.AllItems.Count(); // another one when NewWorkGear is switched
            if (!ReferenceEquals(builtFor, database) || builtItems != count)
            {
                pools.Clear();
                laterKinds.Clear();
                var later = NewWorkGear.IsOn ? new HashSet<ItemDefinition>(database.LaterItems) : new HashSet<ItemDefinition>();
                foreach (var item in database.AllItems.Where(i => IsFound(i) && !IsOnlyFromFights(i)).OrderBy(i => i.Id, StringComparer.Ordinal))
                {
                    void Put(string key)
                    {
                        if (!pools.TryGetValue((key, item.GearRarity), out var list)) pools[(key, item.GearRarity)] = list = new List<ItemDefinition>();
                        list.Add(item);
                        if (later.Contains(item)) laterKinds[(key, item.GearRarity)] = laterKinds.GetValueOrDefault((key, item.GearRarity)) + 1;
                    }
                    Put(item.EquipmentSkillId);
                    if (item.EquipmentSkillId != Fighters) Put(AnyWork);
                }
                (builtFor, builtItems) = (database, count);
            }
            return pools.TryGetValue((owner ?? AnyWork, rarity), out var found) ? found : (IReadOnlyList<ItemDefinition>)Array.Empty<ItemDefinition>();
        }

        private static ItemDefinition Pick(IReadOnlyList<ItemDefinition> pool, Random random) => pool.Count == 0 ? null : pool[random.Next(pool.Count)];

        /// <summary>
        /// One roll: at most one piece, the best rarity first. Fights give a combat piece half of the time. With
        /// <paramref name="has"/> (what the player has already) it can be work gear that never comes from work.
        /// </summary>
        public static ItemDefinition Roll(GearOdds odds, string owner, SkillDatabase database, Random random, bool fight = false, Func<ItemDefinition, bool> has = null)
        {
            if (odds.IsNone) return null;
            var missing = owner == AnyWork ? MissingFightFinds(database, has) : NothingMissing;
            double fighters = fight ? .5 : 0;
            odds = WithLater(odds, owner, database, fighters, missing.Count > 0);
            double ticket = random.NextDouble() * 100;
            GearRarity rarity;
            if (ticket < odds.Legendary) rarity = GearRarity.Legendary;
            else if (ticket < odds.Legendary + odds.Rare) rarity = GearRarity.Rare;
            else if (ticket < odds.Total) rarity = GearRarity.Uncommon;
            else return null;
            var parts = Parts(database, owner, rarity, fighters, missing.Count > 0);
            if (fight || parts.won > 0)
            {
                double whose = random.NextDouble() * (parts.fighters + parts.work + parts.won);
                if (whose < parts.fighters) owner = Fighters;
                else if (whose >= parts.fighters + parts.work) return Pick(missing, random);
            }
            return Pick(Pool(database, owner, rarity), random);
        }

        // ---- Where a piece comes from, in words ----

        private static string Percent(double percent) => $"{percent:0.##}%";

        /// <summary>"about 1 in 2,000" for a chance in percent.</summary>
        public static string OneIn(double percent)
        {
            if (percent <= 0) return "never";
            double one = 100 / percent;
            double step = Math.Pow(10, Math.Max(0, Math.Floor(Math.Log10(one)) - 1));
            return $"about 1 in {Math.Round(one / step) * step:N0}";
        }

        /// <summary>Every place a found piece can come from. Empty for anything else (the crafted sets have a recipe).</summary>
        public static List<(string place, string detail)> PlacesOf(ItemDefinition item, SkillDatabase database)
        {
            var places = new List<(string, string)>();
            if (!IsFound(item) || database == null) return places;
            var rarity = item.GearRarity;
            string name = GearPerks.RarityName(rarity).ToLowerInvariant();
            string a = rarity == GearRarity.Uncommon ? "an" : "a";
            if (item.EquipmentSkillId != Fighters && !IsOnlyFromFights(item))
            {
                places.Add(("Geodes", $"Mining turns them up. Each one you open has a {Percent(OpeningNow("mining", database).Of(rarity))} chance of {a} {name} piece. Half of them are for Mining, the others for any skill."));
                places.Add(("Hollow Logs", $"Woodcutting turns them up. Each one you open has a {Percent(OpeningNow("woodcutting", database).Of(rarity))} chance of {a} {name} piece. Half of them are for Woodcutting, the others for any skill."));
                string skillId = item.EquipmentSkillId;
                string skill = database.Get(skillId)?.DisplayName ?? skillId;
                if (skillId == "fishing")
                {
                    var waters = database.Get("fishing").Actions.Where(w => ForWater(w).Of(rarity) > 0).OrderBy(w => w.RequiredLevel).ToList();
                    if (waters.Count > 0)
                        places.Add(("Fishing", $"Deep spots from {waters[0].DisplayName} (level {waters[0].RequiredLevel}) up bring up {a} {name} piece now and then."));
                }
                else if (skillId == "farming") places.Add(("Farming", $"A small chance of {a} {name} Farming piece with every harvest."));
                else if (FindsWhileWorking(skillId)) places.Add((skill, $"A tiny chance of {a} {name} {skill} piece while you work."));
            }
            string Won(GearOdds odds, bool fight = true) => Percent(WithLater(odds, AnyWork, database, fight, IsOnlyFromFights(item)).Of(rarity));
            places.Add(("Dungeon chests", $"A dungeon chest has a {Won(DungeonChest)} chance of {a} {name} piece, less from a dungeon far below your level."));
            places.Add(("Golden enemies", $"Now and then an enemy is golden, at every place but never in a dungeon. It has a {Won(GoldenEnemies.Gear)} chance of {a} {name} piece."));
            places.Add(("Raid bosses", $"A win has a {Won(RaidBossWin)} chance of {a} {name} piece, against the weekend giant {Won(GiantWin)}."));
            places.Add(("Endless Tower", $"Every reward there, for new floors and for each week, has a {Won(TowerReward)} chance of {a} {name} piece."));
            if (IsOnlyFromFights(item)) places.Add(("Treasure maps", $"The chest at the end of a map has a {Won(TreasureMaps.Gear, false)} chance of {a} {name} piece."));
            if (rarity != GearRarity.Uncommon) places.Add(("Gloam Peddler", $"Now and then he sells one {name} piece for {MerchantPrice(rarity):N0} gold."));
            return places;
        }

        /// <summary>The picture beside one of the places above.</summary>
        public static UnityEngine.Texture2D IconOf(string place, SkillDatabase database) => place switch
        {
            "Geodes" => database.FindItem("crystal_geode")?.Icon, "Hollow Logs" => database.FindItem("mossy_hollow_log")?.Icon,
            "Treasure maps" => UnityEngine.Resources.Load<UnityEngine.Texture2D>("Pachari/Journal/map_piece"),
            "Gloam Peddler" => null, _ => database.Get("melee")?.Icon,
        };

        // ---- The Gloam Peddler ----

        public const int MerchantRarePercent = 30, MerchantLegendaryPercent = 3;
        public static int MerchantPrice(GearRarity rarity) => rarity == GearRarity.Legendary ? 30_000_000 : 3_000_000;

        /// <summary>The special piece he brings on this visit, or null. <paramref name="roll"/> gives a whole number below its argument.</summary>
        public static ItemDefinition MerchantPiece(SkillDatabase database, Func<int, int> roll, Func<ItemDefinition, bool> has = null)
        {
            const double fighters = 1 / 4.0;
            const int fine = 10_000;
            double Part() => roll(fine) / (double)fine;
            var missing = MissingFightFinds(database, has);
            var odds = WithLater(new GearOdds(0, MerchantRarePercent, MerchantLegendaryPercent), AnyWork, database, fighters, missing.Count > 0);
            double ticket = Part() * 100;
            var rarity = ticket < odds.Legendary ? GearRarity.Legendary : ticket < odds.Legendary + odds.Rare ? GearRarity.Rare : GearRarity.None;
            if (rarity == GearRarity.None) return null;
            var parts = Parts(database, AnyWork, rarity, fighters, missing.Count > 0);
            double whose = Part() * (parts.fighters + parts.work + parts.won);
            IReadOnlyList<ItemDefinition> pool = whose >= parts.fighters + parts.work ? missing : Pool(database, whose < parts.fighters ? Fighters : AnyWork, rarity);
            return pool.Count == 0 ? null : pool[roll(pool.Count)];
        }
    }
}
