using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One thing that a fight uses up, and how long it lasts.</summary>
    public readonly struct Supply
    {
        public const string Potions = "Potions";
        /// <summary>"Potions", "Arrows", "Bolts" or "Runes".</summary>
        public readonly string Name;
        /// <summary>Until the last one is used, on average. Infinite when this fight needs none, 0 when there is none.</summary>
        public readonly double Seconds;
        public Supply(string name, double seconds) { Name = name; Seconds = seconds; }

        /// <summary>"Potions: about 1h 23m 11s", "Potions: not needed here" or "Potions: none".</summary>
        public string Line => $"{Name}: {(Seconds <= 0 ? "none" : double.IsInfinity(Seconds) ? "not needed here" : Seconds >= Month ? "over 30 days" : "about " + Time(Seconds))}";
        private const double Month = 30 * 24 * 3600.0;

        /// <summary>To the second, as the player asked for it; from a day on in days and hours.</summary>
        public static string Time(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(1, Math.Floor(Math.Min(seconds, 1e9))));
            if (time.TotalDays >= 1) return $"{(int)time.TotalDays:N0}d {time.Hours}h";
            if (time.TotalHours >= 1) return $"{time.Hours}h {time.Minutes}m {time.Seconds}s";
            return time.TotalMinutes >= 1 ? $"{time.Minutes}m {time.Seconds}s" : $"{time.Seconds}s";
        }

        /// <summary>All of them, one below the other.</summary>
        public static string Lines(IEnumerable<Supply> supplies, string between = "\n") => string.Join(between, supplies.Select(s => s.Line));
    }

    /// <summary>
    /// Counts the supplies of a running fight down. The estimate itself goes up and down with every blow, block and potion. So what is shown runs by the clock, a little faster or
    /// slower to meet the estimate, and only jumps when something really changed: more potions, better arrows or runes, another enemy.
    /// </summary>
    public sealed class SupplyClock
    {
        /// <summary>Seconds of fight between two estimates, and the time in which a difference is made good.</summary>
        private const double Every = 1, MeetsIn = 60;
        /// <summary>Never slower or faster than this many seconds in a second.</summary>
        private const double Slowest = .5, Fastest = 1.5;
        /// <summary>A difference of more than this part, and of this many seconds, is a change and not luck. After so long without a look it is just taken new.</summary>
        private const double Jump = .2, JumpSeconds = 45, LongAgo = 5;
        /// <summary>A fight takes at most this many potions and arrows or runes between two looks.</summary>
        private const int MostUsed = 10;
        /// <summary>
        /// The estimates are a little on the careful side, because luck shares the blows out: in simulated fights this much was there to the end in nine of ten.
        /// With few potions luck counts for more than with many.
        /// </summary>
        internal const double AmmoShare = .95;
        internal static double PotionShare(double drinks) => Math.Max(.7, .97 - .4 / Math.Sqrt(Math.Max(1, drinks)));

        private object fight;
        private double at;
        private long stock;
        private List<Supply> shown = new();

        public IReadOnlyList<Supply> Shown => shown;

        /// <summary>The last answer for this fight still holds, as long as the potions and arrows are the same.</summary>
        public bool IsFresh(double now, (CombatEnemyDefinition, DungeonDefinition, string) of) => now >= at && now - at < Every && fight is ValueTuple<CombatEnemyDefinition, DungeonDefinition, string> kept && kept.Equals(of);

        /// <summary>What is shown is about this fight and from a moment ago: it can stay for a few pictures more, until a new estimate is worked out.</summary>
        public bool CanWait(double now, (CombatEnemyDefinition, DungeonDefinition, string) of) => shown.Count > 0 && now >= at && now - at <= LongAgo && Equals(of, fight);

        /// <param name="estimate">Null when it is not worked out yet: then everything stays as it is, and the next look asks again.</param>
        public IReadOnlyList<Supply> Read(double now, object of, long held, Func<List<Supply>> estimate)
        {
            double passed = now - at;
            bool isNew = !Equals(of, fight) || passed < 0 || passed > LongAgo || held > stock || held < stock - MostUsed;
            if (!isNew && passed < Every) return shown;
            var fresh = estimate();
            if (fresh == null) return shown;
            shown = isNew || fresh.Count != shown.Count ? fresh : fresh.Select((s, i) => shown[i].Name == s.Name ? new Supply(s.Name, Next(shown[i].Seconds, s.Seconds, passed)) : s).ToList();
            (fight, at, stock) = (of, now, held);
            return shown;
        }

        private static double Next(double shown, double fresh, double passed)
        {
            if (fresh <= 0 || shown <= 0 || double.IsInfinity(fresh) || double.IsInfinity(shown)) return fresh;
            double tooMuch = shown - passed - fresh;
            if (Math.Abs(tooMuch) > Math.Max(JumpSeconds, Jump * fresh)) return fresh;
            return Math.Max(1, shown - passed * Math.Clamp(1 + tooMuch / MeetsIn, Slowest, Fastest));
        }

        /// <summary>
        /// How long potions last that are drunk one kind after the other, while the health they give back is lost again. The fight has parts, each with another loss and as long as
        /// its arrows last; the last one goes on for good.
        /// </summary>
        /// <param name="spare">The health that can be lost before the first potion is drunk.</param>
        internal static double SecondsOf(IReadOnlyList<(ItemDefinition potion, double drinks, double heals)> potions, double spare, int parts, Func<int, ItemDefinition, (double loss, double lasts)> of)
        {
            double seconds = 0, share = PotionShare(potions.Sum(p => p.drinks));
            int next = 0;
            double left = potions[0].drinks;
            for (int part = 0; part < parts; part++)
            {
                double used = 0; // the part of this part that is over, from 0 to 1
                while (true)
                {
                    var (loss, whole) = of(part, potions[next].potion);
                    double until = double.IsInfinity(whole) ? whole : whole * (1 - used), heals = potions[next].heals;
                    double lasts = loss <= 0 ? double.PositiveInfinity : (spare + left * heals) / loss;
                    if (lasts >= until)
                    {
                        if (double.IsInfinity(until)) return until;
                        double lost = Math.Max(0, until * loss), bySpare = Math.Min(spare, lost);
                        (seconds, spare, left) = (seconds + until, spare - bySpare, left - (lost - bySpare) / heals);
                        break;
                    }
                    (seconds, spare) = (seconds + lasts, 0);
                    if (!double.IsInfinity(whole)) used += lasts / whole;
                    if (++next >= potions.Count) return seconds * share;
                    left = potions[next].drinks;
                }
            }
            return double.PositiveInfinity;
        }
    }
}
