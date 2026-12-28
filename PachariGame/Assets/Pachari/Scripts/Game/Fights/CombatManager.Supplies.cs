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
        /// <summary>"Potions", "Arrows" or "Bolts".</summary>
        public readonly string Name;
        /// <summary>Until the last one is used, on average. Infinite when it never runs out in this fight, 0 when there is none.</summary>
        public readonly double Seconds;
        public Supply(string name, double seconds) { Name = name; Seconds = seconds; }
        public bool IsThere => Seconds > 0;
        public bool LastsForGood => double.IsInfinity(Seconds);
    }

    /// <summary>
    /// How long the things last that a fight uses up: the health potions, and an archer's arrows. The list of enemies, the dungeon cards, the tower, the raid page and the
    /// fight itself all ask here. Another supply is one more line in <see cref="SuppliesIn"/>.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>What the fight against this enemy, or run after run of this dungeon, uses up with what is there now.</summary>
        public List<Supply> SuppliesFor(CombatEnemyDefinition enemy, DungeonDefinition dungeon, string styleId)
        {
            string style = ValidStyle(styleId);
            if (enemy == null && dungeon == null) return new List<Supply>();
            return dungeon == null ? InArea(enemy, style, () => SuppliesIn((style, enemy, null), PlayerMaximumHealth))
                : As(BossOf(dungeon), style, () => SuppliesIn((style, null, dungeon), PlayerMaximumHealth));
        }

        private List<Supply> SuppliesIn((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight, int health)
        {
            var supplies = new List<Supply> { new("Potions", SecondsOfPotions(fight, health)) };
            if (fight.style == "ranged" && !OldArrowRule) supplies.Add(new Supply(HoldsCrossbow ? "Bolts" : "Arrows", SecondsOfArrows(fight)));
            return supplies;
        }

        private double SecondsOfArrows((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight)
        {
            double seconds = 0;
            foreach (var (kind, count) in ArrowsInOrder())
            {
                var of = WithArrows(kind, () => LossOf(null, fight));
                if (of.shots <= 0) return double.PositiveInfinity;
                seconds += count * (double)Shots / of.shots * of.time;
            }
            return seconds;
        }

        // One kind of arrows after the other, because a stronger one costs less health, and in each of them one kind of potion after the other.
        private double SecondsOfPotions((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight, int health)
        {
            var potions = PotionsInOrder();
            if (potions.Count == 0) return 0;
            double seconds = 0, saved = 1 - PotionSavePercent(fight.style) / 100.0;
            double spare = Math.Max(0, health - DrinksAbout); // before the first one is drunk
            int next = 0;
            double left = potions[0].count;
            var phases = fight.style == "ranged" ? ArrowsInOrder().Select(a => ((ItemDefinition)a.ammo, (double)a.count)).ToList() : new List<(ItemDefinition kind, double count)>();
            phases.Add((null, double.PositiveInfinity));
            foreach (var (kind, count) in phases)
            {
                double until = double.PositiveInfinity;
                while (true)
                {
                    var potion = potions[next].potion;
                    var of = WithArrows(kind, () => LossOf(potion, fight));
                    if (double.IsInfinity(until) && !double.IsInfinity(count)) until = count * Shots / of.shots * of.time;
                    double lossPerSecond = of.lost / of.time;
                    if (lossPerSecond <= 0)
                    {
                        if (double.IsInfinity(until)) return double.PositiveInfinity;
                        seconds += until;
                        break;
                    }
                    double heals = Math.Min(PotionHealing(potion), PlayerMaximumHealth - DrinksAbout) / saved;
                    double lasts = (spare + left * heals) / lossPerSecond;
                    if (lasts > until)
                    {
                        // The arrows of this kind are gone first.
                        double lost = until * lossPerSecond, bySpare = Math.Min(spare, lost);
                        spare -= bySpare;
                        left -= (lost - bySpare) / heals;
                        seconds += until;
                        break;
                    }
                    (seconds, until, spare) = (seconds + lasts, until - lasts, 0);
                    if (++next >= potions.Count) return seconds;
                    left = potions[next].count;
                }
            }
            return seconds;
        }

        // The health at which the next potion is drunk.
        private int DrinksAbout => Math.Max(AutoPotionHealth, SafeFromOneBlow);
    }
}
