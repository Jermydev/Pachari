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
        /// <summary>The health at the beginning, for <see cref="SoonFrom"/>; 0 for full health.</summary>
        public int Begins;
        /// <summary>For <see cref="SoonFrom"/>: how far it looks, in seconds; 0 for the first fights only.</summary>
        public double Within;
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

        public bool Equals(FallRisk other) => ReferenceEquals(Fights, other.Fights) && Begins == other.Begins && Within == other.Within && Numbers.Equals(other.Numbers);
        public override bool Equals(object other) => other is FallRisk risk && Equals(risk);
        public override int GetHashCode() => HashCode.Combine(Numbers, Begins, Within);
        private (int, int, int, int, int, int, int, double, double, double, double, bool, double, double) Numbers =>
            (Health, DrinkAt, Heal, Recovery, Blow, BlowWhenLow, Barrier, Avoid, Interval, Rest, HitSeconds, DodgesHasten, StrikesBack, Heavy); // when a heavy blow comes hangs on the interval

        // Health point by point for every player there is, the wait for a potion in quarters of a second: fine enough, and quick.
        private const int Steps = 600, Quarters = 4, Waits = (int)CombatManager.PotionCooldownSeconds * Quarters + 1;
        /// <summary>So many enemies are looked at, or as many as land this many blows.</summary>
        public const int MostFights = 150;
        private const int MostBlows = 600;
        // Without potions there is only the luck, and the health can go up and down for an hour before it is at its end. So that is looked at for hours. It
        // is quick all the same: nobody waits for a potion.
        private const int MostBareFights = 1500, MostBareBlows = 4500;
        private const double BareSeconds = 3 * 3600;
        // A dodge brings the next hit a quarter of the wait closer, a hit back a whole one: so many quarters are told apart in one fight.
        private const int DodgeQuarters = 1, HitQuarters = 4, MostSooner = 14;
        private const double Nothing = 1e-9, Moment = 1e-6;
        // From one round of fights to the next the health may change by this part of the whole and still count as steady.
        private const double Steady = 1e-3;
        private const int Round = 25;
        // So many fights in a row, at most, of which each can be the longest.
        private const int InARow = 30;
        // In half of the longest look it has to fall by this part of the whole to count as running down.
        private const double Slope = .015;

        // After the last one it goes on from the middle: only once does a fight begin with special attacks that are not charged.
        private FightShape FightAt(int number) => Fights[number < Fights.Count ? number : Fights.Count / 2 + (number - Fights.Count) % (Fights.Count - Fights.Count / 2)];

        private int BlowsIn(FightShape fight) => Math.Max(0, (int)Math.Ceiling((fight.Seconds - Moment) / Interval) - 1);

        /// <summary>
        /// The falls to expect in an hour of this fight; 0 when the player can not fall. One in the time until the first fall is to
        /// be expected: some fights are won for a while, and only the health that runs down with them is the end.
        /// </summary>
        public double PerHour()
        {
            if (Blow <= 0 || Health <= 0 || Interval <= 0 || Fights == null || Fights.Count == 0) return 0;
            int unit = Math.Max(1, (Health + Steps - 1) / Steps), full = Health / unit;
            using var look = new Look(this, unit, full);
            // alive: the chance to get this far. time: the seconds until the fall, as far as looked. falls: those of the last round.
            double alive = 1, seconds = 0, time = 0, before = -1, falls = 0, atOnce = 0;
            var means = new List<double>(); // the health on average after each fight
            int blows = 0, number = 0;
            bool steady = false;
            bool bare = Heal <= 0;
            int mostFights = bare ? MostBareFights : MostFights, mostBlows = bare ? MostBareBlows : MostBlows;
            for (; !steady && number < mostFights && blows < mostBlows && !(bare && seconds > BareSeconds); number++)
            {
                var fight = FightAt(number);
                blows += Math.Max(1, BlowsIn(fight));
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

        /// <summary>The chance to fall within so many seconds, but at least within the first fights, for a player who <see cref="Begins"/> hurt.</summary>
        public double SoonFrom()
        {
            if (Blow <= 0 || Health <= 0 || Interval <= 0 || Fights == null || Fights.Count == 0) return 0;
            int unit = Math.Max(1, (Health + Steps - 1) / Steps), blows = 0;
            using var look = new Look(this, unit, Health / unit);
            double alive = 1, seconds = 0;
            for (int number = 0; alive > .001 && (number < Round || seconds < Within && blows < MostBareBlows); number++)
            {
                var fight = FightAt(number);
                alive *= 1 - look.Fight(fight, out _);
                seconds += fight.Seconds + Rest;
                blows += Math.Max(1, BlowsIn(fight));
            }
            return 1 - alive;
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
        private sealed class Look : IDisposable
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
                for (int d = 0; d < kinds; d++) (now[d], next[d]) = (Chances.Take(), Chances.Take());
                (start, end) = (Chances.Take(), Chances.Take());
                if (kit.Begins > 0) { start.Add(0, Math.Clamp(kit.Begins / unit, 1, full), 1); return; }
                // Not just from full health: who comes in with a scratch, or drank a moment later, meets the same enemies in another moment. A mage who
                // blocks nothing would else be judged by one lucky round.
                int scratches = Math.Clamp(kit.Blow / unit, 1, Math.Max(1, full / 3));
                for (int i = 0; i < scratches; i++) start.Add(0, full - i, 1.0 / scratches);
            }

            /// <summary>The tables go back, and the next look takes them again.</summary>
            public void Dispose()
            {
                if (now == null) return;
                foreach (var table in now) table.GiveBack();
                foreach (var table in next) table.GiveBack();
                start.GiveBack();
                end.GiveBack();
                now = next = null;
            }

            /// <summary>
            /// The fights with this enemy that are unlike the others come seldom, and then perhaps to somebody who is nearly beaten. And how hard the hits land is luck, so the
            /// longest fights can also come one after the other: the chance to fall in one of the next ones, whichever kind each of them is, when that has settled.
            /// </summary>
            public double EveryKind(IReadOnlyList<FightShape> fights)
            {
                var kinds = new Dictionary<(int, int, int), (FightShape fight, int count)>();
                foreach (var fight in fights)
                {
                    int guarded = 0;
                    for (int i = 0; i < fight.Guarded.Length; i++) if (fight.Guarded[i]) guarded = guarded * 31 + i + 1;
                    var key = (kit.BlowsIn(fight), fight.Heals.Length > 0 ? 1 + (int)fight.Heals[0].at : 0, guarded);
                    kinds[key] = kinds.TryGetValue(key, out var had) ? (had.fight, had.count + 1) : (fight, 1);
                }
                Chances standing = Chances.Take(), after = Chances.Take();
                standing.CopyFrom(start);
                double falls = 0, before = -1;
                for (int i = 0; i < (kinds.Count > 1 ? InARow : 1) && Math.Abs(falls - before) > .02 * falls; i++)
                {
                    (before, falls) = (i < 4 ? -1 : falls, 0);
                    after.Clear();
                    foreach (var (fight, count) in kinds.Values)
                    {
                        start.Clear();
                        start.CopyFrom(standing);
                        double part = count / (double)fights.Count, fell = Fight(fight, out _);
                        falls += fell * part;
                        after.AddAll(start, part * (1 - fell));
                    }
                    after.Settle(out _);
                    (standing, after) = (after, standing);
                }
                standing.GiveBack();
                after.GiveBack();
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
                double fell = 0, hits = guarded ? 0 : 1 - kit.Avoid;
                bool beaten = goesOn == null;
                for (int w = 0; w < Waits; w++)
                {
                    var row = all.Of[w];
                    int most = all.To[w];
                    for (int h = all.From[w]; h <= most; h++)
                    {
                        if (row[h] < Nothing) continue;
                        // What happens to this much health happens to a little more as well: they go on together.
                        var way = new Way { Health = h, Same = most - h, Ready = from + w / (double)Quarters };
                        double at = from;
                        foreach (var (when, given) in heals)
                        {
                            double moment = when - sooner;
                            if (moment <= from - Moment || moment > until + Moment) continue;
                            Drink(ref way, at, moment, warned, raised);
                            way.Gain(given / unit, full);
                            at = moment;
                        }
                        Drink(ref way, at, until, warned, raised);
                        if (beaten)
                        {
                            way.Gain(kit.Recovery / unit, full);
                            if (way.Ready <= until + Moment && heal > 0 && way.IsAtMost(Math.Min(drinkAt, full - 1))) { way.Gain(heal, full); way.Ready = until + CombatManager.PotionCooldownSeconds; }
                        }
                        int last = h + way.Same, gains = way.Health - h;
                        var (least, more) = Split(way.Ready - until - (beaten ? kit.Rest : 0));
                        if (beaten) end.Move(row, h, last, gains, least, more, 1);
                        else foreach (var (part, held, avoided) in goesOn) if (part > 0) fell += Blow(row, h, last, gains, least, more, part, hits, hard, low, held, guarded ? held : avoided);
                        h = last;
                    }
                }
                return fell;
            }

            // The blow for a stretch of health that gained as much and waits as long for the next potion.
            private double Blow(double[] row, int from, int most, int gains, int least, double more, double part, double hits, int hard, int low, Chances held, Chances avoided)
            {
                double fell = 0;
                if (hits < 1) avoided.Move(row, from, most, gains, least, more, part * (1 - hits));
                if (hits <= 0) return 0;
                for (int half = 0; half < 2; half++)
                {
                    // Some gear makes a blow weaker for who is nearly beaten.
                    int first = half == 0 ? from : Math.Max(from, third - gains), last = half == 0 ? Math.Min(most, third - gains - 1) : most, takes = half == 0 ? low : hard;
                    int stands = Math.Max(first, takes - gains + 1);
                    for (int h = first; h < stands && h <= last; h++) fell += row[h] * hits * part;
                    held.Move(row, stands, last, gains - takes, least, more, part * hits);
                }
                return fell;
            }

            /// <summary>What becomes of an amount of health until the next blow, and how many points more it could be with the same drinks.</summary>
            private struct Way
            {
                public int Health, Same;
                public double Ready;

                public bool IsAtMost(int limit)
                {
                    if (Health > limit) return false;
                    Same = Math.Min(Same, limit - Health);
                    return true;
                }

                public void Gain(int health, int full)
                {
                    Health += health;
                    if (Health + Same <= full) return;
                    // It does not go above full: up to there they stay together, and who is there already goes alone.
                    Same = Math.Max(0, full - Health);
                    Health = Math.Min(full, Health);
                }
            }

            // Drinks whenever the wait is over and the health is low enough: from the warning on also when it is too low for the blow that comes.
            private void Drink(ref Way way, double from, double until, double warned, int raised)
            {
                while (heal > 0 && way.IsAtMost(Math.Min(raised, full - 1)))
                {
                    double at = Math.Max(way.Ready, way.IsAtMost(drinkAt) ? from : Math.Max(from, warned));
                    if (at >= until - Moment) return;
                    way.Gain(heal, full);
                    way.Ready = at + CombatManager.PotionCooldownSeconds;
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
        }

        /// <summary>The chance of every amount of health, by the wait for the next potion. Knows where they lie, because most of it is empty.</summary>
        private sealed class Chances
        {
            public readonly double[][] Of = new double[Waits][];
            public readonly int[] From = new int[Waits], To = new int[Waits];
            public bool IsEmpty { get; private set; } = true;

            private Chances()
            {
                for (int w = 0; w < Waits; w++) { Of[w] = new double[Steps + 1]; From[w] = int.MaxValue; To[w] = -1; }
            }

            // One look needs up to 33 of these tables, together two megabytes. Made anew for each one, clearing up after them took longer than the counting.
            [ThreadStatic] private static Stack<Chances> spare;

            /// <summary>An empty table, one that was used before if there is one.</summary>
            public static Chances Take() => spare != null && spare.Count > 0 ? spare.Pop() : new Chances();

            public void GiveBack()
            {
                Clear();
                (spare ??= new Stack<Chances>()).Push(this);
            }

            public void Add(int wait, int health, double chance)
            {
                if (chance <= 0) return;
                IsEmpty = false;
                Of[wait][health] += chance;
                if (health < From[wait]) From[wait] = health;
                if (health > To[wait]) To[wait] = health;
            }

            /// <summary>Takes a whole stretch over, with so much more health, into this wait or partly into the next one.</summary>
            public void Move(double[] from, int first, int last, int gains, int wait, double more, double part)
            {
                if (first > last || part <= 0) return;
                IsEmpty = false;
                var row = Of[wait];
                Reach(wait, first + gains, last + gains);
                if (more <= 0) { for (int h = first; h <= last; h++) row[h + gains] += from[h] * part; return; }
                var later = Of[wait + 1];
                Reach(wait + 1, first + gains, last + gains);
                double now = part * (1 - more), then = part * more;
                for (int h = first; h <= last; h++)
                {
                    double chance = from[h];
                    row[h + gains] += chance * now;
                    later[h + gains] += chance * then;
                }
            }

            private void Reach(int wait, int least, int most)
            {
                if (least < From[wait]) From[wait] = least;
                if (most > To[wait]) To[wait] = most;
            }

            public void AddAll(Chances other, double part)
            {
                if (part <= 0 || other.IsEmpty) return;
                IsEmpty = false;
                for (int w = 0; w < Waits; w++)
                {
                    if (other.To[w] < 0) continue;
                    Reach(w, other.From[w], other.To[w]);
                    double[] row = Of[w], more = other.Of[w];
                    for (int h = other.From[w]; h <= other.To[w]; h++) row[h] += more[h] * part;
                }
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
