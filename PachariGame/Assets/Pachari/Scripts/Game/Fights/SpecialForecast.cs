using System;
using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What one enemy takes on average.</summary>
    public struct FightForecast
    {
        public double Seconds;
        /// <summary>The blows it gets in before it falls.</summary>
        public double Blows;
        /// <summary>The health the special attacks give back meanwhile.</summary>
        public double Healed;
    }

    /// <summary>
    /// How long one enemy lasts with the special attacks, played out for a row of them. An average would be wrong: an
    /// attack that only takes off what the last hit would have had too much makes no fight shorter.
    /// </summary>
    public static class SpecialForecast
    {
        private const int WarmUp = 8, Enemies = WarmUp + HitSpread.Enemies;

        /// <param name="hit">One normal hit, with the luck of the gear on average.</param>
        /// <param name="chance">Of a hundred hits so many do not miss.</param>
        /// <param name="evasion">The chance to dodge, from 0 to 1. Every dodge brings the next hit closer.</param>
        public static FightForecast PerEnemy(SpecialLoadout loadout, bool big, string style, int level, double hit, int chance, double every, double evasion, CombatEnemyFacts enemy, int playerHealth)
        {
            if (hit <= 0 || every <= 0 || enemy.Interval <= 0) return new FightForecast { Seconds = every };
            // A very tough enemy says enough on its own.
            int enemies = enemy.Health > hit * 200 ? 1 : Enemies, warmUp = enemies == 1 ? 0 : WarmUp;
            var fight = new SpecialFight(loadout, big);
            var sum = new FightForecast();
            var luck = HitLuck.Even();
            double dodges = .5;
            for (int i = 0; i < enemies; i++)
            {
                fight.NewEnemy();
                double health = enemy.Health, took = 0, toHit = every, toBlow = enemy.Interval;
                int blows = 0, hits = 0;
                while (health > 0)
                {
                    bool mine = toHit <= toBlow + 1e-6; // the player's hit comes first when both fall together
                    double step = Math.Max(0, mine ? toHit : toBlow);
                    took += step; toHit -= step; toBlow -= step;
                    fight.Wait(step);
                    while (health > 0 && fight.WoundDue >= 0)
                    {
                        double ago = fight.WoundDue;
                        health -= fight.Bite();
                        if (health <= 0) took -= ago;
                    }
                    if (health <= 0) break;
                    if (!mine)
                    {
                        blows++;
                        toBlow = enemy.Interval;
                        if ((dodges += evasion) >= 1) { dodges--; toHit -= ClassDefence.QuickShot * every; }
                        continue;
                    }
                    toHit += every;
                    if (luck.Hits(chance, fight.IsReadyIn(style, level, every))) health -= Math.Max(1, Math.Round(hit * HitSpread.Even(i, hits++)));
                    health -= fight.Strike(style, level, every, hit / every * (chance / 100.0), enemy.IsBoss, (int)Math.Ceiling(health), playerHealth, 0, out int heal);
                    if (i >= warmUp) sum.Healed += heal;
                }
                if (i < warmUp) continue;
                sum.Seconds += took;
                sum.Blows += blows;
            }
            int counted = enemies - warmUp;
            return new FightForecast { Seconds = sum.Seconds / counted, Blows = sum.Blows / counted, Healed = sum.Healed / counted };
        }

        /// <summary>
        /// So many of these enemies one after the other, each as it is really fought when the player dodges nothing and no gear hits twice by luck: how long it
        /// stands, and when a special attack heals or keeps a blow away. For the chance to fall (FallRisk), where an average is not enough.
        /// </summary>
        /// <param name="hit">One normal hit.</param>
        /// <param name="perSecond">The normal damage a second, by which the special attacks go.</param>
        public static FightShape[] OneByOne(SpecialLoadout loadout, bool big, string style, int level, int hit, int chance, double perSecond, double every, CombatEnemyFacts enemy, int playerHealth)
        {
            if (hit <= 0 || every <= 0 || enemy.Interval <= 0) return new[] { new FightShape { Seconds = every } };
            var fights = new FightShape[enemy.Health > hit * 200L ? 1 : FallRisk.MostFights];
            var fight = new SpecialFight(loadout, big);
            var heals = new List<(double, int)>();
            var guarded = new List<bool>();
            var luck = HitLuck.Even();
            // One of them gets the softest hits there are: it lasts longer than all others, and perhaps up to a heavy blow that they never see.
            var softest = HitSpread.Worst();
            for (int i = 0; i < fights.Length; i++)
            {
                fight.NewEnemy();
                heals.Clear();
                guarded.Clear();
                int health = enemy.Health, hits = 0;
                double now = 0, toHit = every, toBlow = enemy.Interval;
                while (health > 0)
                {
                    bool mine = toHit <= toBlow + 1e-6;
                    double step = Math.Max(0, mine ? toHit : toBlow);
                    now += step; toHit -= step; toBlow -= step;
                    fight.Wait(step);
                    double ago = 0;
                    while (health > 0 && fight.WoundDue >= 0) { ago = fight.WoundDue; health -= fight.Bite(); }
                    if (health <= 0) { now -= ago; break; }
                    if (!mine) { guarded.Add(fight.Guard()); toBlow = enemy.Interval; continue; }
                    toHit = every;
                    if (luck.Hits(chance, fight.IsReadyIn(style, level, every))) health -= Math.Max(1, (int)Math.Round(hit * (i > 0 && i == fights.Length - 1 ? softest.Next() : HitSpread.Even(i, hits++))));
                    health -= fight.Strike(style, level, every, perSecond, enemy.IsBoss, health, playerHealth, 0, out int heal);
                    if (heal > 0) heals.Add((now, heal));
                }
                fights[i] = new FightShape { Seconds = now, Heals = heals.Count > 0 ? heals.ToArray() : Array.Empty<(double, int)>(), Guarded = guarded.Contains(true) ? guarded.ToArray() : Array.Empty<bool>() };
            }
            return fights;
        }
    }

    /// <summary>The few things the forecast wants to know about an enemy.</summary>
    public readonly struct CombatEnemyFacts
    {
        public readonly int Health; public readonly double Interval; public readonly bool IsBoss;
        public CombatEnemyFacts(int health, double interval, bool boss) { Health = health; Interval = interval; IsBoss = boss; }
    }
}
