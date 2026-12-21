using System;

namespace Pachari.Game
{
    /// <summary>
    /// How likely a player falls in a fight that goes on and on, by the luck of the blocks and dodges. An average says "27 hours"
    /// where three blows in a row that get through are the end after five minutes. So this follows the chance of every amount of
    /// health from blow to blow, with the potions drunk as in the real fight.
    /// </summary>
    public struct FallRisk : IEquatable<FallRisk>
    {
        /// <summary>The health of the player: full, and at or below which a potion is drunk.</summary>
        public int Health, DrinkAt;
        /// <summary>What a potion heals; 0 without potions.</summary>
        public int Heal;
        /// <summary>The health got back after each win.</summary>
        public int Recovery;
        /// <summary>One blow, and one while the health is below a third.</summary>
        public int Blow, BlowWhenLow;
        /// <summary>The magic barrier; 0 for the other classes.</summary>
        public int Barrier;
        /// <summary>The chance to block or dodge a blow, from 0 to 1.</summary>
        public double Avoid;
        /// <summary>Blows an enemy gets in on average, the seconds between two, how long it lasts, and the wait for the next one.</summary>
        public double Blows, Interval, Seconds, Rest;

        public bool Equals(FallRisk other) => Numbers.Equals(other.Numbers);
        public override bool Equals(object other) => other is FallRisk risk && Equals(risk);
        public override int GetHashCode() => Numbers.GetHashCode();
        private (int, int, int, int, int, int, int, double, double, double, double, double) Numbers =>
            (Health, DrinkAt, Heal, Recovery, Blow, BlowWhenLow, Barrier, Avoid, Blows, Interval, Seconds, Rest);

        // Health in at most this many steps, the wait for a potion in quarters of a second: fine enough, and quick.
        private const int Steps = 300, Quarters = 4, Waits = (int)CombatManager.PotionCooldownSeconds * Quarters + 1;
        private const int MostFights = 60, MostBlows = 600;
        private const double Nothing = 1e-13;

        /// <summary>The falls to expect in an hour of this fight; 0 when the player can not fall.</summary>
        public double PerHour()
        {
            if (Blow <= 0 || Health <= 0 || Blows <= 0 || Seconds + Rest <= 0) return 0;
            int unit = Math.Max(1, (Health + Steps - 1) / Steps), full = Health / unit;
            var now = new double[Waits, full + 1];
            var next = new double[Waits, full + 1];
            now[0, full] = 1;
            double risk = 0, before = -1, blowsSoFar = 0, wait = Rest + Interval;
            var shield = new MagicBarrier();
            int blowsDone = 0;
            for (int fight = 1; fight <= MostFights && blowsDone < MostBlows; fight++)
            {
                double fell = 0;
                shield.Fill();
                int blows = (int)Math.Floor(Blows * fight) - (int)Math.Floor(blowsSoFar);
                blowsSoFar = Blows * fight;
                for (int i = 0; i < blows; i++, blowsDone++)
                {
                    shield.Recover((float)Interval);
                    int hard = Barrier > 0 ? Blow - shield.Take(Blow, Barrier) : Blow, low = Math.Min(hard, BlowWhenLow);
                    fell += Next(now, next, full, unit, wait, (hard + unit - 1) / unit, (low + unit - 1) / unit);
                    (now, next) = (next, now);
                    wait = Interval;
                }
                Rested(now, next, full);
                (now, next) = (next, now);
                wait = Rest + Interval + Math.Max(0, Seconds - blows * Interval);
                risk = fell;
                if (fell > .5) break; // hopeless
                Scale(now, full, 1 / (1 - fell));
                if (fight > 8 && Math.Abs(fell - before) <= 1e-3 * Math.Max(fell, 1e-9)) break; // it stays like this
                before = fell;
            }
            return risk * 3600 / (Seconds + Rest);
        }

        /// <summary>One blow later. Returns the chance that it was the last one.</summary>
        private double Next(double[,] now, double[,] next, int full, int unit, double wait, int hard, int low)
        {
            Array.Clear(next, 0, next.Length);
            double fell = 0;
            int heal = Heal / unit, drinkAt = DrinkAt / unit, third = Health / 3 / unit;
            for (int w = 0; w < Waits; w++)
                for (int h = 1; h <= full; h++)
                {
                    double chance = now[w, h];
                    if (chance < Nothing) continue;
                    // The potion that got ready before the blow is drunk then.
                    double ready = w / (double)Quarters - wait;
                    int health = h;
                    while (ready < 0 && heal > 0 && health <= drinkAt) { health = Math.Min(full, health + heal); ready += CombatManager.PotionCooldownSeconds; }
                    next[After(ref health, ready, 0), health] += chance * Avoid;
                    health -= health < third ? low : hard;
                    if (health <= 0) fell += chance * (1 - Avoid);
                    else next[After(ref health, ready, drinkAt), health] += chance * (1 - Avoid);

                    int After(ref int left, double until, int limit)
                    {
                        if (until <= 0 && heal > 0 && left <= limit) { left = Math.Min(full, left + heal); until = CombatManager.PotionCooldownSeconds; }
                        return Math.Clamp((int)Math.Ceiling(until * Quarters), 0, Waits - 1);
                    }
                }
            return fell;
        }

        // The enemy is beaten: some health comes back. The time for the potion is counted with the next blow.
        private void Rested(double[,] now, double[,] next, int full)
        {
            Array.Clear(next, 0, next.Length);
            int back = Recovery * full / Health;
            for (int w = 0; w < Waits; w++)
                for (int h = 1; h <= full; h++)
                    if (now[w, h] >= Nothing) next[w, Math.Min(full, h + back)] += now[w, h];
        }

        private static void Scale(double[,] chances, int full, double by)
        {
            if (by == 1) return;
            for (int w = 0; w < Waits; w++) for (int h = 1; h <= full; h++) chances[w, h] *= by;
        }
    }
}
