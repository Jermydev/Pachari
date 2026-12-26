using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The rule for every fight: with the best potion of its level, enough of them and decent armour nobody loses, not even
    /// when every block and dodge fails. What a fight costs is potions and time. Change an enemy, armour, a potion or the
    /// potion limit, and these tests say which fight became a matter of luck.
    /// </summary>
    public class FairFightTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        /// <summary>A player of this level in crafted armour of it, or of one tier (ten levels) lower. No charm and no shop upgrades.</summary>
        private sealed class Fighter
        {
            public CombatManager Combat;
            public int Level, Heal;
            public string Armour;

            /// <summary>Every fighter who has to win at this level.</summary>
            public static Fighter[] Of(SkillDatabase db, int level) => new[] { (0, "armour of the level"), (10, "armour one tier lower") }.Select(armour =>
            {
                var session = RaidSimulation.Crafted(db, Math.Max(1, level - armour.Item1), 0);
                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
                session.Equipment.Unequip("combat", EquipmentSlot.Charm, session.Inventory);
                return new Fighter { Combat = session.Combat, Level = level, Heal = PotionOf(db, level).HealingAmount, Armour = armour.Item2 };
            }).ToArray();
        }

        private static ItemDefinition PotionOf(SkillDatabase db, int level) => db.Get("alchemy").Actions
            .Where(a => a.Item != null && a.RequiredLevel <= level).Select(a => a.Item).OrderByDescending(i => i.HealingAmount).First();

        /// <summary>
        /// The lowest health a player can come to when every blow lands, whatever happened before. They stand just above the
        /// limit for drinking when a blow lands. From then on they drink whenever the wait is over, and a blow that falls
        /// together with the end of a wait comes first. Zero or less: this fight can be lost by bad luck.
        /// </summary>
        private static double LowestHealth(int maximum, int limit, int heal, int blow, double interval)
        {
            const double wait = CombatManager.PotionCooldownSeconds;
            double first = limit + 1 - blow, lowest = Math.Min(first, maximum - Math.Ceiling(wait / interval - 1e-6) * blow);
            for (int potions = 1; potions <= 600; potions++) // half an hour
                lowest = Math.Min(lowest, first + potions * heal - Math.Floor(potions * wait / interval + 1e-6) * blow);
            return lowest;
        }

        /// <summary>
        /// The same for a boss with moves: every way the luck can fall is played out, blow by blow, landing or not, with the
        /// game's own clock for the moves. They start with any health above the limit for drinking, or with a drink just taken.
        /// </summary>
        private static double LowestWithMoves(int maximum, int limit, int heal, double normal, CombatEnemyDefinition foe)
        {
            // The same bosses come back on many floors of the tower.
            var key = (maximum, limit, heal, Math.Round(normal, 3), foe.Id);
            return known.TryGetValue(key, out double lowest) ? lowest : known[key] = PlayOut(maximum, limit, heal, normal, foe);
        }
        private static readonly Dictionary<(int, int, int, double, string), double> known = new();

        private static double PlayOut(int maximum, int limit, int heal, double normal, CombatEnemyDefinition foe)
        {
            const double wait = CombatManager.PotionCooldownSeconds;
            double lowest = maximum, every = foe.AttackInterval;
            int turns = BossMoves.HeavyOf(foe).Count * 12;
            var clock = new BossMoveClock();
            clock.Start(foe);
            var cloud = new List<double>(); // the seconds until each bite that is still to come
            double cloudHurts = 0;
            var states = new HashSet<(int health, int wait)>(); // the wait in hundredths
            for (int h = limit + 1; h <= maximum; h++) states.Add((h, 0));
            for (int h = Math.Min(maximum, heal + 1); h <= maximum; h++) states.Add((h, (int)(wait * 100)));
            for (int turn = 0; turn < turns; turn++)
            {
                double warnFrom = clock.Coming(0).seconds - BossMoves.WarnSeconds, worst = BossMoves.WorstOf(foe.Id, clock.Coming(0).move);
                int raised = (int)Math.Max(limit, Math.Ceiling(normal * worst) + 1);
                var blow = clock.Next(0);
                var after = new HashSet<(int, int)>();
                foreach (var (health, waiting) in states)
                {
                    // Until this blow: the cloud, the end of the wait for a potion and the start of the warning, in their order.
                    double h = health, ready = waiting / 100.0;
                    double from = 0;
                    foreach (double tick in cloud)
                    {
                        if (tick > every) break;
                        DrinkBetween(from, tick);
                        from = tick;
                        h -= cloudHurts;
                        lowest = Math.Min(lowest, h);
                        if (h <= 0) return h;
                    }
                    DrinkBetween(from, every);
                    for (int landed = 0; landed <= blow.Hits; landed++)
                    {
                        double left = h - landed * Math.Max(1, Math.Round(normal * blow.Strength));
                        lowest = Math.Min(lowest, left);
                        if (left <= 0) return left;
                        after.Add(((int)left, (int)Math.Round(Math.Max(0, ready - every) * 100)));
                    }

                    // Drinks as soon as it can in this stretch. What hurts comes first when both fall together.
                    void DrinkBetween(double from, double until)
                    {
                        while (true)
                        {
                            double at = Math.Max(from, ready);
                            if (h > limit) at = h <= raised ? Math.Max(at, warnFrom) : double.PositiveInfinity;
                            if (at >= until - 1e-6) return;
                            h = Math.Min(maximum, h + heal);
                            ready = at + wait;
                        }
                    }
                }
                cloud = cloud.Where(t => t > every).Select(t => t - every).ToList();
                if (blow.Move?.Kind == MoveKind.Cloud)
                {
                    cloudHurts = Math.Max(1, Math.Round(normal * clock.Cloud()));
                    while (clock.InCloud) clock.Cloud(); // its bites are counted here
                    cloud = Enumerable.Range(1, BossMoves.CloudSeconds).Select(t => (double)t).ToList();
                }
                states = after;
            }
            return lowest;
        }

        private static void Check(List<string> broken, string fight, IEnumerable<Fighter> fighters, CombatEnemyDefinition foe, double strength = 1)
        {
            foreach (var fighter in fighters)
                foreach (string style in RaidFighter.Styles)
                {
                    int blow = Math.Max(1, (int)Math.Round(fighter.Combat.IncomingDamageFrom(foe, style) * strength));
                    double lowest = LowestHealth(fighter.Combat.PlayerMaximumHealth, fighter.Combat.AutoPotionHealth, fighter.Heal, blow, foe.AttackInterval);
                    if (BossMoves.HeavyOf(foe).Count > 0)
                        lowest = Math.Min(lowest, LowestWithMoves(fighter.Combat.PlayerMaximumHealth, fighter.Combat.AutoPotionHealth, fighter.Heal, fighter.Combat.IncomingDamageFrom(foe, style) * strength, foe));
                    if (lowest <= 0)
                        broken.Add($"{fight}, level {fighter.Level} {style}, {fighter.Armour}: blows of {blow} every {foe.AttackInterval:0.##} s, drinks at {fighter.Combat.AutoPotionHealth}, a potion heals {fighter.Heal}");
                }
        }

        private static void None(List<string> broken) => Assert.IsEmpty(broken, string.Join("\n", broken));

        [Test]
        public void NoEnemyInAnAreaCanBeatAPreparedPlayer()
        {
            var db = Database();
            var broken = new List<string>();
            foreach (var area in db.CombatAreas)
                foreach (var enemy in area.Enemies)
                    Check(broken, enemy.DisplayName, Fighter.Of(db, Math.Max(area.RequiredLevel, enemy.Level)), enemy);
            None(broken);
        }

        [Test]
        public void NoDungeonCanBeatAPreparedPlayerAloneOrTogether()
        {
            var db = Database();
            var broken = new List<string>();
            foreach (var dungeon in db.Dungeons)
            {
                var fighters = Fighter.Of(db, dungeon.RecommendedLevel);
                foreach (var wave in dungeon.Waves)
                    Check(broken, $"{dungeon.DisplayName}: {wave.Enemy.DisplayName}", fighters, wave.Enemy, 1 + RaidCatalog.DungeonBlowPerPlayer * RaidCatalog.MaximumPlayers);
            }
            None(broken);
        }

        [Test]
        public void NoRaidBossCanBeatAPreparedPlayerBeforeTheTimeIsUp()
        {
            var db = Database();
            var broken = new List<string>();
            foreach (var boss in RaidCatalog.Bosses)
                Check(broken, boss.Name, Fighter.Of(db, boss.Level), boss.Foe(0, boss.Level), RaidCatalog.BlowStrength(boss, RaidTemper.Furious, boss.Minutes * 60));
            foreach (int level in new[] { 15, 20, 30, 40, 50, 60, 70, 80, 90, 99 })
                Check(broken, RaidCatalog.Giant.Name, Fighter.Of(db, level), RaidCatalog.Giant.Foe(0, level));
            None(broken);
        }

        /// <summary>The tower has no end, so it has to become too strong somewhere: above these floors.</summary>
        [Test]
        public void NoTowerFloorMeantForTheLevelCanBeatAPreparedPlayer()
        {
            var db = Database();
            var pool = TowerCatalog.Pool(db);
            var broken = new List<string>();
            foreach (int level in new[] { 60, 65, 70, 75, 80, 85, 90, 95, 99 })
            {
                var fighters = Fighter.Of(db, level);
                for (int week = 0; week < 30; week++)
                    for (int number = 1; number <= TowerCatalog.FairFloor(level); number++)
                    {
                        var floor = TowerCatalog.Floor(pool, 739000 + 7 * week, number);
                        Check(broken, $"floor {number}, {floor.Foe.DisplayName}", fighters, floor.Foe, floor.BlowStrength);
                    }
            }
            None(broken);
        }

        // The last dungeon, played out ---------------------------------------------------------------

        private static (int wins, double potions, double minutes) Throne(string style, int tries, int armourLevel = 99, int weaponLevel = 99, int potionLevel = 99, float step = .25f)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "hollow_throne");
            var potion = PotionOf(db, potionLevel);
            (int wins, double potions, double minutes) all = default;
            for (int i = 0; i < tries; i++)
            {
                UnityEngine.Random.InitState(100 + i);
                var session = RaidSimulation.Crafted(db, armourLevel, 0);
                var weapon = RaidSimulation.Crafted(db, weaponLevel, 0).Equipment.GetItemId(style, EquipmentSlot.Tool);
                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
                session.Equipment.Unequip(style, EquipmentSlot.Tool, session.Inventory); // a worn piece is never replaced by itself
                Assert.IsTrue(session.Equipment.Restore(style, EquipmentSlot.Tool, weapon, db, 99));
                session.Inventory.Set(potion.Id, 100000);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory));
                DungeonSimulation.Open(session, dungeon.Id);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                double seconds = 0;
                for (; session.Combat.IsActive && seconds < 3600; seconds += step) session.Combat.Tick(step);
                if (session.Combat.DefeatedCount(dungeon.Id) > 0) all.wins++;
                all.potions += (100000.0 - session.Inventory.Count(potion.Id)) / tries;
                all.minutes += seconds / 60 / tries;
            }
            return all;
        }

        [Test] public void AWeakWeaponWinsTheLastDungeonTooButDrinksFarMore() => Cases.Run(this);
        private void AWeakWeaponWinsTheLastDungeonTooButDrinksFarMore([Values("melee", "ranged", "magic")] string style)
        {
            var good = Throne(style, 12);
            var weak = Throne(style, 12, weaponLevel: 30);
            Assert.AreEqual((12, 12), (good.wins, weak.wins), $"{good} against {weak}");
            Assert.AreEqual(12, Throne(style, 12, armourLevel: 90).wins, "armour one tier lower");
            Assert.AreEqual(12, Throne(style, 12, step: CombatManager.AwayStepSeconds).wins, "in the long steps of the time away");
            Assert.Greater(good.potions, style == "melee" ? 16 : 20, "it is the last dungeon"); // the best shield saves a knight some
            Assert.Greater(weak.potions, good.potions * 1.3, $"{good} against {weak}");
        }

        [Test]
        public void AWeakPotionOrOldArmourStillLosesTheLastDungeon([Values("ranged", "magic")] string style)
        {
            Assert.LessOrEqual(Throne(style, 12, potionLevel: 50).wins, 1, "potions of level 45");
            Assert.LessOrEqual(Throne(style, 12, armourLevel: 50).wins, 1, "armour of level 50");
        }
    }
}
