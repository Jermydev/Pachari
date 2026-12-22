using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>One enemy as it is fought without luck: how long it stands, and what the special attacks do for the player meanwhile.</summary>
    public sealed class FightShape
    {
        /// <summary>From its first moment to its last.</summary>
        public double Seconds;
        /// <summary>The health that special attacks give back, and when.</summary>
        public (double at, int health)[] Heals = Array.Empty<(double, int)>();
        /// <summary>Which of its blows a special attack keeps away, by their number from 0.</summary>
        public bool[] Guarded = Array.Empty<bool>();
    }

    /// <summary>
    /// How likely a player falls in a fight that goes on and on, by the luck of the blocks and dodges. An average says "27 hours"
    /// where three blows in a row that get through are the end after five minutes. So this follows the chance of every amount of
    /// health from blow to blow, with the potions drunk as in the real fight. No two enemies fall alike, because the special attacks go on
    /// charging: with one average enemy a mage who blocks nothing would live the same lucky round again and again.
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
        /// <summary>The seconds between two blows, and the wait for the next enemy. Nothing is drunk in that wait.</summary>
        public double Interval, Rest;
        /// <summary>The seconds between two hits of the player, and whether a dodge brings the next one closer. Who dodges nothing fights longer, and gets more blows.</summary>
        public double HitSeconds;
        public bool DodgesHasten;
        /// <summary>The chance that a heavy blow is answered with a hit. The enemy falls sooner then, and there is less time for the potions.</summary>
        public double StrikesBack;
        /// <summary>The enemies one after the other, as they are really fought.</summary>
        public IReadOnlyList<FightShape> Fights;
        /// <summary>For an enemy that winds up: its heavy blow as a multiple of the normal one, 0 without; which blow is the first heavy one, and one of how many.
        /// The one before it is lighter (BossMoves.LightBefore).</summary>
        public double Heavy;
        public (int first, int every) HeavyEvery;

        private bool IsHeavy(int blow) => Heavy > 0 && blow >= HeavyEvery.first && (blow - HeavyEvery.first) % HeavyEvery.every == 0;
        private double StrengthOf(int blow) => IsHeavy(blow) ? Heavy : IsHeavy(blow + 1) ? BossMoves.LightBefore : 1;

        public bool Equals(FallRisk other) => ReferenceEquals(Fights, other.Fights) && Numbers.Equals(other.Numbers);
        public override bool Equals(object other) => other is FallRisk risk && Equals(risk);
        public override int GetHashCode() => Numbers.GetHashCode();
        private (int, int, int, int, int, int, int, double, double, double, double, bool, double, double) Numbers =>
            (Health, DrinkAt, Heal, Recovery, Blow, BlowWhenLow, Barrier, Avoid, Interval, Rest, HitSeconds, DodgesHasten, StrikesBack, Heavy); // when a heavy blow comes hangs on the interval

        // Health point by point for every player there is, the wait for a potion in quarters of a second: fine enough, and quick.
        private const int Steps = 600, Quarters = 4, Waits = (int)CombatManager.PotionCooldownSeconds * Quarters + 1;
        /// <summary>So many enemies are looked at, or as many as land this many blows.</summary>
        public const int MostFights = 150;
        private const int MostBlows = 600;
        // A dodge brings the next hit a quarter of the wait closer, a hit back a whole one: so many quarters are told apart in one fight.
        private const int DodgeQuarters = 1, HitQuarters = 4, MostSooner = 14;
        private const double Nothing = 1e-9, Moment = 1e-6;
        // From one round of fights to the next the health may change by this part of the whole and still count as steady.
        private const double Steady = 1e-3;
        private const int Round = 25;
        // In half of the longest look it has to fall by this part of the whole to count as running down.
        private const double Slope = .015;

        private int BlowsIn(FightShape fight) => Math.Max(0, (int)Math.Ceiling((fight.Seconds - Moment) / Interval) - 1);

        /// <summary>
        /// The falls to expect in an hour of this fight; 0 when the player can not fall. One in the time until the first fall is to
        /// be expected: some fights are won for a while, and only the health that runs down with them is the end.
        /// </summary>
        public double PerHour()
        {
            if (Blow <= 0 || Health <= 0 || Interval <= 0 || Fights == null || Fights.Count == 0) return 0;
            int unit = Math.Max(1, (Health + Steps - 1) / Steps), full = Health / unit;
            var look = new Look(this, unit, full);
            // alive: the chance to get this far. fights: how many there are before the fall. since: the falls and the seconds of the last round.
            double alive = 1, fights = 0, seconds = 0, time = 0, before = -1, falls = 0, atOnce = 0;
            var means = new List<double>(); // the health on average after each fight
            int blows = 0, number = 0;
            bool steady = false;
            for (; !steady && number < MostFights && blows < MostBlows; number++)
            {
                var fight = Fights[number % Fights.Count];
                blows += Math.Max(1, BlowsIn(fight));
                fights += alive;
                time += alive * (fight.Seconds + Rest);
                seconds += fight.Seconds + Rest;
                double fell = look.Fight(fight, out double health);
                alive *= 1 - fell;
                if (fell > .5 || alive < .001) return 3600 / time; // hopeless
                means.Add(health);
                falls += fell;
                if (number % Round != Round - 1) continue;
                // A whole round: it stays like this when the next one is the same.
                atOnce = falls / Round;
                steady = number >= 2 * Round && Math.Abs(atOnce - before) <= .05 * Math.Max(atOnce, 1e-7) && Math.Abs(Mean(means, Round) - Mean(means, 0)) <= Steady * full;
                (before, falls) = (atOnce, 0);
            }
            // From here on: the luck of the last round again and again, or the end when the health has run down at this pace.
            if (number % Round > 0 && number < Round) atOnce = falls / number;
            atOnce = Math.Max(atOnce, look.EveryKind(Fights));
            atOnce = Math.Max(Math.Max(atOnce, (1 - alive) / means.Count), steady ? 0 : RunsDown(means, full));
            return atOnce <= 0 ? 0 : 3600 / (time + alive / atOnce * seconds / means.Count);
        }

        private static double Mean(List<double> means, int back)
        {
            double sum = 0;
            for (int i = means.Count - back - Round; i < means.Count - back; i++) sum += means[i];
            return sum / Round;
        }

        // The part of the health that is lost with every fight, when it goes on falling as fast as before. The averages of the last three quarters: from one
        // fight to the next it goes up and down with the potions, and at first it comes down from full health to where the potions hold it.
        private static double RunsDown(List<double> means, int full)
        {
            int quarter = means.Count / 4;
            if (quarter < 2) return 0; // a raid is one long fight: the blows in it say enough
            double second = 0, third = 0, last = 0;
            for (int i = means.Count - quarter, n = 0; n < quarter; i++, n++) { last += means[i]; third += means[i - quarter]; second += means[i - 2 * quarter]; }
            (second, third, last) = (second / quarter, third / quarter, last / quarter);
            double before = second - third, now = third - last;
            return before + now < Slope * full || now < before * .7 ? 0 : now / quarter / last;
        }

        /// <summary>Goes through the fights with every amount of health the player can have, and how likely each is.</summary>
        private sealed class Look
        {
            private readonly FallRisk kit;
            private readonly int unit, full, heal, drinkAt, third;
            private readonly MagicBarrier shield = new();
            // By the number of dodges in this fight, because each one ends it sooner.
            private Chances[] now, next;
            private Chances start, end;

            public Look(FallRisk kit, int unit, int full)
            {
                (this.kit, this.unit, this.full) = (kit, unit, full);
                (heal, drinkAt, third) = (kit.Heal / unit, kit.DrinkAt / unit, kit.Health / 3 / unit);
                int kinds = kit.DodgesHasten && kit.Avoid > 0 || kit.StrikesBack > 0 ? MostSooner + 1 : 1;
                now = new Chances[kinds]; next = new Chances[kinds];
                for (int d = 0; d < kinds; d++) (now[d], next[d]) = (new Chances(full), new Chances(full));
                (start, end) = (new Chances(full), new Chances(full));
                // Not just from full health: who comes in with a scratch, or drank a moment later, meets the same enemies in another moment. A mage who
                // blocks nothing would else be judged by one lucky round.
                int scratches = Math.Clamp(kit.Blow / unit, 1, Math.Max(1, full / 3));
                for (int i = 0; i < scratches; i++) start.Add(0, full - i, 1.0 / scratches);
            }

            /// <summary>
            /// The fights with this enemy that are unlike the others come seldom, and then perhaps to somebody who is nearly beaten: the chance to fall in the
            /// next one, whichever kind it is.
            /// </summary>
            public double EveryKind(IReadOnlyList<FightShape> fights)
            {
                var kinds = new Dictionary<(int, int, int), (FightShape fight, int count)>();
                foreach (var fight in fights)
                {
                    int guarded = 0;
                    for (int i = 0; i < fight.Guarded.Length; i++) if (fight.Guarded[i]) guarded = guarded * 31 + i + 1;
                    var key = ((int)Math.Round(fight.Seconds * 10), fight.Heals.Length > 0 ? 1 + (int)fight.Heals[0].at : 0, guarded);
                    kinds[key] = kinds.TryGetValue(key, out var had) ? (had.fight, had.count + 1) : (fight, 1);
                }
                var standing = new Chances(full);
                standing.CopyFrom(start);
                double falls = 0;
                foreach (var (fight, count) in kinds.Values)
                {
                    start.Clear();
                    start.CopyFrom(standing);
                    falls += Fight(fight, out _) * count / fights.Count;
                }
                return falls;
            }

            /// <summary>One enemy. Returns the chance to fall there, and the health on average of those who do not.</summary>
            public double Fight(FightShape fight, out double health)
            {
                double fell = 0;
                shield.Fill();
                end.Clear();
                (now[0], start) = (start, now[0]);
                for (int blow = 1; ; blow++)
                {
                    double from = (blow - 1) * kit.Interval, lands = blow * kit.Interval;
                    bool heavy = kit.IsHeavy(blow), guarded = blow <= fight.Guarded.Length && fight.Guarded[blow - 1], goesOn = false;
                    shield.Recover((float)kit.Interval);
                    double strength = kit.StrengthOf(blow);
                    int whole = strength == 1 ? kit.Blow : Math.Max(1, (int)Math.Ceiling(kit.Blow * strength));
                    // Whoever sees it coming drinks before it, if there is a potion.
                    int raised = heavy ? Math.Max(drinkAt, (whole + 1) / unit) : drinkAt;
                    int hard = 0, low = 0;
                    if (!guarded)
                    {
                        hard = kit.Barrier > 0 ? whole - shield.Take(whole, kit.Barrier) : whole;
                        low = Math.Min(hard, (int)Math.Ceiling(kit.BlowWhenLow * strength));
                        (hard, low) = ((hard + unit - 1) / unit, (low + unit - 1) / unit);
                    }
                    for (int d = 0; d < now.Length; d++)
                    {
                        if (now[d].IsEmpty) continue;
                        double sooner = d * kit.HitSeconds / HitQuarters, over = Math.Max(from, fight.Seconds - sooner);
                        bool last = over <= lands + Moment;
                        if (last) fell += Pass(now[d], from, over, lands - BossMoves.WarnSeconds, raised, fight.Heals, sooner, null, guarded, hard, low);
                        else fell += Pass(now[d], from, lands, lands - BossMoves.WarnSeconds, raised, fight.Heals, sooner, After(d, heavy), guarded, hard, low);
                        now[d].Clear();
                        goesOn |= !last;
                    }
                    (now, next) = (next, now);
                    if (!goesOn) break;
                }
                double standing = end.Settle(out health);
                (start, end) = (end, start);
                return Math.Clamp(fell / (standing + fell), 0, 1);
            }

            // How the fight goes on after a blow, and how likely: with or without a hit back, and for each of them where the blow landed and where it was avoided.
            private (double part, Chances held, Chances avoided)[] After(int d, bool heavy)
            {
                Chances Sooner(int quarters) => next[Math.Min(d + quarters, next.Length - 1)];
                int dodge = kit.DodgesHasten ? DodgeQuarters : 0;
                after[0] = (1, next[d], Sooner(dodge));
                after[1] = default;
                if (heavy && kit.StrikesBack > 0)
                {
                    after[0].part = 1 - kit.StrikesBack;
                    after[1] = (kit.StrikesBack, Sooner(HitQuarters), Sooner(HitQuarters + dodge));
                }
                return after;
            }
            private readonly (double part, Chances held, Chances avoided)[] after = new (double, Chances, Chances)[2];

            // The time up to a blow, with the potions and the special attacks that heal, and then the blow: it is held off, or it lands. Without one the enemy is beaten.
            private double Pass(Chances all, double from, double until, double warned, int raised, (double at, int health)[] heals, double sooner, (double part, Chances held, Chances avoided)[] goesOn, bool guarded, int hard, int low)
            {
                double fell = 0;
                bool beaten = goesOn == null, healed = false;
                foreach (var (when, _) in heals) healed |= when - sooner > from - Moment && when - sooner <= until + Moment;
                double hits = guarded ? 0 : 1 - kit.Avoid;
                for (int w = 0; w < Waits; w++)
                {
                    if (all.To[w] < 0) continue;
                    var (least, more) = Split(from + w / (double)Quarters - until);
                    int most = all.To[w];
                    if (!healed && !beaten && most > raised)
                    {
                        // Most of the time nothing is drunk.
                        int high = Math.Max(all.From[w], raised + 1);
                        foreach (var (part, held, avoided) in goesOn) if (part > 0) fell += Blow(all.Of[w], high, most, least, more, part, hits, hard, low, held, guarded ? held : avoided);
                        most = high - 1;
                    }
                    for (int h = all.From[w]; h <= most; h++)
                    {
                        double chance = all.Of[w][h];
                        if (chance < Nothing) continue;
                        int health = h;
                        double ready = from + w / (double)Quarters, at = from;
                        foreach (var (when, given) in heals)
                        {
                            double moment = when - sooner;
                            if (moment <= from - Moment || moment > until + Moment) continue;
                            Drink(ref health, ref ready, at, moment, warned, raised);
                            health = Math.Min(full, health + given / unit);
                            at = moment;
                        }
                        Drink(ref health, ref ready, at, until, warned, raised);
                        if (beaten)
                        {
                            health = Math.Min(full, health + kit.Recovery / unit);
                            if (ready <= until + Moment && heal > 0 && health <= drinkAt && health < full) { health = Math.Min(full, health + heal); ready = until + CombatManager.PotionCooldownSeconds; }
                            Put(end, ready - until - kit.Rest, health, chance);
                            continue;
                        }
                        int left = health - (health < third ? low : hard);
                        foreach (var (part, held, avoided) in goesOn)
                        {
                            if (part <= 0) continue;
                            if (hits < 1) Put(guarded ? held : avoided, ready - until, health, chance * part * (1 - hits));
                            if (hits > 0 && left > 0) Put(held, ready - until, left, chance * part * hits);
                        }
                        if (left <= 0) fell += chance * hits;
                    }
                }
                return fell;
            }

            // The blow for everybody with this much health and more, who all wait for the next potion as long.
            private double Blow(double[] all, int from, int most, int least, double more, double part, double hits, int hard, int low, Chances held, Chances avoided)
            {
                double fell = 0;
                if (hits < 1) { avoided.Move(all, from, most, 0, least, part * (1 - hits) * (1 - more)); if (more > 0) avoided.Move(all, from, most, 0, least + 1, part * (1 - hits) * more); }
                if (hits <= 0) return 0;
                for (int half = 0; half < 2; half++)
                {
                    // Some gear makes a blow weaker for who is nearly beaten.
                    int first = half == 0 ? from : Math.Max(from, third), last = half == 0 ? Math.Min(most, third - 1) : most, takes = half == 0 ? low : hard;
                    int stands = Math.Max(first, takes + 1);
                    for (int h = first; h < stands && h <= last; h++) fell += all[h] * hits * part;
                    held.Move(all, stands, last, takes, least, part * hits * (1 - more));
                    if (more > 0) held.Move(all, stands, last, takes, least + 1, part * hits * more);
                }
                return fell;
            }

            // Drinks whenever the wait is over and the health is low enough: from the warning on also when it is too low for the blow that comes.
            private void Drink(ref int health, ref double ready, double from, double until, double warned, int raised)
            {
                while (heal > 0 && health <= raised && health < full)
                {
                    double at = Math.Max(ready, health <= drinkAt ? from : Math.Max(from, warned));
                    if (at >= until - Moment) return;
                    health = Math.Min(full, health + heal);
                    ready = at + CombatManager.PotionCooldownSeconds;
                    from = at;
                }
            }

            // A wait between two quarters is one of them or the other. Potions and blows drift past each other by less than that, and what comes first can decide.
            private static (int least, double more) Split(double wait)
            {
                double quarters = Math.Clamp(wait * Quarters, 0, Waits - 1);
                int least = (int)(quarters + Moment);
                double more = quarters - least;
                return (least, more <= Moment || least >= Waits - 1 ? 0 : more);
            }

            private static void Put(Chances into, double wait, int health, double chance)
            {
                var (least, more) = Split(wait);
                Put(into, least, more, health, chance);
            }

            private static void Put(Chances into, int least, double more, int health, double chance)
            {
                into.Add(least, health, chance * (1 - more));
                if (more > 0) into.Add(least + 1, health, chance * more);
            }
        }

        /// <summary>The chance of every amount of health, by the wait for the next potion. Knows where they lie, because most of it is empty.</summary>
        private sealed class Chances
        {
            public readonly double[][] Of = new double[Waits][];
            public readonly int[] From = new int[Waits], To = new int[Waits];
            public bool IsEmpty { get; private set; } = true;

            public Chances(int full)
            {
                for (int w = 0; w < Waits; w++) { Of[w] = new double[full + 1]; From[w] = int.MaxValue; To[w] = -1; }
            }

            public void Add(int wait, int health, double chance)
            {
                if (chance <= 0) return;
                IsEmpty = false;
                Of[wait][health] += chance;
                if (health < From[wait]) From[wait] = health;
                if (health > To[wait]) To[wait] = health;
            }

            /// <summary>Takes a whole stretch over, with so much less health.</summary>
            public void Move(double[] from, int first, int last, int less, int wait, double part)
            {
                if (first > last) return;
                IsEmpty = false;
                var row = Of[wait];
                for (int h = first; h <= last; h++) row[h - less] += from[h] * part;
                From[wait] = Math.Min(From[wait], first - less);
                To[wait] = Math.Max(To[wait], last - less);
            }

            public void CopyFrom(Chances other)
            {
                IsEmpty = other.IsEmpty;
                for (int w = 0; w < Waits; w++)
                {
                    if (other.To[w] >= 0) Array.Copy(other.Of[w], other.From[w], Of[w], other.From[w], other.To[w] - other.From[w] + 1);
                    (From[w], To[w]) = (other.From[w], other.To[w]);
                }
            }

            public void Clear()
            {
                IsEmpty = true;
                for (int w = 0; w < Waits; w++)
                {
                    if (To[w] < 0) continue;
                    Array.Clear(Of[w], From[w], To[w] - From[w] + 1);
                    From[w] = int.MaxValue; To[w] = -1;
                }
            }

            /// <summary>Makes a whole of what is left. Returns how much that was, and the health on average.</summary>
            public double Settle(out double health)
            {
                double all = 0;
                health = 0;
                for (int w = 0; w < Waits; w++) for (int h = From[w]; h <= To[w]; h++) { all += Of[w][h]; health += h * Of[w][h]; }
                health /= Math.Max(all, Nothing);
                if (all > 0) for (int w = 0; w < Waits; w++) for (int h = From[w]; h <= To[w]; h++) Of[w][h] /= all;
                return all;
            }
        }
    }
}
