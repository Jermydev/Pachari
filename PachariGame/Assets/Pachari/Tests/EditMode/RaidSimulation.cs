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
    /// Plays whole raids in a moment, by the same rules as the game (real profiles, real gear, the host's own fight), to
    /// find out how often a group wins. Used by RaidBalanceTests; its long table is an explicit test there.
    /// </summary>
    public static class RaidSimulation
    {
        /// <summary>How well the group plays.</summary>
        public enum Play
        {
            /// <summary>Everyone goes in as the class, and with the kind, that is done soonest, and keeps it: in a raid nothing can be changed.</summary>
            RightStyle,
            /// <summary>Everyone keeps to the one style they train, spread over the group.</summary>
            OneStyleEach,
            /// <summary>Well chosen, but no potions.</summary>
            NoPotions,
        }

        public struct Outcome
        {
            public int Raids, Wins;
            public double Minutes, PotionsEach, HealthLeft, FirstFall;
            public double WinPercent => 100.0 * Wins / Raids;
        }

        private static HashSet<ItemDefinition> craftable;

        /// <summary>Noon on the next Saturday from today on: a profile knows the real time by its saves and never goes back before it, so a fixed date would only work until it is over.</summary>
        public static DateTime ComingSaturday => DateTime.Today.AddDays((DayOfWeek.Saturday - DateTime.Today.DayOfWeek + 7) % 7).AddHours(12);

        /// <summary>The best runes of this Magic level for every element: a mage without any casts weak spells.</summary>
        public static void GiveRunes(GameSession session, SkillDatabase database, int level, long count = 1000000)
        {
            foreach (var kinds in database.GearFor("magic", EquipmentSlot.Ammo).Where(i => i.RequiredSkillLevel <= level).GroupBy(i => i.RuneElement))
                session.Inventory.Set(kinds.OrderByDescending(i => i.AmmoDamagePercent).First().Id, count);
        }

        /// <summary>A player of this level in all four combat skills, in the best gear a crafter makes for it, with stocked potions.</summary>
        public static GameSession Crafted(SkillDatabase database, int level, int potions = 1000000)
        {
            var session = GameSession.CreateNew(0, "Raider", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            foreach (string old in session.Inventory.Slots.ToList()) session.Inventory.Set(old, 0);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            craftable ??= new HashSet<ItemDefinition>(database.Skills.SelectMany(s => s.Actions)
                .Where(a => a?.Item != null && a.Category != "Relics" && !a.Item.Id.StartsWith("elite_")).Select(a => a.Item));
            void Wear(string skill, EquipmentSlot slot, Func<ItemDefinition, double> worth)
            {
                var best = craftable.Where(i => i.Fits(skill, slot) && i.RequiredSkillLevel <= level && !i.IsBoltAmmo && !i.IsCrossbow && !i.IsHeavy() && !i.IsSpear() && !i.IsWand())
                    .OrderByDescending(worth).ThenByDescending(i => i.RequiredSkillLevel).FirstOrDefault();
                if (best == null || worth(best) <= 0) return;
                session.Equipment.Restore(skill, slot, best.Id, database, level);
                if (best.IsAmmo) session.Inventory.Set(best.Id, 1000000);
            }
            foreach (string style in RaidFighter.Styles)
            {
                Wear(style, EquipmentSlot.Tool, i => i.CombatPower);
                foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                    Wear(style, slot, i => i.CombatGuard + i.CombatPower);
            }
            Wear("ranged", EquipmentSlot.Ammo, i => 1 + i.AmmoDamagePercent); // stone ones add nothing, but a bow needs them
            GiveRunes(session, database, level);
            Wear("defence", EquipmentSlot.Tool, i => i.CombatGuard);
            Wear("combat", EquipmentSlot.Charm, i => i.CombatPower);
            foreach (string style in RaidFighter.Styles) GearPath.KeepWholeSet(session, database, style, craftable);
            var potion = craftable.Where(i => i.HealingAmount > 0 && database.Get("alchemy").Actions.Any(a => a.Item == i && a.RequiredLevel <= level))
                .OrderByDescending(i => i.HealingAmount).First();
            if (potions > 0)
            {
                session.Inventory.Set(potion.Id, potions);
                session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory);
            }
            return session;
        }

        /// <param name="only">The whole group keeps this one style from start to end.</param>
        /// <param name="roles">The roles in the group (GroupRoles), one for each player as far as they go.</param>
        public static Outcome Run(SkillDatabase database, RaidBoss boss, int players, int level, int raids, Play play = Play.RightStyle, int seed = 1, string only = null, params string[] roles)
        {
            var group = Enumerable.Range(0, players).Select(_ => Crafted(database, level, play == Play.NoPotions ? 0 : 1000000)).ToList();
            string best = RightType.ClassFor(group[0].Combat, boss, level);
            foreach (var session in group) RightType.ClassFor(session.Combat, boss, level); // the points and the element for this boss
            double most = RaidKit.Of(group[0].Skills, group[0].Equipment).MostDamagePerSecond(database, boss);
            var outcome = new Outcome { Raids = raids };
            for (int raid = 0; raid < raids; raid++)
            {
                var random = new Random(seed * 100003 + raid);
                // Who trains what differs from group to group.
                int shift = random.Next(3);
                string OwnStyle(int i) => only ?? RaidFighter.Styles[(i + shift) % 3];
                var battle = new RaidBattle(1, boss, group.Select((_, i) => ((ulong)(i + 1), "P" + i, level, "melee", most)), random);
                battle.UseRoles(id => (int)id <= roles.Length ? roles[id - 1] : "");
                var fighters = group.Select((s, i) => new RaidFighter(s, database, boss, 1, play == Play.OneStyleEach ? OwnStyle(i) : only ?? best, random) { Group = battle.Group }).ToList();
                const float step = .5f;
                double firstFall = 0;
                while (battle.State == RaidState.Running)
                {
                    battle.Tick(step);
                    if (battle.Elapsed < 0) continue;
                    var now = new RaidMoment(boss.Foe(battle.Phase, level), RaidCatalog.DamageTaken(battle.Temper),
                        RaidCatalog.BlowStrength(boss, battle.Temper, battle.Elapsed));
                    for (int i = 0; i < players; i++)
                    {
                        var me = fighters[i];
                        me.Tick(step, now);
                        if (me.IsDown && firstFall == 0) firstFall = battle.Elapsed;
                        // Reports go out about once a second.
                        if (me.IsDown || Math.Floor(battle.Elapsed) != Math.Floor(battle.Elapsed - step))
                            battle.Hear((ulong)(i + 1), new RaidReport { fight = 1, stint = me.Stint, damage = me.Damage, health = me.Health, maximum = me.MaximumHealth, style = me.Style });
                    }
                }
                if (battle.State == RaidState.Won) outcome.Wins++;
                outcome.Minutes += battle.Elapsed / 60 / raids;
                outcome.FirstFall += (firstFall > 0 ? firstFall : battle.Elapsed) / 60 / raids;
                outcome.HealthLeft += 100 * battle.Health / battle.MaximumHealth / raids;
                outcome.PotionsEach += fighters.Average(f => f.PotionsUsed) / raids;
            }
            return outcome;
        }

        /// <summary>One player at the giant for this many hours: damage a second with the pauses included, and potions used.</summary>
        public static (double damagePerSecond, double fallsPerHour, double potionsPerHour) Giant(SkillDatabase database, int level, bool potions, double hours = 2)
        {
            var random = new Random(level);
            var session = Crafted(database, level, potions ? 1000000 : 0);
            var me = new RaidFighter(session, database, RaidCatalog.Giant, 1, RightType.ClassFor(session.Combat, RaidCatalog.Giant, level), random);
            for (double t = 0; t < hours * 3600; t += .5)
            {
                int phase = (int)(t / (hours * 600)); // through the weaknesses evenly
                me.Tick(.5f, new RaidMoment(RaidCatalog.Giant.Foe(phase, level), 1, 1));
            }
            return (me.Damage / (hours * 3600), me.Falls / hours, me.PotionsUsed / hours);
        }

        /// <summary>For setting a boss up: when a group falls and how often it wins, for a few attack and health numbers.</summary>
        public static string Fit(SkillDatabase database, int bossIndex, int[] attacks, int[] healths, int[] levels, int raids)
        {
            var text = new StringBuilder();
            foreach (int attack in attacks)
                foreach (int health in healths)
                    foreach (int level in levels)
                    {
                        text.Append($"attack {attack} health {health} level {level}:");
                        foreach (int players in new[] { 2, 4 })
                        {
                            var o = Run(database, RaidCatalog.Bosses[bossIndex].With(health, attack), players, level, raids);
                            text.Append($"  {players}p {o.WinPercent:0}% {o.Minutes:0.0} min, fall {o.FirstFall:0.0}, {o.HealthLeft:0}% left, {o.PotionsEach:0} potions");
                        }
                        text.AppendLine();
                    }
            return text.ToString();
        }

        public static string Table(SkillDatabase database, RaidBoss boss, int raids)
        {
            var text = new StringBuilder();
            foreach (int difference in new[] { -10, -5, 0, 5, 10 })
                    foreach (var play in difference == 0 ? new[] { Play.RightStyle, Play.OneStyleEach, Play.NoPotions } : new[] { Play.RightStyle })
                    {
                        int level = Math.Min(XpTable.MaxLevel, boss.Level + difference);
                        text.Append($"{boss.Id} level {level} {play}:");
                        foreach (int players in new[] { 2, 3, 4 })
                        {
                            var o = Run(database, boss, players, level, raids, play);
                            text.Append($"  {players}p {o.WinPercent:0}% ({o.Minutes:0.0} min, first fall {o.FirstFall:0.0}, {o.HealthLeft:0}% left, {o.PotionsEach:0} potions)");
                        }
                        text.AppendLine();
                    }
            return text.ToString();
        }

        public static string GiantTable(SkillDatabase database)
        {
            var text = new StringBuilder();
            foreach (int level in new[] { 15, 30, 50, 70, 90, 99 })
            {
                var (with, falls, potions) = Giant(database, level, true);
                var (without, fallsWithout, _) = Giant(database, level, false);
                text.AppendLine($"giant level {level}: {with:0.0} a second with potions ({falls:0.0} falls, {potions:0} potions an hour), " +
                    $"{without:0.0} without ({fallsWithout:0.0} falls an hour), own part lasts {RaidCatalog.GiantPool(level) / with / 3600:0.0} to {RaidCatalog.GiantPool(level) / without / 3600:0.0} h");
            }
            return text.ToString();
        }
    }
}
