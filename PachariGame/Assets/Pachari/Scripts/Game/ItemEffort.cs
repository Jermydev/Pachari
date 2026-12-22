using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// How long it takes to get an item by working for it: gathering it, or crafting it from what it needs.
    /// Counted with the plain action times, without gear. Daily bounties use it to size crafting jobs, and the
    /// raids to size what each player brings.
    /// </summary>
    public sealed class ItemEffort
    {
        private readonly SkillDatabase database;
        private Dictionary<string, SkillAction> makers;

        public ItemEffort(SkillDatabase database) { this.database = database; }

        /// <summary>Seconds for one craft: the bench time plus the time to get everything it uses up.</summary>
        public double CraftSeconds(SkillAction action, int depth = 0)
        {
            double seconds = action.Duration;
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null) seconds += ingredient.quantity * SecondsPerUnit(ingredient, depth);
            return seconds;
        }

        /// <summary>Seconds to get one of an item, from nothing.</summary>
        public double SecondsFor(string itemId, int depth = 0)
        {
            var item = database?.FindItem(itemId);
            return item == null ? 10 : SecondsPerUnit(new RecipeIngredient(item, 1), depth);
        }

        private double SecondsPerUnit(RecipeIngredient ingredient, int depth)
        {
            if (ingredient.fishTier > 0) return AverageSeconds("fishing");
            if (database == null) return 10;
            if (makers == null)
            {
                // The quickest way to get each item: what is gathered, or made from other things.
                makers = new Dictionary<string, SkillAction>();
                foreach (var action in database.Skills.SelectMany(s => s.Actions))
                {
                    if (action == null) continue;
                    var made = action.Item != null ? new[] { action.Item } : Array.Empty<ItemDefinition>();
                    foreach (var item in made.Concat(action.ChanceDrops.Where(d => d.item != null).Select(d => d.item)))
                        if (!makers.TryGetValue(item.Id, out var old) || action.Duration < old.Duration) makers[item.Id] = action;
                }
            }
            // Sand lies four steps below a potion (bottle, glass, sand), so the buckets are known at any depth.
            if (makers.TryGetValue(ingredient.item.Id, out var bucket) && bucket.IsSupply) return bucket.Duration / (double)Math.Max(1, bucket.Quantity);
            if (depth >= 3 || !makers.TryGetValue(ingredient.item.Id, out var maker)) return 10;
            if (maker.Item != ingredient.item)
            {
                var drop = maker.ChanceDrops.First(d => d.item == ingredient.item);
                return maker.Duration / Math.Max(0.01, drop.chancePercent / 100.0 * (drop.Minimum + drop.Maximum) / 2.0);
            }
            return CraftSeconds(maker, depth + 1) / Math.Max(1, maker.Quantity); // a batch makes several
        }

        private double AverageSeconds(string skillId)
        {
            var actions = database?.Get(skillId)?.Actions.Where(a => a != null).ToList();
            return actions != null && actions.Count > 0 ? actions.Average(a => (double)a.Duration) : 3.0;
        }
    }
}
