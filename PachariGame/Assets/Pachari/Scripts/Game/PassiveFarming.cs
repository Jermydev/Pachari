using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Real-time plots that keep growing and harvesting while the player trains other skills.</summary>
    public sealed class PassiveFarming
    {
        private static readonly int[] PlotUnlockLevels = { 1, 5, 10, 20, 35, 50 };
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly EquipmentLoadout equipment;
        private readonly SkillDatabase database;
        private readonly Func<string, int> extraXpBonus;
        private readonly Func<string, int> rewardXpBonus;
        private readonly Func<string, int> extraActionSpeedBonus;
        private readonly Func<string, int> extraYieldBonus;
        private readonly List<FarmingPlotEntry> plots = new();

        public event Action Changed;
        public event Action<string, long> Harvested;
        internal event Action<FarmingCropDefinition, long, bool> HarvestCompleted;
        public int PlotCount => PlotUnlockLevels.Length;
        public bool HasPlantedPlots
        {
            get
            {
                for (int i = 0; i < plots.Count; i++)
                    if (!string.IsNullOrEmpty(plots[i].cropId)) return true;
                return false;
            }
        }
        public IReadOnlyList<FarmingCropDefinition> Crops => database?.Get("farming")?.Crops ?? Array.Empty<FarmingCropDefinition>();
        public int UnlockedPlotCount
        {
            get
            {
                int level = skills.GetLevel("farming"), count = 0;
                foreach (int unlock in PlotUnlockLevels)
                    if (level >= unlock) count++;
                return count;
            }
        }

        public PassiveFarming(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment, SkillDatabase database,
            IEnumerable<FarmingPlotEntry> restored = null, Func<string, int> extraXpBonus = null,
            Func<string, int> extraActionSpeedBonus = null, Func<string, int> extraYieldBonus = null,
            Func<string, int> rewardXpBonus = null)
        {
            this.skills = skills;
            this.inventory = inventory;
            this.equipment = equipment;
            this.database = database;
            this.extraXpBonus = extraXpBonus;
            this.rewardXpBonus = rewardXpBonus;
            this.extraActionSpeedBonus = extraActionSpeedBonus;
            this.extraYieldBonus = extraYieldBonus;
            // A damaged save could list a plot twice: the first entry wins instead of failing the load.
            var saved = new Dictionary<int, FarmingPlotEntry>();
            foreach (var entry in restored ?? Array.Empty<FarmingPlotEntry>()) saved.TryAdd(entry.index, entry);
            for (int i = 0; i < PlotCount; i++)
                plots.Add(saved.TryGetValue(i, out var entry) ? entry : new FarmingPlotEntry { index = i });
        }

        public FarmingPlotEntry GetPlot(int index) => index >= 0 && index < plots.Count ? plots[index] : default;
        public int UnlockLevelFor(int index) => index >= 0 && index < PlotCount ? PlotUnlockLevels[index] : int.MaxValue;
        public FarmingCropDefinition GetCrop(string cropId)
        {
            if (string.IsNullOrEmpty(cropId)) return null;
            // A plain loop: Tick calls this every frame, and a LINQ lambda would allocate each time.
            var crops = Crops;
            for (int i = 0; i < crops.Count; i++)
                if (crops[i] != null && crops[i].Id == cropId) return crops[i];
            return null;
        }

        public bool TryPlant(int index, string cropId, DateTime nowUtc)
        {
            if (index < 0 || index >= plots.Count || index >= UnlockedPlotCount) return false;
            if (!string.IsNullOrEmpty(plots[index].cropId)) return false;
            var crop = GetCrop(cropId);
            if (crop == null || crop.SeedItem == null || crop.ProduceItem == null || skills.GetLevel("farming") < crop.RequiredLevel)
                return false;
            if (!inventory.TryRemove(crop.SeedItem.Id, 1)) return false;
            long growthTicks = GrowthTicks(crop);
            plots[index] = new FarmingPlotEntry
            {
                index = index,
                cropId = crop.Id,
                nextHarvestUtcTicks = nowUtc.ToUniversalTime().Ticks + growthTicks,
                growthDurationTicks = growthTicks
            };
            Changed?.Invoke();
            return true;
        }

        /// <summary>One harvest's growing time with the player's gear and Mastery. A surge is never part of it.</summary>
        public long GrowthTicks(FarmingCropDefinition crop)
        {
            int speedPercent = Math.Clamp((equipment?.ActionSpeedBonusPercent("farming", database) ?? 0) +
                (extraActionSpeedBonus?.Invoke("farming") ?? 0), 0, 80);
            return TimeSpan.FromHours(Math.Max(0.1f, crop.GrowthHours * (1f - speedPercent / 100f))).Ticks;
        }

        /// <summary>
        /// A farming surge ran for this long: every planted crop grew at <paramref name="rate"/> times its
        /// normal speed meanwhile, so its harvest comes that much sooner. Nothing carries on after it.
        /// </summary>
        public void GrowDuringSurge(double seconds, double rate)
        {
            if (seconds <= 0 || rate <= 1) return;
            long extraTicks = (long)(seconds * (rate - 1) * TimeSpan.TicksPerSecond);
            for (int i = 0; i < plots.Count; i++)
            {
                var plot = plots[i];
                if (string.IsNullOrEmpty(plot.cropId) || plot.nextHarvestUtcTicks <= extraTicks) continue;
                plot.nextHarvestUtcTicks -= extraTicks;
                plots[i] = plot;
            }
        }

        /// <summary>Crops planted in a surge used to keep its speed for good: their next ones grow at the normal speed.</summary>
        internal void DropOldSurgeSpeed()
        {
            for (int i = 0; i < plots.Count; i++)
            {
                var plot = plots[i];
                var crop = GetCrop(plot.cropId);
                if (crop == null || plot.growthDurationTicks <= 0) continue;
                plot.growthDurationTicks = Math.Max(plot.growthDurationTicks, GrowthTicks(crop));
                plots[i] = plot;
            }
        }

        public bool ClearPlot(int index)
        {
            if (index < 0 || index >= plots.Count || string.IsNullOrEmpty(plots[index].cropId)) return false;
            plots[index] = new FarmingPlotEntry { index = index };
            Changed?.Invoke();
            return true;
        }

        /// <summary>Processes every elapsed harvest, including time away, without stopping the active skill.</summary>
        public void Tick(DateTime nowUtc)
        {
            long nowTicks = nowUtc.ToUniversalTime().Ticks;
            bool changed = false;
            for (int i = 0; i < plots.Count; i++)
            {
                var plot = plots[i];
                // Runs every frame: skip empty and still-growing plots before any lookup.
                if (string.IsNullOrEmpty(plot.cropId) || plot.nextHarvestUtcTicks <= 0 || nowTicks < plot.nextHarvestUtcTicks)
                    continue;
                var crop = GetCrop(plot.cropId);
                if (crop == null || crop.ProduceItem == null || crop.SeedItem == null)
                    continue;

                long durationTicks = Math.Max(TimeSpan.TicksPerMinute, plot.growthDurationTicks > 0 ? plot.growthDurationTicks : TimeSpan.FromHours(crop.GrowthHours).Ticks);
                long cycles = (nowTicks - plot.nextHarvestUtcTicks) / durationTicks + 1;
                int yieldPercent = Math.Clamp((equipment?.YieldBonusPercent("farming", database) ?? 0) +
                    (extraYieldBonus?.Invoke("farming") ?? 0), 0, 100);
                long baseProduce = Math.Max(1, crop.HarvestQuantity) * cycles;
                long produceAmount = baseProduce + baseProduce * yieldPercent / 100;
                long seedAmount = Math.Max(0, crop.SeedReturn) * cycles;
                if (!CanAddHarvest(crop.ProduceItem.Id, crop.SeedItem.Id, seedAmount))
                    continue; // Leave it ready so it automatically resumes when bank space is available.

                inventory.Add(crop.ProduceItem.Id, produceAmount);
                Harvested?.Invoke(crop.ProduceItem.Id, produceAmount);
                bool seedsReturned = seedAmount > 0 && inventory.Add(crop.SeedItem.Id, seedAmount);
                HarvestCompleted?.Invoke(crop, cycles, seedsReturned);
                int xpPercent = Math.Clamp((equipment?.SkillXpBonusPercent("farming", database) ?? 0) +
                    ((rewardXpBonus ?? extraXpBonus)?.Invoke("farming") ?? 0), 0, 100);
                long boostedXp = (long)Math.Round(crop.Xp * (double)cycles * (100 + xpPercent) / 100.0, MidpointRounding.AwayFromZero);
                skills.AddXp("farming", boostedXp);
                plot.nextHarvestUtcTicks += durationTicks * cycles;
                plots[i] = plot;
                changed = true;
            }
            if (changed) Changed?.Invoke();
        }

        private bool CanAddHarvest(string produceId, string seedId, long seedAmount)
        {
            if (string.IsNullOrEmpty(produceId) || !inventory.CanAdd(produceId)) return false;
            if (seedAmount <= 0 || seedId == produceId) return true;
            if (!inventory.CanAdd(seedId)) return false;

            int newSlots = (inventory.Count(produceId) == 0 ? 1 : 0) + (inventory.Count(seedId) == 0 ? 1 : 0);
            return inventory.UsedSlots + newSlots <= inventory.Capacity;
        }

        public IEnumerable<FarmingPlotEntry> AllPlots => plots;
    }
}
