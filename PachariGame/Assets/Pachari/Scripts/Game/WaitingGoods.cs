using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What the player owns already but the full bank has no slot for: finds, rewards and loot. It comes by itself once a slot is free.</summary>
    public static class WaitingGoods
    {
        private const int Named = 3;

        public static List<(ItemDefinition item, long count)> Of(GameSession session, SkillDatabase database)
        {
            if (session == null || database == null) return new List<(ItemDefinition, long)>();
            return session.Trade.Waiting.Select(w => (item: database.FindItem(w.Key), count: w.Value))
                .Concat(session.Combat.PendingLoot.Select(l => (l.item, count: (long)l.quantity)))
                .Where(w => w.item != null && w.count > 0).GroupBy(w => w.item).Select(g => (g.Key, g.Sum(w => w.count)))
                .OrderByDescending(w => w.Item1.GearRarity).ThenByDescending(w => w.Item1.BaseValue).ToList();
        }

        /// <summary>"Waiting for a free bank slot: 2 × Duskwyrm Shard"; empty when nothing waits.</summary>
        /// <param name="only">Speaks of these items alone.</param>
        public static string Text(GameSession session, SkillDatabase database, Func<ItemDefinition, bool> only = null)
        {
            var goods = Of(session, database).Where(g => only == null || only(g.item)).ToList();
            if (goods.Count == 0) return "";
            string names = string.Join(", ", goods.Take(Named).Select(g => g.count > 1 ? $"{g.count:N0} × {g.item.DisplayName}" : g.item.DisplayName));
            return $"Waiting for a free bank slot: {names}" + (goods.Count > Named ? $" and {goods.Count - Named} more" : "");
        }
    }
}
