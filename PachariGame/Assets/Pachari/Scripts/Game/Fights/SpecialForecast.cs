using System;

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
        private const int Enemies = 48, WarmUp = 8;

        /// <param name="hit">One normal hit, with the luck of the gear on average.</param>
        /// <param name="evasion">The chance to dodge, from 0 to 1. Every dodge brings the next hit closer.</param>
        public static FightForecast PerEnemy(SpecialLoadout loadout, bool big, string style, int level, double hit, double every, double evasion, CombatEnemyFacts enemy, int playerHealth)
        {
            if (hit <= 0 || every <= 0 || enemy.Interval <= 0) return new FightForecast { Seconds = every };
            // A very tough enemy says enough on its own.
            int enemies = enemy.Health > hit * 200 ? 1 : Enemies, warmUp = enemies == 1 ? 0 : WarmUp;
            var fight = new SpecialFight(loadout, big);
            var sum = new FightForecast();
            double dodges = .5;
            for (int i = 0; i < enemies; i++)
            {
                fight.NewEnemy();
                double health = enemy.Health, took = 0, toHit = every, toBlow = enemy.Interval;
                int blows = 0;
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
                    health -= hit;
                    health -= fight.Strike(style, level, every, hit / every, enemy.IsBoss, (int)Math.Ceiling(health), playerHealth, 0, out int heal);
                    if (i >= warmUp) sum.Healed += heal;
                }
                if (i < warmUp) continue;
                sum.Seconds += took;
                sum.Blows += blows;
            }
            int counted = enemies - warmUp;
            return new FightForecast { Seconds = sum.Seconds / counted, Blows = sum.Blows / counted, Healed = sum.Healed / counted };
        }
    }

    /// <summary>The few things the forecast wants to know about an enemy.</summary>
    public readonly struct CombatEnemyFacts
    {
        public readonly int Health; public readonly double Interval; public readonly bool IsBoss;
        public CombatEnemyFacts(int health, double interval, bool boss) { Health = health; Interval = interval; IsBoss = boss; }
    }
}
