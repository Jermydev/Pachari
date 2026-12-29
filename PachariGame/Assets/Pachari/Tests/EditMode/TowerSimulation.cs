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
    /// Climbs the Endless Tower in a moment with the game's own rules and real gear, to find out how far each level gets
    /// and what it pays. Used by TowerBalanceTests; its long table is an explicit test there.
    /// </summary>
    public static class TowerSimulation
    {
        public struct Outcome
        {
            public double Floors, Lowest, Highest, Minutes, Potions, XpPerHour, GoldPerHour;
        }

        public sealed class Clock : IRaidClock { public DateTime LocalNow { get; set; } = new(2026, 12, 16, 12, 0, 0); }

        /// <summary>Climbs a number of times, each in another week, changing to the style each floor is weak to.</summary>
        public static Outcome Run(SkillDatabase database, int level, int climbs, bool best = false, bool oneStyle = false, int potions = 1000000)
        {
            var outcome = new Outcome { Lowest = double.MaxValue };
            double seconds = 0, xp = 0, gold = 0;
            for (int i = 0; i < climbs; i++)
            {
                var session = RaidSimulation.Crafted(database, level, potions);
                if (best) WearRaidGear(database, session, level);
                var clock = new Clock();
                clock.LocalNow = clock.LocalNow.AddDays(7 * i);
                var tower = new EndlessTower(session, database, amount => gold += amount, new Random(level * 1000 + i)) { Clock = clock };
                // The milestones are paid once, so they don't belong in what an hour pays.
                tower.Restore(new Pachari.Save.SaveData { towerPaidFloor = 100000 });
                string own = RaidFighter.Styles[i % 3];
                if (oneStyle) tower.UseStyle(own);
                if (!tower.Enter()) throw new InvalidOperationException(tower.WhyNot());
                while (tower.IsRunning)
                {
                    if (!oneStyle && tower.RestLeft > 0) { RightType.Take(session.Combat, tower.Floor.Foe); tower.UseStyle(RightType.StyleFor(session.Combat, tower.Floor.Foe)); }
                    tower.Tick(.5f);
                }
                var result = tower.Result;
                outcome.Floors += (double)result.Floors / climbs;
                outcome.Lowest = Math.Min(outcome.Lowest, result.Floors);
                outcome.Highest = Math.Max(outcome.Highest, result.Floors);
                outcome.Potions += (double)result.PotionsUsed / climbs;
                seconds += result.Seconds;
                xp += result.Xp.Where(x => x.Key != "defence").Sum(x => x.Value);
            }
            outcome.Minutes = seconds / 60 / climbs;
            outcome.XpPerHour = xp / seconds * 3600;
            outcome.GoldPerHour = gold / seconds * 3600;
            return outcome;
        }

        /// <summary>The raid gear a player of this level can use, where it is stronger than the crafted set. No crossbow: they carry arrows.</summary>
        public static void WearRaidGear(SkillDatabase database, GameSession session, int level)
        {
            foreach (var item in RaidCatalog.Bosses.SelectMany(b => b.GearIds).Select(database.FindItem).Where(i => i != null && i.RequiredSkillLevel <= level && !i.IsCrossbow).OrderBy(i => i.RequiredSkillLevel))
                foreach (var (skill, slot) in new[] { ("melee", EquipmentSlot.Tool), ("ranged", EquipmentSlot.Tool), ("magic", EquipmentSlot.Tool), ("defence", EquipmentSlot.Tool), ("combat", EquipmentSlot.Charm) })
                {
                    var worn = database.FindItem(session.Equipment.GetItemId(skill, slot));
                    if (!item.Fits(skill, slot) || (worn != null && worn.CombatPower + worn.CombatGuard >= item.CombatPower + item.CombatGuard)) continue;
                    session.Equipment.Unequip(skill, slot, session.Inventory); // a worn piece is never replaced by itself
                    if (!session.Equipment.Restore(skill, slot, item.Id, database, level)) throw new InvalidOperationException(item.Id);
                }
        }

        /// <summary>
        /// The best area for a player of this level in the same gear: the enemy that pays the most XP an hour while they can
        /// stand there for at least an hour, with the gold that comes with it.
        /// </summary>
        public static (double xpPerHour, double goldPerHour, string enemy) BestArea(SkillDatabase database, int level)
        {
            (double xp, double gold, string enemy) best = default;
            var session = RaidSimulation.Crafted(database, level);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id)))
                session.Combat.Records[gate] = 1000;
            session.Combat.Note("summit_map");
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                {
                    session.Combat.Stop();
                    RightType.Take(session.Combat, enemy);
                    string style = RightType.StyleFor(session.Combat, enemy);
                    if (!session.Combat.StartAreaCombat(area, enemy, style)) continue;
                    double kills = session.Combat.EstimatedKillsPerHour;
                    double xp = kills * enemy.ExperienceReward * (100 + session.Combat.XpBonusElsewhere(style, style)) / 100; // the tower pays the bonuses too
                    if (xp > best.xp) best = (xp, kills * CombatManager.GoldFor(enemy), enemy.DisplayName);
                }
            return best;
        }

        public static string Table(SkillDatabase database, int climbs)
        {
            var text = new StringBuilder();
            void Line(string name, Outcome o, int level)
            {
                var area = BestArea(database, level);
                text.AppendLine($"{name}: floor {o.Floors:0.0} ({o.Lowest:0} to {o.Highest:0}), {o.Minutes:0} min, {o.Potions:0} potions, " +
                    $"XP {o.XpPerHour:N0} an hour = {100 * o.XpPerHour / area.xpPerHour:0}% of {area.enemy}, gold {o.GoldPerHour:N0} = {100 * o.GoldPerHour / area.goldPerHour:0}%");
            }
            foreach (int level in new[] { 60, 70, 80, 90, 99 }) Line($"level {level}, crafted gear", Run(database, level, climbs), level);
            Line("level 99, best gear", Run(database, 99, climbs, best: true), 99);
            foreach (int level in new[] { 60, 90, 99 })
            {
                Line($"level {level}, one style", Run(database, level, climbs, oneStyle: true), level);
                Line($"level {level}, no potions", Run(database, level, climbs, potions: 0), level);
            }
            return text.ToString();
        }
    }
}
