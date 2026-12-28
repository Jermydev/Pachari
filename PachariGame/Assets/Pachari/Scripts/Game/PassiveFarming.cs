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
        /// <summary>The most growing time a plot pays at once. Who plays once a month never notices it; a PC clock that was a year ahead does.</summary>
        public const int MostDaysAtOnce = 30;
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
            plots[index] = Planted(index, crop, nowUtc.ToUniversalTime().Ticks);
            Changed?.Invoke();
            return true;
        }

        private FarmingPlotEntry Planted(int index, FarmingCropDefinition crop, long fromUtcTicks)
        {
            long growthTicks = GrowthTicks(crop);
            return new FarmingPlotEntry
            {
                index = index,
                cropId = crop.Id,
                nextHarvestUtcTicks = fromUtcTicks + growthTicks,
                growthDurationTicks = growthTicks,
                noReplant = plots[index].noReplant
            };
        }

        // ---- A better crop on a plot that is growing already ----

        /// <summary>From this many times the XP on, the page says that a better crop is open.</summary>
        public const double FarBehind = 1.5;

        /// <summary>How many times the XP of <paramref name="now"/> a plot gives in the same time with <paramref name="other"/>.</summary>
        public static double XpTimes(FarmingCropDefinition other, FarmingCropDefinition now) =>
            other == null || now == null || now.Xp <= 0 || other.GrowthHours <= 0 ? 0 : other.Xp / (double)other.GrowthHours * now.GrowthHours / now.Xp;

        /// <summary>The best crop of today, when the one on this plot is far behind it. Null when it is not, or when nothing grows there.</summary>
        public FarmingCropDefinition BetterCropFor(int index)
        {
            var now = GetCrop(GetPlot(index).cropId);
            var best = now == null ? null : BestCropFor(skills.GetLevel("farming"));
            return best != null && best != now && XpTimes(best, now) >= FarBehind ? best : null;
        }

        /// <summary>The crop that comes on this plot after the next harvest, when the player asked for another one.</summary>
        public FarmingCropDefinition NextCrop(int index) => GetCrop(GetPlot(index).nextCropId);

        /// <summary>Asks for another crop after the next harvest; null keeps the one that grows. It needs a seed in the bank by then and room for the old seed, or the old crop goes on.</summary>
        public bool SetNextCrop(int index, string cropId, DateTime nowUtc)
        {
            var plot = GetPlot(index);
            if (string.IsNullOrEmpty(plot.cropId)) return false;
            var crop = GetCrop(cropId);
            if (cropId != null && (crop?.SeedItem == null || crop.ProduceItem == null || crop.Id == plot.cropId || skills.GetLevel("farming") < crop.RequiredLevel)) return false;
            plot.nextCropId = crop?.Id;
            plot.nextAskedUtcTicks = crop == null ? 0 : nowUtc.ToUniversalTime().Ticks;
            plots[index] = plot;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Whether the bank could take the harvest and the old seed if the other crop came now.</summary>
        public bool HasRoomToChange(int index)
        {
            var crop = GetCrop(GetPlot(index).cropId);
            return crop?.SeedItem != null && crop.ProduceItem != null && NextCrop(index) is { } next && HasRoomToChange(crop, next);
        }

        private bool HasRoomToChange(FarmingCropDefinition crop, FarmingCropDefinition next)
        {
            string produce = crop.ProduceItem.Id, seed = crop.SeedItem.Id;
            int needed = (inventory.NeedsNewSlot(produce) ? 1 : 0) + (crop.SeedReturn > 0 && seed != produce && inventory.NeedsNewSlot(seed) ? 1 : 0);
            // The last seed of the new crop leaves its slot to them.
            int freed = inventory.Count(next.SeedItem.Id) == 1 ? 1 : 0;
            return needed == 0 || inventory.UsedSlots - freed + needed <= inventory.Capacity;
        }

        /// <summary>The plots whose crop is far behind and that have no better one coming yet.</summary>
        public List<int> PlotsBehind()
        {
            var behind = new List<int>();
            for (int i = 0; i < plots.Count; i++)
                if (BetterCropFor(i) is { } better && NextCrop(i) != better) behind.Add(i);
            return behind;
        }

        // ---- A plot that opened ----

        /// <summary>How many plots were open when the player was last told about a new one.</summary>
        public int PlotsTold { get; set; } = 1;

        /// <summary>The plots that opened since then and are still empty. Each is named once.</summary>
        public List<int> TakeNewPlots()
        {
            var found = new List<int>();
            int open = UnlockedPlotCount;
            for (int i = Math.Max(0, PlotsTold); i < open; i++)
                if (string.IsNullOrEmpty(plots[i].cropId)) found.Add(i);
            PlotsTold = Math.Max(PlotsTold, open);
            return found;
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
                if (TryPlant(i, cropId, nowUtc))
                {
                    result.Planted++;
                    (result.Crops ??= new List<FarmingCropDefinition>()).Add(GetCrop(cropId));
                }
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

        /// <summary>The look of a growing crop: 0 is a sprout, 1 a young plant, 2 nearly ripe.</summary>
        public static int GrowthStage(float progress) => progress < 1f / 3f ? 0 : progress < 2f / 3f ? 1 : 2;

        public bool ClearPlot(int index)
        {
            if (index < 0 || index >= plots.Count || string.IsNullOrEmpty(plots[index].cropId)) return false;
            plots[index] = new FarmingPlotEntry { index = index, noReplant = plots[index].noReplant };
            Changed?.Invoke();
            return true;
        }

        /// <summary>How many plots are ripe and cannot be brought in, because the bank has no room.</summary>
        public int WaitingPlots { get; private set; }

        /// <summary>Processes every elapsed harvest, including time away, without stopping the active skill.</summary>
        public void Tick(DateTime nowUtc)
        {
            long nowTicks = nowUtc.ToUniversalTime().Ticks;
            FollowTheClock(nowTicks);
            bool changed = false;
            int waiting = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                while (BringIn(i, nowTicks)) changed = true; // more than once when another crop was planted and is ripe as well
                if (!string.IsNullOrEmpty(plots[i].cropId) && plots[i].nextHarvestUtcTicks > 0 && nowTicks >= plots[i].nextHarvestUtcTicks && GetCrop(plots[i].cropId) != null) waiting++;
            }
            changed |= waiting != WaitingPlots;
            WaitingPlots = waiting;
            if (changed) Changed?.Invoke();
        }

        private long lastUtcTicks; // the time the crops went by last

        /// <summary>The latest time the crops ever went by, and what went by on a clock far behind it since. All the time up to there is paid.</summary>
        internal long LatestUtcTicks { get; private set; }

        internal void RestoreTimes(long lastTicks, long latestTicks) => (lastUtcTicks, LatestUtcTicks) = (lastTicks, Math.Max(lastTicks, latestTicks));

        /// <summary>
        /// The time falls back only when the clock is more than three days behind (<see cref="ClockMark"/>), and nobody can tell if it was wrong then or is wrong now.
        /// The crops come along and keep what they still need: so none stands still for months. And once the time is back where it had been, they go on from there:
        /// so nobody is paid the years in between.
        /// </summary>
        private void FollowTheClock(long nowTicks)
        {
            long step = nowTicks - lastUtcTicks, skipped = LatestUtcTicks - lastUtcTicks;
            bool back = skipped > 0 && nowTicks >= LatestUtcTicks;
            if (lastUtcTicks > 0 && (step < 0 || back))
                for (int i = 0; i < plots.Count; i++)
                {
                    var plot = plots[i];
                    // Planted since the clock changed, a crop goes by the new time already.
                    if (string.IsNullOrEmpty(plot.cropId) || (back ? plot.nextHarvestUtcTicks >= LatestUtcTicks : plot.nextHarvestUtcTicks - nowTicks <= GrowthOf(plot))) continue;
                    plot.nextHarvestUtcTicks += back ? skipped : step;
                    if (plot.nextAskedUtcTicks > 0) plot.nextAskedUtcTicks += back ? skipped : step;
                    plots[i] = plot;
                }
            else if (skipped > 0 && step <= ClockMark.MaxWaitTicks) LatestUtcTicks += step; // more at once is a clock that was changed again, not time that went by
            lastUtcTicks = nowTicks;
            LatestUtcTicks = Math.Max(LatestUtcTicks, nowTicks);
        }

        private long GrowthOf(FarmingPlotEntry plot) => plot.growthDurationTicks > 0 ? plot.growthDurationTicks : GetCrop(plot.cropId) is { } crop ? TimeSpan.FromHours(crop.GrowthHours).Ticks : 0;

        /// <summary>
        /// In a save from before <see cref="FollowTheClock"/>, crops can stand months away: planted or brought in while the clock was far ahead. From now on none
        /// takes longer than it takes to grow. Only for a clock that is believed: see <see cref="GameSession.TickFarming"/>.
        /// </summary>
        internal void NoneLongerThanItGrows(DateTime nowUtc)
        {
            long nowTicks = nowUtc.ToUniversalTime().Ticks;
            for (int i = 0; i < plots.Count; i++) // every frame, so nothing here makes garbage
            {
                var plot = plots[i];
                if (string.IsNullOrEmpty(plot.cropId) || plot.nextHarvestUtcTicks <= nowTicks) continue;
                long growth = GrowthOf(plot);
                if (growth <= 0 || plot.nextHarvestUtcTicks - nowTicks <= growth) continue;
                plot.nextHarvestUtcTicks = nowTicks + growth;
                plots[i] = plot;
            }
        }

        /// <summary>Brings in everything ripe on one plot. False when there was nothing, or no room for it.</summary>
        private bool BringIn(int i, long nowTicks)
        {
            var plot = plots[i];
            // Runs every frame: skip empty and still-growing plots before any lookup.
            if (string.IsNullOrEmpty(plot.cropId) || plot.nextHarvestUtcTicks <= 0 || nowTicks < plot.nextHarvestUtcTicks)
                return false;
            var crop = GetCrop(plot.cropId);
            if (crop == null || crop.ProduceItem == null || crop.SeedItem == null)
                return false;

            // What is ripe now grew at the speed of the day it was planted. Every round after it is a new planting, with the gear and the Mastery of now.
            long durationTicks = Math.Max(TimeSpan.TicksPerMinute, GrowthTicks(crop));
            long due = (nowTicks - plot.nextHarvestUtcTicks) / durationTicks + 1;
            long most = Math.Min(due, Math.Max(1, MostDaysAtOnce * TimeSpan.TicksPerDay / durationTicks)); // the next harvest comes as if all of them had been paid
            long cycles = most;
            long seedsUsed = 0;
            bool keepGrowing = true;
            long seedReturn = Math.Max(0, crop.SeedReturn);
            var next = NextCrop(i);
            // Without room for the old seed the old crop goes on: that needs no slot. The wish stays for the next harvest.
            bool changing = next != null && inventory.Count(next.SeedItem.Id) > 0 && HasRoomToChange(crop, next);
            if (changing)
            {
                // The player asked for another crop: this is the last harvest of the old one. What it brought while the
                // bank was full, up to the moment of asking, still counts.
                long waited = plot.noReplant || seedReturn == 0 ? 0 : Math.Max(0, plot.nextAskedUtcTicks - plot.nextHarvestUtcTicks) / durationTicks;
                cycles = Math.Min(most, 1 + waited);
                seedsUsed = cycles - 1;
                keepGrowing = false;
            }
            else if (plot.noReplant)
            {
                // The switch is off: this harvest is the last one and the plot is left empty.
                cycles = 1;
                keepGrowing = false;
            }
            else if (seedReturn == 0)
            {
                // No seed comes back, so each new round needs one from the bank.
                long have = inventory.Count(crop.SeedItem.Id);
                cycles = Math.Min(most, 1 + have);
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
            if (!changing && !CanAddHarvest(crop.ProduceItem.Id, crop.SeedItem.Id, seedAmount - seedsUsed))
                return false; // Leave it ready so it automatically resumes when bank space is available.

            yieldLeftover[crop.Id] = hundredths % 100;
            if (changing) inventory.TryRemove(next.SeedItem.Id, 1); // first, it may free the slot for the rest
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
                plot.growthDurationTicks = durationTicks;
                plots[i] = plot;
            }
            // Ripe, then asked for: it does not grow in the time before.
            else if (changing) plots[i] = Planted(i, next, Math.Max(plot.nextHarvestUtcTicks, plot.nextAskedUtcTicks));
            else plots[i] = new FarmingPlotEntry { index = i, noReplant = plot.noReplant };
            return true;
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

    /// <summary>Why seeds could not be bought.</summary>
    public enum SeedShortage { None, Gold, Bank }

    /// <summary>What "plant all" did: how many open plots were empty, how many got a crop, whose seeds ran out, and what seeds it bought.</summary>
    public struct PlantAllResult
    {
        public int Free;
        public int Planted;
        /// <summary>The crop of every plot that was planted now.</summary>
        public List<FarmingCropDefinition> Crops;
        public string ShortOf;
        /// <summary>What was missing to buy the seeds named in <see cref="ShortOf"/>.</summary>
        public SeedShortage Shortage;
        public long SeedsBought, GoldSpent;
    }
}
