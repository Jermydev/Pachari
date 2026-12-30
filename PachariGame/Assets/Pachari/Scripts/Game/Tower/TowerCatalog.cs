using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>One floor of the Endless Tower: who stands there and how strong they are there.</summary>
    public sealed class TowerFloor
    {
        public int Number;
        public bool IsBoss;
        /// <summary>The enemy with its picture, type and pace, at the level of the floor. Its health is <see cref="Health"/>, not its own.</summary>
        public CombatEnemyDefinition Foe;
        public int Health;
        /// <summary>How hard it hits, as a multiple of its normal blow at this level.</summary>
        public double BlowStrength;
        /// <summary>One kind of hit, and what beats the element of the enemy.</summary>
        public IReadOnlyList<CombatDamageType> WeakTo => Foe.WeakTo;
    }

    /// <summary>
    /// The numbers of the Endless Tower. Every floor is an enemy the player knows, brought to the strength of that floor:
    /// only its picture, its element, its type and its pace are its own, so a floor is always harder than the one below. Which enemy
    /// stands where changes every Monday and is the same for everybody that week.
    /// </summary>
    public static class TowerCatalog
    {
        public const int MinimumLevel = 60;
        public const int BossEvery = 10, RewardEvery = 5;
        /// <summary>Between two floors: time to change style, and the share of full health that comes back.</summary>
        public const float RestSeconds = 5f;
        public const double RestHealing = .1;
        /// <summary>The gold and XP for a point of damage, as a share of what the best area pays for it at the player's level.</summary>
        public const double PayShare = .8;
        /// <summary>The share of the gold alone. Up to level 63 the enemy with the most XP for a point of health carries more gold than the one that is really the best to fight there,
        /// and with the full share the tower would pay as much gold as the areas.</summary>
        public static double GoldShare(int level) => level < 64 ? PayShare * .9 : PayShare;

        // Measured with crafted gear (TowerSimulation): see TowerBalanceTests for how far each level gets.
        private static double FirstHealth => EnemiesDodge.IsOn ? 1275 : 1500;
        private const double HealthGrowth = 1.022, StrengthAtGate = 67, StrengthPerFloor = 2.4;
        private const double BossHealth = 1.6, BossStrength = 1.15;
        // The same for every enemy, and so is the dodge chance; the floor's own numbers do the rest.
        private const int FoeAttack = 20, FoeArmour = 12;

        /// <summary>Not in the tower: whoever is met only once in the story.</summary>
        private static readonly string[] StoryPeople = { "white_stag", "antler_saint", "eclipse_queen", "hollow_sovereign" };

        /// <summary>Act 9 ends here: the king stands at this floor every week, with the numbers of whoever would stand there else.</summary>
        public const int KingsFloor = 20;
        public const string KingId = "tower_king";
        private const string KingName = "The King in His Nightshirt", KingPicture = "Pachari/Frontier/king_nightshirt";

        /// <summary>No boss is wind or lightning. So the strongest of the areas stand on the boss floors of those two, one for each kind of hit at least.</summary>
        private static readonly string[] BossesFromTheAreas = { "dawn_griffin", "night_drake", "void_weaver", "stellar_colossus", "veil_magus", "rift_eye" };

        public static bool IsBossFloor(int floor) => floor % BossEvery == 0;

        /// <summary>The level its enemies have: what a player of that level meets about where they get stuck. 99 from floor 43 on.</summary>
        public static int LevelOf(int floor) => Math.Min(XpTable.MaxLevel, 48 + floor * 6 / 5);

        /// <summary>Up to this floor a prepared player of this level cannot fall (FairFightTests). Above it the blows grow past
        /// what armour and potions can hold, as they have to in a tower without an end.</summary>
        public static int FairFloor(int level) => Math.Max(0, (level - 55) * 3 / 4);

        public static int HealthOf(int floor) => (int)Math.Min(1e9,
            Math.Round(FirstHealth * Math.Pow(HealthGrowth, floor - 1) * (IsBossFloor(floor) ? BossHealth : 1)));

        /// <summary>The damage a second the enemy deals before armour and blocks. It never stops growing.</summary>
        public static double StrengthOf(int floor) =>
            (StrengthAtGate + StrengthPerFloor * floor) * (IsBossFloor(floor) ? BossStrength : 1);

        /// <summary>Every enemy that can stand in the tower: weak to one of the three kinds of hits.</summary>
        public static List<CombatEnemyDefinition> Pool(SkillDatabase database)
        {
            var pool = new Dictionary<string, CombatEnemyDefinition>(StringComparer.Ordinal);
            if (database == null) return new List<CombatEnemyDefinition>();
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))))
                if (enemy != null && !StoryPeople.Contains(enemy.Id) && enemy.WeakTo.Any(DamageTypes.IsHit))
                    pool[enemy.Id] = enemy;
            return pool.Values.OrderBy(e => e.Level).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
        }

        public static TowerFloor Floor(IReadOnlyList<CombatEnemyDefinition> pool, int week, int number)
        {
            number = Math.Max(1, number);
            bool boss = IsBossFloor(number);
            int level = LevelOf(number);
            var (own, hit) = !EnemiesDodge.IsOn ? WithAnyElement(pool, week, number, level) : boss ? BossOf(pool, week, number) : PlainOf(pool, week, number);
            var notHit = DamageTypes.Hits[(DamageTypes.Hits.ToList().IndexOf(hit) + 1) % 3];
            var (one, two) = ElementPairs[(int)(Dice(week, number + SecondThrow) % 3)];
            bool king = number == KingsFloor;
            var foe = new CombatEnemyDefinition(king ? KingId : own.Id, king ? KingName : own.DisplayName, level, 1, FoeAttack, FoeArmour, FoeArmour,
                own.AttackType, own.AttackInterval, 0, king ? Resources.Load<Texture2D>(KingPicture) : own.Icon, null, boss,
                EnemiesDodge.IsOn && own.Spot.Element is { } element ? WeakSpot.With(element, WeakSpots.Usual, new[] { hit }, new[] { notHit }) : WeakSpots.StrongTo(hit, one, two));
            return new TowerFloor
            {
                Number = number, IsBoss = boss, Foe = foe, Health = HealthOf(number),
                BlowStrength = StrengthOf(number) * foe.AttackInterval / foe.AttackDamage
            };
        }

        // Who stands there ------------------------------------------------------------------------

        private const int FarOff = 40; // levels: as long as there is another one, nobody stands so far from home

        // First the element, then the kind of hit that is right, then one of the enemies nearest to the level of the floor that have both.
        private static (CombatEnemyDefinition enemy, CombatDamageType hit) PlainOf(IReadOnlyList<CombatEnemyDefinition> pool, int week, int number)
        {
            int level = LevelOf(number);
            var element = ElementOf(week, number - number / BossEvery - 1, 0);
            return OneOf(pool.Where(e => !e.IsBoss && e.Spot.Element == element).ToList(), Dice(week, number), all =>
            {
                var near = all.OrderBy(e => Math.Abs(e.Level - level)).Take(4).ToList();
                return near.Any(e => Math.Abs(e.Level - level) <= FarOff) ? near.Where(e => Math.Abs(e.Level - level) <= FarOff).ToList() : near;
            }) ?? (pool[0], pool[0].WeakTo.First(DamageTypes.IsHit));
        }

        // The same for a boss, but any of its element, and never the enemy of the floor below or above.
        private static (CombatEnemyDefinition enemy, CombatDamageType hit) BossOf(IReadOnlyList<CombatEnemyDefinition> pool, int week, int number)
        {
            var element = ElementOf(week, number / BossEvery - 1, 1);
            string below = PlainOf(pool, week, number - 1).enemy.Id, above = PlainOf(pool, week, number + 1).enemy.Id;
            return OneOf(pool.Where(e => (e.IsBoss || BossesFromTheAreas.Contains(e.Id)) && e.Spot.Element == element && e.Id != below && e.Id != above).ToList(), Dice(week, number), all => all)
                ?? PlainOf(pool, week, number);
        }

        private static (CombatEnemyDefinition enemy, CombatDamageType hit)? OneOf(List<CombatEnemyDefinition> all, uint dice, Func<List<CombatEnemyDefinition>, List<CombatEnemyDefinition>> choice)
        {
            var hits = DamageTypes.Hits.Where(h => all.Any(e => e.WeakTo.Contains(h))).ToList();
            if (hits.Count == 0) return null;
            var hit = hits[(int)(dice % hits.Count)];
            var some = choice(all.Where(e => e.WeakTo.Contains(hit)).ToList());
            return (some[(int)(dice / 6 % some.Count)], hit);
        }

        // The elements in turn, for the plain floors and for the boss floors each: every six floors have all six, in another order, and none comes twice in a row.
        private static CombatDamageType ElementOf(int week, int place, int line)
        {
            int round = place / DamageTypes.Elements.Count, at = place % DamageTypes.Elements.Count;
            var now = InTurn(week, round, line);
            if (round > 0 && now[0] == InTurn(week, round - 1, line)[^1]) (now[0], now[1]) = (now[1], now[0]);
            return now[at];
        }

        private static CombatDamageType[] InTurn(int week, int round, int line)
        {
            var order = DamageTypes.Elements.ToArray();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int other = (int)(Dice(week, SecondThrow * (2 + line) + round * order.Length + i) % (i + 1));
                (order[i], order[other]) = (order[other], order[i]);
            }
            return order;
        }

        // While enemies do not dodge they have no element. A floor has two of the six then, thrown for on their own.
        private static (CombatEnemyDefinition enemy, CombatDamageType hit) WithAnyElement(IReadOnlyList<CombatEnemyDefinition> pool, int week, int number, int level)
        {
            uint dice = Dice(week, number);
            var hit = DamageTypes.Hits[(int)(dice % 3)];
            var kind = pool.Where(e => e.IsBoss == IsBossFloor(number)).ToList();
            var near = kind.Where(e => e.WeakTo.Contains(hit)).OrderBy(e => Math.Abs(e.Level - level)).Take(4).ToList();
            if (near.Count == 0) near = kind.Count > 0 ? kind : pool.ToList();
            return (near[(int)(dice / 3 % near.Count)], hit);
        }

        private static readonly (CombatDamageType one, CombatDamageType two)[] ElementPairs =
            { (CombatDamageType.Fire, CombatDamageType.Earth), (CombatDamageType.Lightning, CombatDamageType.Wind), (CombatDamageType.Water, CombatDamageType.Ice) };
        private const int SecondThrow = 1 << 20; // no floor is that high

        // The same number for the same week and floor on every computer.
        private static uint Dice(int week, int floor)
        {
            uint x = unchecked((uint)week * 2654435761u ^ (uint)floor * 2246822519u);
            unchecked { x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16; }
            return x;
        }

        /// <summary>The week by the player's own calendar: the day number of its Monday.</summary>
        public static int WeekOf(DateTime local) =>
            (int)(local.Date.AddDays(-(((int)local.DayOfWeek + 6) % 7)).Ticks / TimeSpan.TicksPerDay);

        public static TimeSpan UntilNextWeek(DateTime local) =>
            local.Date.AddDays(7 - ((int)local.DayOfWeek + 6) % 7) - local;

        /// <summary>The gold and XP for one point of health of the enemy that gives the most XP in the areas a player of this level can fight in.</summary>
        public static (double gold, double xp) BestArea(SkillDatabase database, int level)
        {
            double gold = 0, xp = 0;
            if (database == null) return (0, 0);
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (enemy != null && area.RequiredLevel <= level && enemy.Level <= level)
                    {
                        double here = enemy.ExperienceReward / (double)enemy.MaximumHealth;
                        if (here > xp) (gold, xp) = (CombatManager.GoldFor(enemy) / (double)enemy.MaximumHealth, here);
                    }
            return (gold, xp);
        }

        // Rewards on top of the gold and XP of every floor ----------------------------------------

        private static string PotionFor(int floor) => floor <= 15 ? "grand_health_potion" : floor <= 30 ? "royal_health_potion" : "divine_health_potion";

        /// <summary>The first time a player passes a 5th floor.</summary>
        public static (long gold, string itemId, int count) FirstTimeReward(int floor) => (2000L * floor, PotionFor(floor), floor);

        /// <summary>Once a week, for the best floor of the week before.</summary>
        public static (long gold, string itemId, int count) WeeklyReward(int floor) => (500L * floor, PotionFor(floor), Math.Max(1, floor / 2));

        public static int NextRewardAfter(int floor) => (floor / RewardEvery + 1) * RewardEvery;
    }
}
