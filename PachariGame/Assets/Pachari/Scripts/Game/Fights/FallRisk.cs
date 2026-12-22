using System;
using System.Collections.Generic;
using System.Linq;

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
        /// <summary>For an enemy that winds up: its heavy blow as a multiple of the normal one, 0 without; which blow is the first heavy one, and one of how many.
        /// The one before it is lighter (BossMoves.LightBefore).</summary>
        public double Heavy;
        public (int first, int every) HeavyEvery;

        private bool IsHeavy(int blow) => Heavy > 0 && blow >= HeavyEvery.first && (blow - HeavyEvery.first) % HeavyEvery.every == 0;
        private double StrengthOf(int blow) => IsHeavy(blow) ? Heavy : IsHeavy(blow + 1) ? BossMoves.LightBefore : 1;

        public bool Equals(FallRisk other) => Numbers.Equals(other.Numbers);
        public override bool Equals(object other) => other is FallRisk risk && Equals(risk);
        public override int GetHashCode() => Numbers.GetHashCode();
        private (int, int, int, int, int, int, int, double, double, double, double, double, double) Numbers =>
            (Health, DrinkAt, Heal, Recovery, Blow, BlowWhenLow, Barrier, Avoid, Blows, Interval, Seconds, Rest, Heavy); // when a heavy blow comes hangs on the interval

        // Health in at most this many steps, the wait for a potion in quarters of a second: fine enough, and quick.
        private const int Steps = 300, Quarters = 4, Waits = (int)CombatManager.PotionCooldownSeconds * Quarters + 1;
        private const int MostFights = 150, MostBlows = 600;
        private const double Nothing = 1e-13;
        // From one fight to the next the health may change by this part of the whole and still count as steady.
        private const double Steady = 1e-5;
        // In half of the longest look it has to fall by this part of the whole to count as running down.
        private const double Slope = .015;

        /// <summary>
        /// The falls to expect in an hour of this fight; 0 when the player can not fall. One in the time until the first fall is to
        /// be expected: some fights are won for a while, and only the health that runs down with them is the end.
        /// </summary>
        public double PerHour()
        {
            if (Blow <= 0 || Health <= 0 || Blows <= 0 || Seconds + Rest <= 0) return 0;
            int unit = Math.Max(1, (Health + Steps - 1) / Steps), full = Health / unit;
            var now = new Chances(full);
            var next = new Chances(full);
            now.Add(0, full, 1);
            // With 2.3 blows in a fight the third one comes in 3 of 10: so every fight is alike, and it shows when nothing changes any more.
            int blows = (int)Math.Ceiling(Blows - 1e-6);
            double lastComes = Math.Min(1, Blows - blows + 1);
            // alive: the chance to get this far. fights: how many there are before the fall.
            double alive = 1, fights = 0, fell = 0, before = -1, wait = Rest + Interval;
            var means = new List<double>(); // the health on average after each fight
            var shield = new MagicBarrier();
            for (int fight = 1; fight <= LongestLook(blows); fight++)
            {
                fell = 0;
                fights += alive;
                double over = 0; // what the blows took too much, because they are rounded up
                shield.Fill();
                for (int i = 1; i <= blows; i++)
                {
                    shield.Recover((float)Interval);
                    double strength = StrengthOf(i);
                    int whole = strength == 1 ? Blow : Math.Max(1, (int)Math.Ceiling(Blow * strength));
                    if (IsHeavy(i)) shield.GetBack(BossMoves.WarnedBarrier);
                    int hard = Barrier > 0 ? whole - shield.Take(whole, Barrier) : whole, low = Math.Min(hard, (int)Math.Ceiling(BlowWhenLow * strength));
                    // Whoever sees it coming drinks before it, if there is a potion.
                    int drinkAt = IsHeavy(i) ? Math.Max(DrinkAt, whole + 1) : DrinkAt;
                    double hits = (1 - Avoid) * (i == blows ? lastComes : 1);
                    int steps = (hard + unit - 1) / unit;
                    over += hits * (steps - hard / (double)unit);
                    fell += Next(now, next, full, unit, wait, hits, steps, (low + unit - 1) / unit, drinkAt);
                    (now, next) = (next, now);
                    wait = Interval;
                }
                var (standing, health) = Rested(now, next, full, Recovery / (double)unit + over);
                (now, next) = (next, now);
                wait = Math.Max(0, Rest + Interval + Seconds - blows * Interval);
                fell /= standing + fell;
                alive *= 1 - fell;
                means.Add(health / Math.Max(standing, Nothing));
                if (fell > .5) break; // hopeless
                now.Scale(1 / standing);
                // It stays like this.
                if (fight > 8 && Math.Abs(fell - before) <= 1e-3 * Math.Max(fell, 1e-9) && Math.Abs(means[^1] - means[^2]) <= Steady * full) break;
                before = fell;
            }
            // From here on: the luck of the last fight again and again, or the end when the health has run down at this pace.
            double atOnce = Math.Max(fell, means.Count >= LongestLook(blows) ? RunsDown(means, full) : 0);
            return atOnce <= 0 ? 0 : 3600 / ((fights + alive / atOnce) * (Seconds + Rest));
        }

        private static int LongestLook(int blows) => Math.Min(MostFights, MostBlows / Math.Max(1, blows));

        // The part of the health that is lost with every fight, by the lowest points: between them it goes up and down with the potions.
        private static double RunsDown(List<double> means, int full)
        {
            int quarter = means.Count / 4;
            if (quarter < 2) return 0; // a raid is one long fight: the blows in it say enough
            double early = means.Skip(quarter).Take(quarter).Min(), late = means.Skip(means.Count - quarter).Min();
            return early - late < Slope * full ? 0 : (early - late) / (2 * quarter) / late;
        }

        /// <summary>One blow later, that hits with this chance. Returns the chance that it was the last one.</summary>
        private double Next(Chances now, Chances next, int full, int unit, double wait, double hits, int hard, int low, int before)
        {
            next.Clear();
            double fell = 0;
            int heal = Heal / unit, drinkAt = DrinkAt / unit, drinkBefore = before / unit, third = Health / 3 / unit;
            for (int w = 0; w < Waits; w++)
                for (int h = now.From[w]; h <= now.To[w]; h++)
                {
                    double chance = now.Of[w][h];
                    if (chance < Nothing) continue;
                    // The potion that got ready before the blow is drunk then.
                    double ready = w / (double)Quarters - wait;
                    int health = h;
                    while (ready < 0 && heal > 0 && health <= drinkBefore) { health = Math.Min(full, health + heal); ready += CombatManager.PotionCooldownSeconds; }
                    int then = After(ref health, ready, 0);
                    next.Add(then, health, chance * (1 - hits));
                    health -= health < third ? low : hard;
                    if (health <= 0) { fell += chance * hits; continue; }
                    then = After(ref health, ready, drinkAt);
                    next.Add(then, health, chance * hits);

                    int After(ref int left, double until, int limit)
                    {
                        if (until <= 0 && heal > 0 && left <= limit) { left = Math.Min(full, left + heal); until = CombatManager.PotionCooldownSeconds; }
                        return Math.Clamp((int)Math.Ceiling(until * Quarters), 0, Waits - 1);
                    }
                }
            return fell;
        }

        // The enemy is beaten: some health comes back. The time for the potion is counted with the next blow. Returns how many still stand, and their health in all.
        private (double standing, double health) Rested(Chances now, Chances next, int full, double back)
        {
            next.Clear();
            // Half a step more is one step in half of the cases: else small numbers would run down a health that holds.
            int least = (int)back;
            double oneMore = back - least, standing = 0, health = 0;
            for (int w = 0; w < Waits; w++)
                for (int h = now.From[w]; h <= now.To[w]; h++)
                {
                    double chance = now.Of[w][h];
                    if (chance < Nothing) continue;
                    int rested = Math.Min(full, h + least), better = Math.Min(full, rested + 1);
                    next.Add(w, rested, chance * (1 - oneMore));
                    next.Add(w, better, chance * oneMore);
                    standing += chance;
                    health += chance * (rested + (better - rested) * oneMore);
                }
            return (standing, health);
        }

        /// <summary>The chance of every amount of health, by the wait for the next potion. Knows where they lie, because most of it is empty.</summary>
        private sealed class Chances
        {
            public readonly double[][] Of = new double[Waits][];
            public readonly int[] From = new int[Waits], To = new int[Waits];

            public Chances(int full)
            {
                for (int w = 0; w < Waits; w++) { Of[w] = new double[full + 1]; From[w] = int.MaxValue; To[w] = -1; }
            }

            public void Add(int wait, int health, double chance)
            {
                if (chance <= 0) return;
                Of[wait][health] += chance;
                if (health < From[wait]) From[wait] = health;
                if (health > To[wait]) To[wait] = health;
            }

            public void Clear()
            {
                for (int w = 0; w < Waits; w++)
                {
                    if (To[w] < 0) continue;
                    Array.Clear(Of[w], From[w], To[w] - From[w] + 1);
                    From[w] = int.MaxValue; To[w] = -1;
                }
            }

            public void Scale(double by)
            {
                for (int w = 0; w < Waits; w++) for (int h = From[w]; h <= To[w]; h++) Of[w][h] *= by;
            }
        }
    }
}
