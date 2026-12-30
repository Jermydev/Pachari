using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// How far away a fall is, worked out from runs without one. Each run has a worst moment and something left there (<see cref="RunStart.Reserve"/>). How much the worst runs
    /// differ from each other says how often one must come that has nothing left. So a fall that comes once in ten thousand runs is found with a few hundred.
    /// </summary>
    internal static class NearFalls
    {
        /// <summary>Of a hundred runs the worst five say how it goes on below them, and of many the worst forty.</summary>
        private const double WorstShare = .05;
        private const int Most = 40, Fewest = 5;

        /// <summary>The distance in steps of a normal spread: with 3 one of 740 runs is lost, with 4 one of 32,000. Endless when even the worst runs all have the same left.</summary>
        /// <param name="runs">What was left in each run, and how many real ones it stands for.</param>
        public static double Distance(IReadOnlyCollection<(double left, double weight)> runs)
        {
            var worst = runs.OrderBy(r => r.left).Take(Math.Clamp((int)(runs.Count * WorstShare), Fewest + 1, Most)).Where(r => !double.IsInfinity(r.left)).ToList();
            if (worst.Count < Fewest) return worst.Count == 0 || worst[0].left >= 1 ? double.PositiveInfinity : 0; // too few to say more: one whole blow has to be left
            // A straight line through them: what is left against the steps from the middle, each in the middle of its own share.
            double before = 0;
            var steps = worst.Select(r => -DistanceOf(((before += r.weight) - r.weight / 2) / runs.Count)).ToList();
            double left = worst.Average(r => r.left), step = steps.Average();
            double slope = worst.Zip(steps, (r, s) => (r.left - left) * (s - step)).Sum() / steps.Sum(s => (s - step) * (s - step));
            return slope > 1e-6 ? left / slope - step : left > 0 ? double.PositiveInfinity : 0;
        }

        /// <summary>How many steps away something is that comes with this chance (below one half): the upper tail of the normal spread, Hastings' formula.</summary>
        public static double DistanceOf(double chance)
        {
            double t = Math.Sqrt(-2 * Math.Log(Math.Min(.5, chance)));
            return t - (2.515517 + t * (.802853 + t * .010328)) / (1 + t * (1.432788 + t * (.189269 + t * .001308)));
        }
    }
}
