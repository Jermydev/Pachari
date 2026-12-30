using System;
using System.Linq;
using System.Text;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>
    /// Plays the dungeons in a moment, alone by the normal fight and together by the raid engine, to see that a group has it
    /// as hard whatever its size. Used by DungeonTogetherTests; its long table is an explicit test there.
    /// </summary>
    public static class DungeonSimulation
    {
        public struct Outcome
        {
            public int Tries, Wins;
            public double Minutes, WinMinutes, HealthLeft, PotionsEach;
            public double WinPercent => 100.0 * Wins / Tries;
            public override string ToString() => $"{WinPercent:0}% in {Minutes:0.0} min, a win {(Wins > 0 ? WinMinutes / Wins : 0):0.0} ({HealthLeft:0}% left, {PotionsEach:0} potions)";
        }

        public static RaidBoss Boss(SkillDatabase database, string id) =>
            GameSession.CreateNew(0, "Any", DateTime.UtcNow, database).Raids.FindBoss(RaidBoss.DungeonBossId(id));

        private static string StyleFor(CombatManager combat, RaidBoss dungeon, int phase, string now) => RightType.StyleFor(combat, dungeon.Foe(phase, 99), now);

        /// <summary>A group in crafted gear that goes in as the class, and with the kind, that is done soonest: nothing can be changed later.</summary>
        public static Outcome Group(SkillDatabase database, RaidBoss dungeon, int players, int level, int tries, bool potions = true, string only = null)
        {
            var group = Enumerable.Range(0, players).Select(_ => RaidSimulation.Crafted(database, level, potions ? 1000000 : 0)).ToList();
            string best = "melee";
            foreach (var session in group) best = RightType.ClassFor(session.Combat, dungeon, level);
            if (only != null) best = only;
            double most = RaidKit.Of(group[0].Skills, group[0].Equipment).MostDamagePerSecond(database, dungeon);
            var outcome = new Outcome { Tries = tries };
            for (int run = 0; run < tries; run++)
            {
                var random = new Random(100003 + run);
                var battle = new RaidBattle(1, dungeon, group.Select((_, i) => ((ulong)(i + 1), "P" + i, level, "melee", most)), random);
                var fighters = group.Select(s => new RaidFighter(s, database, dungeon, 1, best, random)).ToList();
                const float step = .5f;
                int rested = 0;
                float rest = 0;
                while (battle.State == RaidState.Running)
                {
                    battle.Tick(step);
                    if (battle.Elapsed < 0) continue;
                    for (; rested < battle.Phase; rested++)
                    {
                        rest = dungeon.Wave(rested).Count * CombatManager.EnemyRespawnDelaySeconds;
                        foreach (var fighter in fighters) fighter.Heal(dungeon.Wave(rested).Count * CombatManager.RecoveryPercent / 100.0);
                    }
                    var now = new RaidMoment(dungeon.Foe(battle.Phase, level), 1, RaidCatalog.BlowStrength(dungeon, battle.Temper, battle.Elapsed, players),
                        dungeon.EnemyNumber(battle.Phase, battle.Health, battle.MaximumHealth), dungeon.FoeHealthLeft(battle.Phase, battle.Health, battle.MaximumHealth));
                    for (int i = 0; i < players; i++)
                    {
                        var me = fighters[i];
                        if (rest > 0) me.Rest(step); else me.Tick(step, now);
                        if (me.IsDown || Math.Floor(battle.Elapsed) != Math.Floor(battle.Elapsed - step))
                            battle.Hear((ulong)(i + 1), new RaidReport { fight = 1, stint = me.Stint, damage = me.Damage, health = me.Health, maximum = me.MaximumHealth, style = me.Style });
                    }
                    rest -= step;
                }
                if (battle.State == RaidState.Won)
                {
                    outcome.Wins++;
                    outcome.WinMinutes += (battle.Elapsed + RaidBattle.CountdownSeconds) / 60;
                }
                outcome.Minutes += (battle.Elapsed + RaidBattle.CountdownSeconds) / 60 / tries; // the group waits through the countdown too
                outcome.HealthLeft += 100 * battle.Health / battle.MaximumHealth / tries;
                outcome.PotionsEach += fighters.Average(f => f.PotionsUsed) / tries;
            }
            return outcome;
        }

        /// <summary>One player by the normal dungeon fight, in the style the last boss is weak to: how it is today.</summary>
        public static Outcome Alone(SkillDatabase database, RaidBoss dungeon, int level, int tries, bool potions = true)
        {
            var outcome = new Outcome { Tries = tries };
            for (int run = 0; run < tries; run++)
            {
                var session = RaidSimulation.Crafted(database, level, potions ? 1000000 : 0);
                RightType.Prepare(session.Combat, dungeon);
                string style = StyleFor(session.Combat, dungeon, dungeon.Phases - 1, "melee");
                Open(session, dungeon.Dungeon.Id);
                string potion = session.Equipment.GetItemId("combat", Pachari.Items.EquipmentSlot.Potion);
                long before = session.Inventory.Count(potion);
                if (!session.EnterOnce(dungeon.Dungeon, style)) throw new InvalidOperationException(session.Combat.LastMessage);
                double seconds = 0;
                for (; session.Combat.IsActive && seconds < 3600; seconds += .5) session.Combat.Tick(.5f);
                if (session.Combat.DefeatedCount(dungeon.Dungeon.Id) > 0)
                {
                    outcome.Wins++;
                    outcome.WinMinutes += seconds / 60;
                }
                outcome.Minutes += seconds / 60 / tries;
                outcome.PotionsEach += (double)(before - session.Inventory.Count(potion)) / tries;
            }
            return outcome;
        }

        /// <summary>One run and no more: "Stop after" ends it. Without that a dungeon begins again by itself.</summary>
        public static bool EnterOnce(this GameSession session, DungeonDefinition dungeon, string style) =>
            session.Combat.StartDungeon(dungeon, style) && session.WorkGoals.SetAmount(Pachari.Skills.WorkGoals.DungeonId(dungeon.Id), style, 1);

        /// <summary>Opens every gate on the way to the dungeons, as a player who got there has.</summary>
        public static void Open(GameSession session, string dungeonId)
        {
            foreach (string id in new[] { "marsh_wolf", "crystal_golem", "thorn_treant", "blackguard", "night_drake", "ashen_sanctum", "bell_crab", "obsidian_golem", "veil_magus" })
                if (id != dungeonId) session.Combat.Records[id] = 1000;
            session.Combat.Note(dungeonId + "_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
        }

        public static string Table(SkillDatabase database, int tries)
        {
            var text = new StringBuilder();
            foreach (var dungeon in GameSession.CreateNew(0, "Any", DateTime.UtcNow, database).Raids.Dungeons)
                foreach (int more in new[] { 0, 5, 10 })
                    foreach (bool potions in new[] { true, false })
                    {
                        int level = Math.Min(XpTable.MaxLevel, dungeon.Level + more);
                        if (level < dungeon.Level + more && more > 5) continue;
                        text.AppendLine($"{dungeon.Name} level {level}{(potions ? "" : " no potions")}: alone {Alone(database, dungeon, level, tries, potions)}" +
                            string.Concat(new[] { 2, 3, 4 }.Select(n => $" | {n}: {Group(database, dungeon, n, level, tries, potions)}")));
                    }
            return text.ToString();
        }
    }
}
