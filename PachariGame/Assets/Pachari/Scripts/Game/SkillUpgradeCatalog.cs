using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Localization;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What an upgrade does. The amount is in percent unless it says otherwise.</summary>
    public enum UpgradeKind
    {
        Xp, Speed, Yield,
        /// <summary>Chance that one action gives its item twice.</summary>
        Double,
        /// <summary>Chance that one round of crafting uses no materials.</summary>
        Save,
        /// <summary>Lucky finds and rare catches turn up this much more often.</summary>
        RareFinds,
        /// <summary>Chance to turn up an uncut gem, in tenths of a percent.</summary>
        Gems,
        /// <summary>Chance of a second helping of everything else a hunt gives (meat, feathers).</summary>
        Spare,
        /// <summary>The next enemy comes sooner, in hundredths of a second.</summary>
        Respawn,
        EnemyGold, EnemyLoot,
        /// <summary>The highest health at which a potion is drunk by itself goes up by this many points.</summary>
        PotionLimit,
        /// <summary>Chance that drinking a potion does not use it up.</summary>
        PotionSave,
        /// <summary>More bank slots: a number, not percent (see BankSpace).</summary>
        BankSlots,
        MealLength, PetLuck,
        /// <summary>One more cauldron; more potions in each filling (a number); cauldrons brew faster. See AlchemyUpgrades.</summary>
        Cauldrons, CauldronSize, CauldronSpeed,
    }

    /// <summary>
    /// Everything on the shop's Upgrades page: about seventeen upgrades for each gathering and crafting skill, a dozen for each combat
    /// skill, and a few that help everything. Combat upgrades are comfort only: never damage, defence or health.
    /// </summary>
    public static class SkillUpgradeCatalog
    {
        /// <summary>The "skill" of the upgrades that help everything. They ask for a total level.</summary>
        public const string Everything = "all";

        // What one hour of a skill brings in, gold, at these levels: the goods sold, measured with the best action of the level
        // (crafting with the time to gather its materials, fighting with crafted gear). Prices are hours of this, so
        // EconomyTests checks that the numbers stay close to the real ones.
        internal static readonly int[] EarningLevels = { 1, 10, 30, 50, 70, 90 };
        private static readonly Dictionary<string, int[]> Earnings = new()
        {
            ["woodcutting"] = new[] { 2100, 4500, 13500, 30000, 71000, 120000 },
            ["mining"] = new[] { 1200, 5000, 11000, 43000, 94000, 130000 },
            ["fishing"] = new[] { 1100, 6500, 11500, 22000, 30000, 45000 },
            ["herbalism"] = new[] { 1300, 3700, 11000, 26000, 47000, 96000 },
            ["hunting"] = new[] { 5000, 7000, 15600, 40000, 70000, 156000 },
            // Crops earn little themselves: these are paid for by the other skills, at about half the price of a gathering skill's.
            ["farming"] = new[] { 1000, 2000, 5500, 15000, 30000, 55000 },
            ["smithing"] = new[] { 1200, 3000, 5000, 15000, 46000, 82000 },
            ["woodworking"] = new[] { 1800, 5000, 11400, 25000, 46000, 100000 },
            ["cooking"] = new[] { 4800, 5400, 20000, 33000, 49000, 65000 },
            ["alchemy"] = new[] { 1800, 2000, 5300, 12500, 25000, 45000 },
            ["leatherworking"] = new[] { 800, 3000, 8400, 19000, 37000, 74000 },
            ["weaving"] = new[] { 1600, 4000, 11200, 22400, 47500, 84000 },
            ["melee"] = Fighting, ["ranged"] = Fighting, ["magic"] = Fighting, ["defence"] = Fighting,
        };
        private static int[] Fighting => new[] { 5000, 18000, 52000, 104000, 190000, 270000 };

        /// <summary>Gold an hour of this skill earns at a level, for prices.</summary>
        public static double EarningsPerHour(string skillId, int level)
        {
            if (!Earnings.TryGetValue(skillId ?? "", out var row)) return 0;
            for (int i = 1; i < row.Length; i++)
                if (level <= EarningLevels[i])
                    return row[i - 1] * Math.Pow(row[i] / (double)row[i - 1], (level - EarningLevels[i - 1]) / (double)(EarningLevels[i] - EarningLevels[i - 1]));
            return row[row.Length - 1];
        }

        // An upgrade costs this many hours of the skill's own earnings: minutes at first, a day's play at the top.
        private static readonly (int level, double hours)[] PriceHours =
            { (1, .07), (5, .4), (10, 1), (20, 2), (30, 3), (40, 4.5), (50, 6.5), (60, 9), (70, 12), (80, 15), (90, 18), (95, 20) };

        internal static double HoursFor(int level)
        {
            for (int i = 1; i < PriceHours.Length; i++)
                if (level <= PriceHours[i].level)
                {
                    var (a, x) = PriceHours[i - 1];
                    var (b, y) = PriceHours[i];
                    return x + (y - x) * (level - a) / (b - a);
                }
            return PriceHours[PriceHours.Length - 1].hours;
        }

        /// <summary>Rounded to two figures, so prices are easy to read.</summary>
        internal static long Round(double gold)
        {
            double step = Math.Pow(10, Math.Max(1, Math.Floor(Math.Log10(Math.Max(1, gold))) - 1));
            return (long)(Math.Round(gold / step) * step);
        }

        private static long PriceFor(string skillId, int level, double factor = 1) =>
            Math.Max(50, Round(HoursFor(level) * EarningsPerHour(skillId, level) * factor));

        // One step of a line: its level, its amount and, for the dear ones, its own price.
        private readonly struct Step
        {
            public readonly int Level, Amount;
            public readonly long Gold;
            private Step(int level, int amount, long gold) { Level = level; Amount = amount; Gold = gold; }
            public static implicit operator Step((int level, int amount) s) => new(s.level, s.amount, 0);
            public static implicit operator Step((int level, int amount, long gold) s) => new(s.level, s.amount, s.gold);
        }

        private static long DearPrice(SkillDefinition skill, long gold) => skill.Group == SkillGroup.Combat ? gold
            : Round(gold * Math.Clamp(EarningsPerHour(skill.Id, 90) / 100_000, .5, 1.5));

        // One line of upgrades: its name, what it does and the level and amount of each step.
        private sealed class Line
        {
            public string Key, Name;
            public UpgradeKind Kind;
            public Step[] Steps;
            public Line(string key, string name, UpgradeKind kind, params Step[] steps) { Key = key; Name = name; Kind = kind; Steps = steps; }
        }

        // The steps with a price of their own are for players with millions: a small effect, and something to save for. Their prices
        // go a little up or down with what the skill earns: 20 to 100 hours of its own work, about what they cost a fighter. They
        // were 30 to 250 hours each and 600 in all, more than the whole way from 90 to 99.
        // Speed adds up with the speed of gear, so these come late: with the best gear the way to 99 stays about a quarter shorter.
        private static Line Faster(string name) => new("speed", name, UpgradeKind.Speed, (1, 2), (20, 2), (92, 1, 4_000_000), (98, 1, 6_000_000));
        private static Line Twice(string name) => new("double", name, UpgradeKind.Double, (5, 3), (40, 3), (80, 4), (84, 1, 2_000_000), (88, 2, 3_500_000));
        private static Line Third(string name, UpgradeKind kind, int a, int b, int c, int last) => new("third", name, kind, (10, a), (60, b), (95, c), (97, last, 10_000_000));
        private static Line Saver(string name) => Third(name, UpgradeKind.Save, 4, 4, 4, 2);

        private static readonly Dictionary<string, Line[]> SkillLines = new()
        {
            ["mining"] = new[] { Faster("Balanced Grip"), Twice("Deep Sacks"), Third("Gem Lantern", UpgradeKind.Gems, 5, 5, 10, 5) },
            ["woodcutting"] = new[] { Faster("Keen Edge"), Twice("Clean Splits"), Third("Forest Eye", UpgradeKind.RareFinds, 15, 15, 20, 10) },
            ["fishing"] = new[] { Faster("Lively Lure"), Twice("Second Hook"), Third("Quiet Waters", UpgradeKind.RareFinds, 15, 15, 20, 10) },
            ["herbalism"] = new[] { Faster("Nimble Fingers"), Twice("Full Baskets"), Third("Forager's Eye", UpgradeKind.RareFinds, 15, 15, 20, 10) },
            ["hunting"] = new[] { Faster("Fresh Tracks"), Twice("Second Catch"), Third("Careful Skinning", UpgradeKind.Spare, 5, 5, 5, 3) },
            ["farming"] = new[] { Faster("Rich Soil"), Twice("Lucky Harvest"), Third("Wider Beds", UpgradeKind.Yield, 5, 5, 5, 3) },
            ["smithing"] = new[] { Faster("Hotter Forge"), Twice("Twin Molds"), Saver("Scrap Bin") },
            ["woodworking"] = new[] { Faster("Sharp Chisels"), Twice("Twin Cuts"), Saver("Offcut Box") },
            ["cooking"] = new[] { Faster("Steady Flame"), Twice("Second Helping"), Saver("Tidy Pantry") },
            ["leatherworking"] = new[] { Faster("Strong Thread"), Twice("Paired Patterns"), Saver("Scrap Leather") },
            ["weaving"] = new[] { Faster("Smooth Loom"), Twice("Double Weave"), Saver("Thread Saver") },
            ["melee"] = Fighter("War Horn", "Coin Purse", "Trophy Hook"),
            ["ranged"] = Fighter("Scout's Whistle", "Coin Quiver", "Careful Aim"),
            ["magic"] = Fighter("Beacon Light", "Gilded Runes", "Finder's Glow"),
            ["defence"] = new[]
            {
                new Line("limit", "Potion Belt", UpgradeKind.PotionLimit, (5, 4), (30, 4), (55, 4), (80, 4), (92, 2, 10_000_000)),
                new Line("sips", "Slow Sips", UpgradeKind.PotionSave, (15, 3), (45, 3), (90, 4), (97, 2, 25_000_000)),
                new Line("gold", "Toll Chest", UpgradeKind.EnemyGold, (1, 1), (65, 2), (85, 1, 5_000_000)),
            },
        };

        private static Line[] Fighter(string sooner, string gold, string loot) => new[]
        {
            new Line("respawn", sooner, UpgradeKind.Respawn, (1, 10), (25, 15), (55, 15), (85, 20), (95, 10, 15_000_000)),
            new Line("gold", gold, UpgradeKind.EnemyGold, (8, 3), (40, 3), (92, 4), (97, 2, 25_000_000)),
            new Line("loot", loot, UpgradeKind.EnemyLoot, (15, 2), (70, 3), (88, 2, 8_000_000)),
        };

        // Upgrades for everything: the total level they ask for, the price and the amount.
        private static readonly (string key, string name, UpgradeKind kind, (int level, long gold, int amount)[] steps)[] Shared =
        {
            ("gather", "Camp Wagon", UpgradeKind.Speed, new[] { (100, 15_000L, 1), (500, 1_500_000L, 1), (1100, 20_000_000L, 1) }),
            ("craft", "Shared Workbench", UpgradeKind.Speed, new[] { (120, 20_000L, 1), (550, 2_000_000L, 1), (1150, 25_000_000L, 1) }),
            ("meals", "Bigger Plates", UpgradeKind.MealLength, new[] { (200, 60_000L, 10), (700, 4_000_000L, 10) }),
            ("pets", "Friendly Whistle", UpgradeKind.PetLuck, new[] { (250, 120_000L, 15), (900, 10_000_000L, 15) }),
            ("gold", "Golden Road", UpgradeKind.EnemyGold, new[] { (1000, 15_000_000L, 2), (1400, 25_000_000L, 3) }),
        };

        internal static List<ToolUpgrade> Build(SkillDatabase database)
        {
            var all = new List<ToolUpgrade>();
            foreach (var skill in database.Skills)
            {
                if (skill == null) continue;
                bool cauldrons = skill.Id == Cauldrons.SkillId;
                if (!SkillLines.TryGetValue(skill.Id, out var lines) && !cauldrons) continue;
                var mine = new List<ToolUpgrade>(cauldrons ? AlchemyUpgrades.Steps(skill) : ToolUpgrades.ToolRanks(skill));
                foreach (var line in lines ?? Array.Empty<Line>())
                    for (int i = 0; i < line.Steps.Length; i++)
                    {
                        var step = line.Steps[i];
                        mine.Add(new ToolUpgrade($"up.{skill.Id}.{line.Key}.{i + 1}", skill.Id, skill.DisplayName, i + 1, NameOf(line.Name, i + 1),
                            step.Level, step.Gold > 0 ? DearPrice(skill, step.Gold) : PriceFor(skill.Id, step.Level), null, (line.Kind, step.Amount)) { IsDear = step.Gold > 0 });
                    }
                mine.AddRange(BankSpace.StepsOf(skill));
                all.AddRange(mine.OrderBy(u => u.RequiredLevel));
            }
            var shared = new List<ToolUpgrade>();
            foreach (var (key, name, kind, steps) in Shared)
                for (int i = 0; i < steps.Length; i++)
                    shared.Add(new ToolUpgrade($"up.{Everything}.{key}.{i + 1}", Everything, "Total", i + 1, NameOf(name, i + 1),
                        steps[i].level, steps[i].gold, null, (kind, steps[i].amount)));
            all.AddRange(shared.OrderBy(u => u.RequiredLevel));
            return all;
        }

        private static string NameOf(string name, int step) =>
            $"{PachariLocalization.Get("upgrade." + name.ToLowerInvariant().Replace(' ', '_'), name)} {ToolUpgrade.Roman(step)}";

        /// <summary>What an effect gives, in plain words.</summary>
        public static string Describe(UpgradeKind kind, int amount, string skillId) => kind switch
        {
            UpgradeKind.Xp => $"+{amount}% XP",
            UpgradeKind.Speed when skillId == "farming" => $"crops grow {amount}% faster",
            UpgradeKind.Speed when skillId == Everything => $"{amount}% faster",
            UpgradeKind.Speed when skillId == Cauldrons.SkillId => $"your own brewing {amount}% faster",
            UpgradeKind.Speed => $"{amount}% faster",
            UpgradeKind.Yield => $"{amount}% more items",
            UpgradeKind.Double when skillId == "farming" => $"{amount}% chance of a double harvest",
            UpgradeKind.Double => $"{amount}% chance of a double item",
            UpgradeKind.Save => $"{amount}% chance to use no materials",
            UpgradeKind.RareFinds when skillId == "fishing" => $"rare catches come up {amount}% more often",
            UpgradeKind.RareFinds => $"lucky finds turn up {amount}% more often",
            UpgradeKind.Gems => $"{amount / 10.0:0.#}% chance to find an uncut gem",
            UpgradeKind.Spare => $"{amount}% chance of double meat and feathers",
            UpgradeKind.Respawn => $"the next enemy comes {amount / 100.0:0.##} s sooner",
            UpgradeKind.EnemyGold => $"+{amount}% gold from enemies",
            UpgradeKind.EnemyLoot => $"{amount}% chance of one more of each drop",
            UpgradeKind.PotionLimit => $"potions can be drunk at {amount}% more health",
            UpgradeKind.PotionSave => $"{amount}% chance that a potion is not used up",
            UpgradeKind.BankSlots => $"+{amount} bank slots",
            UpgradeKind.MealLength => $"meals last {amount}% longer",
            UpgradeKind.PetLuck => $"companions turn up {amount}% more often",
            UpgradeKind.Cauldrons => "one more cauldron, with a brew of its own",
            UpgradeKind.CauldronSize => $"every cauldron holds {amount} potions more",
            UpgradeKind.CauldronSpeed => $"cauldrons brew {amount}% faster",
            _ => "",
        };
    }
}
