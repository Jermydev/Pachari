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

        /// <summary>The luck of a harvest from the shop's upgrades and gear (two harvests, twice the XP); set by the session.</summary>
        public Func<ActionLuck> Luck { get; set; }
        /// <summary>Dice for double harvests. Tests can swap in a seeded one.</summary>
        public System.Random Random { get; set; } = new();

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
                growthDurationTicks = growthTicks,
                noReplant = plots[index].noReplant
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

        /// <summary>Whether the plot plants its crop again by itself after a harvest, while there are seeds. On unless switched off.</summary>
        public bool ReplantOn(int index) => index >= 0 && index < plots.Count && !plots[index].noReplant;

        public void SetReplant(int index, bool on)
        {
            if (index < 0 || index >= plots.Count || plots[index].noReplant == !on) return;
            var plot = plots[index];
            plot.noReplant = !on;
            plots[index] = plot;
            Changed?.Invoke();
        }

        /// <summary>
        /// Where the crop chooser starts: the crop of the highest level the player
        /// has seeds for, or the first one when there are no seeds at all.
        /// </summary>
        public static int BestCropIndex(IReadOnlyList<FarmingCropDefinition> crops, Func<FarmingCropDefinition, long> seedsOf)
        {
            int best = 0, bestLevel = -1;
            for (int i = 0; i < crops.Count; i++)
                if (crops[i].RequiredLevel > bestLevel && seedsOf(crops[i]) > 0) { best = i; bestLevel = crops[i].RequiredLevel; }
            return best;
        }

        /// <summary>The crop worth the most XP the player can grow now: the one of the highest level open to them.</summary>
        public FarmingCropDefinition BestCropFor(int level)
        {
            FarmingCropDefinition best = null;
            foreach (var crop in Crops)
                if (crop?.SeedItem != null && crop.ProduceItem != null && crop.RequiredLevel <= level && (best == null || crop.RequiredLevel > best.RequiredLevel))
                    best = crop;
            return best;
        }

        /// <summary>How many open plots are empty.</summary>
        public int FreePlotCount
        {
            get
            {
                int free = 0, open = UnlockedPlotCount;
                for (int i = 0; i < open && i < plots.Count; i++)
                    if (string.IsNullOrEmpty(plots[i].cropId)) free++;
                return free;
            }
        }

        /// <summary>
        /// Plants every empty open plot with the crop <paramref name="cropFor"/> names for it. When the seeds run out the
        /// rest stay empty; <see cref="PlantAllResult.ShortOf"/> says which seeds were missing.
        /// </summary>
        public PlantAllResult PlantAll(Func<int, string> cropFor, DateTime nowUtc)
        {
            var result = new PlantAllResult();
            int open = UnlockedPlotCount;
            for (int i = 0; i < open && i < plots.Count; i++)
            {
                if (!string.IsNullOrEmpty(plots[i].cropId)) continue;
                result.Free++;
                string cropId = cropFor?.Invoke(i);
                if (string.IsNullOrEmpty(cropId)) continue;
                if (TryPlant(i, cropId, nowUtc)) result.Planted++;
                else result.ShortOf ??= GetCrop(cropId)?.SeedItem?.DisplayName;
            }
            return result;
        }

        /// <summary>How many packs of seeds cover <paramref name="wanted"/> seeds when <paramref name="owned"/> are already in the bank. At least one pack.</summary>
        public static int PacksToCover(long wanted, long owned, int perPack)
        {
            int size = Math.Max(1, perPack);
            long missing = wanted - owned;
            long packs = missing <= 0 ? 1 : (missing + size - 1) / size;
            return (int)Math.Clamp(packs, 1, 99);
        }

        /// <summary>The look of a growing crop: 0 is a sprout, 1 half grown, 2 nearly ripe. Drawn from the one icon, only smaller.</summary>
        public static int GrowthStage(float progress) => progress < 1f / 3f ? 0 : progress < 2f / 3f ? 1 : 2;

        public bool ClearPlot(int index)
        {
            if (index < 0 || index >= plots.Count || string.IsNullOrEmpty(plots[index].cropId)) return false;
            plots[index] = new FarmingPlotEntry { index = index, noReplant = plots[index].noReplant };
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
                long due = (nowTicks - plot.nextHarvestUtcTicks) / durationTicks + 1;
                long cycles = due;
                long seedsUsed = 0;
                bool keepGrowing = true;
                long seedReturn = Math.Max(0, crop.SeedReturn);
                if (plot.noReplant)
                {
                    // The switch is off: this harvest is the last one and the plot is left empty.
                    cycles = 1;
                    keepGrowing = false;
                }
                else if (seedReturn == 0)
                {
                    // No seed comes back, so each new round needs one from the bank.
                    long have = inventory.Count(crop.SeedItem.Id);
                    cycles = Math.Min(due, 1 + have);
                    seedsUsed = Math.Min(cycles, have);
                    keepGrowing = seedsUsed == cycles;
                }
                else seedsUsed = cycles; // the seed that comes back is planted again
                int yieldPercent = Math.Clamp((equipment?.YieldBonusPercent("farming", database) ?? 0) +
                    (extraYieldBonus?.Invoke("farming") ?? 0), 0, 100);
                long baseProduce = Math.Max(1, crop.HarvestQuantity) * cycles;
                // Small bonuses on small harvests: the hundredths are kept for the next one, so live play gives as much as time away.
                yieldLeftover.TryGetValue(crop.Id, out long leftover);
                long hundredths = baseProduce * yieldPercent + leftover;
                long produceAmount = baseProduce + hundredths / 100;
                var luck = Luck?.Invoke() ?? default;
                long paidRounds = cycles; // how many rounds of XP these harvests give
                for (long n = 0; n < cycles && luck.DoublePercent + luck.AgainPercent + luck.InsightPercent > 0; n++)
                {
                    if (luck.DoublePercent > 0 && Random.Next(100) < luck.DoublePercent) produceAmount += Math.Max(1, crop.HarvestQuantity);
                    if (luck.AgainPercent > 0 && Random.Next(100) < luck.AgainPercent) { produceAmount += Math.Max(1, crop.HarvestQuantity); paidRounds++; }
                    if (luck.InsightPercent > 0 && Random.Next(100) < luck.InsightPercent) paidRounds++;
                }
                long seedAmount = seedReturn * cycles;
                if (!CanAddHarvest(crop.ProduceItem.Id, crop.SeedItem.Id, seedAmount - seedsUsed))
                    continue; // Leave it ready so it automatically resumes when bank space is available.

                yieldLeftover[crop.Id] = hundredths % 100;
                inventory.Add(crop.ProduceItem.Id, produceAmount);
                Harvested?.Invoke(crop.ProduceItem.Id, produceAmount);
                // Seeds back, less the ones planted again; only the difference moves.
                long seedChange = seedAmount - seedsUsed;
                if (seedChange > 0) inventory.Add(crop.SeedItem.Id, seedChange);
                else if (seedChange < 0) inventory.TryRemove(crop.SeedItem.Id, -seedChange);
                // A seed that came back and was planted again at once still came back.
                HarvestCompleted?.Invoke(crop, cycles, seedAmount > 0);
                int xpPercent = Math.Clamp((equipment?.SkillXpBonusPercent("farming", database) ?? 0) +
                    ((rewardXpBonus ?? extraXpBonus)?.Invoke("farming") ?? 0), 0, 100);
                long boostedXp = (long)Math.Round(crop.Xp * (double)paidRounds * (100 + xpPercent) / 100.0, MidpointRounding.AwayFromZero);
                skills.AddXp("farming", boostedXp);
                if (keepGrowing)
                {
                    plot.nextHarvestUtcTicks += durationTicks * due;
                    plots[i] = plot;
                }
                else plots[i] = new FarmingPlotEntry { index = i, noReplant = plot.noReplant };
                changed = true;
            }
            if (changed) Changed?.Invoke();
        }

        private bool CanAddHarvest(string produceId, string seedId, long seedAmount)
        {
            if (string.IsNullOrEmpty(produceId) || !inventory.CanAdd(produceId)) return false;
            if (seedAmount <= 0 || seedId == produceId) return true;
            if (!inventory.CanAdd(seedId)) return false;

            int newSlots = (inventory.NeedsNewSlot(produceId) ? 1 : 0) + (inventory.NeedsNewSlot(seedId) ? 1 : 0);
            return inventory.HasSlotsFor(newSlots);
        }

        public IEnumerable<FarmingPlotEntry> AllPlots => plots;

        // Saved, unlike the one of other skills: a harvest takes hours, so the game is often closed in between.
        private readonly Dictionary<string, long> yieldLeftover = new();

        /// <summary>Hundredths of a crop that have not made a whole one yet, by crop.</summary>
        public IReadOnlyDictionary<string, long> YieldLeftover => yieldLeftover;

        public void RestoreYieldLeftover(IEnumerable<ItemCountEntry> saved)
        {
            foreach (var entry in saved ?? Array.Empty<ItemCountEntry>())
                if (!string.IsNullOrEmpty(entry.id)) yieldLeftover[entry.id] = Math.Clamp(entry.count, 0, 99);
        }
    }

    /// <summary>What "plant all" did: how many open plots were empty, how many got a crop, and whose seeds ran out.</summary>
    public struct PlantAllResult
    {
        public int Free;
        public int Planted;
        public string ShortOf;
    }
}
