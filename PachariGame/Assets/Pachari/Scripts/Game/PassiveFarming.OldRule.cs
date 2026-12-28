using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The rule until save version 34: a ripe crop went into the bank by itself, its seed came back, and the plot planted itself again. A save from then is
    /// paid by that rule once, up to the moment it is opened for the first time, with the crops, the XP and the growing times of then. What grows at that
    /// moment goes on growing and waits for the player like any other crop.
    /// </summary>
    public sealed partial class PassiveFarming
    {
        /// <summary>The most growing time the old rule pays at once.</summary>
        internal const int OldMostDays = 30;

        // What a harvest gave then, and how long it grew.
        private static readonly Dictionary<string, (float hours, int xp, int quantity)> Then = new(StringComparer.Ordinal)
        {
            ["wheat"] = (.5f, 50, 5), ["potato"] = (1, 150, 5), ["carrot"] = (1.5f, 420, 5), ["cabbage"] = (2, 1130, 5), ["corn"] = (3, 4860, 6), ["pumpkin"] = (4, 18500, 8),
            ["silverbeet"] = (6, 92000, 8), ["emberroot"] = (8, 408000, 8), ["frostmelon"] = (10, 1700000, 10), ["duskberry"] = (12, 6750000, 10), ["dawnfruit"] = (16, 16400000, 12),
        };

        /// <summary>This profile comes from a save with the old rule and has not been paid by it yet. Saved, so that a save that goes through twice is paid once.</summary>
        internal bool OldRule { get; set; }
        /// <summary>Takes what has no room in the bank and brings it as soon as there is some; set by the session.</summary>
        internal Action<string, long> KeepForLater { get; set; }

        /// <summary>Pays everything that was due by the old rule up to this time, and goes on with that rule: for the part of the time away in which a meal worked.</summary>
        internal void PayOldRule(DateTime untilUtc)
        {
            if (!OldRule) return;
            for (int i = 0; i < plots.Count; i++) while (BringInOld(i, untilUtc.ToUniversalTime().Ticks)) { } // more than once when another crop was planted and was ripe as well
        }

        private void EndOldRule(long nowTicks)
        {
            PayOldRule(new DateTime(nowTicks, DateTimeKind.Utc));
            OldRule = false;
            for (int i = 0; i < plots.Count; i++)
            {
                var plot = plots[i];
                if (GetCrop(plot.cropId) is { SeedItem: not null } crop) Bring(crop.SeedItem.Id, 1); // the seed in the ground: it would have come back
                plots[i] = new FarmingPlotEntry { index = plot.index, cropId = plot.cropId, nextHarvestUtcTicks = plot.nextHarvestUtcTicks, growthDurationTicks = plot.growthDurationTicks };
            }
            Changed?.Invoke();
        }

        private void Bring(string itemId, long count)
        {
            if (!inventory.CanAdd(itemId) && KeepForLater != null) KeepForLater(itemId, count);
            else inventory.Add(itemId, count);
        }

        private bool BringInOld(int i, long nowTicks)
        {
            var plot = plots[i];
            if (string.IsNullOrEmpty(plot.cropId) || plot.nextHarvestUtcTicks <= 0 || nowTicks < plot.nextHarvestUtcTicks) return false;
            var crop = GetCrop(plot.cropId);
            if (crop?.ProduceItem == null || crop.SeedItem == null || !Then.TryGetValue(crop.Id, out var then)) return false;
            // What was ripe first grew at the speed of the day it was planted. Every round after it was a new planting.
            long durationTicks = Math.Max(TimeSpan.TicksPerMinute, GrowthTicks(then.hours));
            long due = (nowTicks - plot.nextHarvestUtcTicks) / durationTicks + 1;
            long rounds = Math.Min(due, Math.Max(1, OldMostDays * TimeSpan.TicksPerDay / durationTicks));
            // The player had asked for another crop after the harvest. It needed a seed, and room for the old one.
            var next = GetCrop(plot.nextCropId);
            bool changes = next?.SeedItem != null && Then.ContainsKey(next.Id) && inventory.Count(next.SeedItem.Id) > 0 && HadRoomToChange(crop, next);
            if (changes) rounds = Math.Min(rounds, 1 + (plot.noReplant ? 0 : Math.Max(0, plot.nextAskedUtcTicks - plot.nextHarvestUtcTicks) / durationTicks));
            else if (plot.noReplant) rounds = 1;
            if (changes) inventory.TryRemove(next.SeedItem.Id, 1); // first, it may free the slot for the rest
            Pay(crop, rounds, then.quantity, then.xp, then.hours, KeepForLater);
            if (changes || plot.noReplant) Bring(crop.SeedItem.Id, 1);
            if (changes)
            {
                long growth = GrowthTicks(Then[next.Id].hours);
                plots[i] = new FarmingPlotEntry { index = plot.index, cropId = next.Id, noReplant = plot.noReplant, growthDurationTicks = growth, nextHarvestUtcTicks = Math.Max(plot.nextHarvestUtcTicks, plot.nextAskedUtcTicks) + growth };
            }
            else if (plot.noReplant) plots[i] = new FarmingPlotEntry { index = plot.index };
            else
            {
                plot.nextHarvestUtcTicks += durationTicks * due;
                plot.growthDurationTicks = durationTicks;
                plots[i] = plot;
            }
            return true;
        }

        private bool HadRoomToChange(FarmingCropDefinition crop, FarmingCropDefinition next)
        {
            int needed = (inventory.NeedsNewSlot(crop.ProduceItem.Id) ? 1 : 0) + (inventory.NeedsNewSlot(crop.SeedItem.Id) ? 1 : 0);
            int freed = inventory.Count(next.SeedItem.Id) == 1 ? 1 : 0; // the last seed of the new crop leaves its slot to them
            return needed == 0 || inventory.UsedSlots - freed + needed <= inventory.Capacity;
        }
    }
}
