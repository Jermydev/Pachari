using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Plots that grow in real time, also with the game closed. Planting costs seeds. A ripe crop waits on its plot, however long the player is away,
    /// and comes into the bank only when the player harvests it. Then the plot is empty and wants new seeds. (Until December 2026 a plot harvested and
    /// planted by itself: PassiveFarming.OldRule.cs pays what an older save still has to get.)
    /// </summary>
    public sealed partial class PassiveFarming
    {
        private static readonly int[] PlotUnlockLevels = { 1, 5, 10, 20, 35, 50 };
        /// <summary>What one plot takes: a pack of the shop.</summary>
        public const int SeedsPerPlot = 5;
        /// <summary>A harvest stands for the time its crop was on the plot, for the companion and for gear that turns up. Lying there ripe counts too, but only up to this many hours in all.</summary>
        public const double MostHoursAPlotCounts = 12;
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
        /// <summary>The crop, how many harvests, and how many hours each of them stands for.</summary>
        internal event Action<FarmingCropDefinition, long, double> HarvestCompleted;
        /// <summary>Crops have just become ripe while the game was open: one for each plot.</summary>
        public event Action<IReadOnlyList<FarmingCropDefinition>> Ripened;
        public int PlotCount => PlotUnlockLevels.Length;
        /// <summary>Whether anything still grows. What is ripe only waits.</summary>
        public bool HasGrowingPlots => RipePlots < PlantedPlots;
        private int PlantedPlots
        {
            get
            {
                int planted = 0; // a plain loop: asked every frame
                for (int i = 0; i < plots.Count; i++) if (!string.IsNullOrEmpty(plots[i].cropId)) planted++;
                return planted;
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

        /// <summary>Plants an empty plot. Without enough seeds nothing is planted and nothing is taken.</summary>
        public bool TryPlant(int index, string cropId, DateTime nowUtc) => TryPlant(index, cropId, nowUtc, false);

        /// <param name="seedsPaid">The seeds were bought for this plot and never went through the bank, or they are a gift.</param>
        internal bool TryPlant(int index, string cropId, DateTime nowUtc, bool seedsPaid)
        {
            if (index < 0 || index >= plots.Count || index >= UnlockedPlotCount) return false;
            if (!string.IsNullOrEmpty(plots[index].cropId)) return false;
            var crop = GetCrop(cropId);
            if (crop == null || crop.SeedItem == null || crop.ProduceItem == null || skills.GetLevel("farming") < crop.RequiredLevel)
                return false;
            if (!seedsPaid && !inventory.TryRemove(crop.SeedItem.Id, SeedsPerPlot)) return false;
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
                growthDurationTicks = growthTicks
            };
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
        public long GrowthTicks(FarmingCropDefinition crop) => GrowthTicks(crop.GrowthHours);

        private long GrowthTicks(float hours)
        {
            int speedPercent = Math.Clamp((equipment?.ActionSpeedBonusPercent("farming", database) ?? 0) +
                (extraActionSpeedBonus?.Invoke("farming") ?? 0), 0, 80);
            return TimeSpan.FromHours(Math.Max(0.1f, hours * (1f - speedPercent / 100f))).Ticks;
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

        /// <summary>The crop worth the most XP the player can grow now: the one of the highest level open to them, and of two of the same level the one with more XP.</summary>
        public FarmingCropDefinition BestCropFor(int level)
        {
            FarmingCropDefinition best = null;
            foreach (var crop in Crops)
                if (crop?.SeedItem != null && crop.ProduceItem != null && crop.RequiredLevel <= level && (best == null || crop.RequiredLevel > best.RequiredLevel || crop.RequiredLevel == best.RequiredLevel && crop.Xp > best.Xp))
                    best = crop;
            return best;
        }

        /// <summary>How many times all open plots have to be harvested to reach a level, each time planted with the best crop and all the plots of then.</summary>
        public int HarvestsTo(int goal, int xpPercent)
        {
            double xp = skills.GetXp("farming"), target = XpTable.XpForLevel(goal);
            int harvests = 0;
            for (; xp < target && harvests < 100_000; harvests++)
            {
                int level = XpTable.LevelForXp((long)xp), open = PlotUnlockLevels.Count(unlock => level >= unlock);
                if (BestCropFor(level) is not { Xp: > 0 } crop) break;
                xp += open * crop.Xp * (100.0 + xpPercent) / 100;
            }
            return harvests;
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

        /// <summary>The look of a growing crop: 0 is a sprout, 1 a young plant, 2 nearly ripe.</summary>
        public static int GrowthStage(float progress) => progress < 1f / 3f ? 0 : progress < 2f / 3f ? 1 : 2;

        public bool ClearPlot(int index)
        {
            if (index < 0 || index >= plots.Count || string.IsNullOrEmpty(plots[index].cropId)) return false;
            plots[index] = new FarmingPlotEntry { index = index };
            CountRipe(lastUtcTicks, false);
            Changed?.Invoke();
            return true;
        }

        /// <summary>How many plots are ripe and wait for the player.</summary>
        public int RipePlots { get; private set; }

        /// <summary>Whether this plot can be harvested now.</summary>
        public bool IsRipe(int index, DateTime nowUtc) => index >= 0 && index < plots.Count && IsRipe(plots[index], nowUtc.ToUniversalTime().Ticks);
        private bool IsRipe(FarmingPlotEntry plot, long nowTicks) => !string.IsNullOrEmpty(plot.cropId) && nowTicks >= plot.nextHarvestUtcTicks && GetCrop(plot.cropId) != null;

        /// <summary>Lets the crops grow up to this time. Nothing is harvested here: what is ripe waits. Only a save from before that rule is paid first, once.</summary>
        public void Tick(DateTime nowUtc)
        {
            long nowTicks = nowUtc.ToUniversalTime().Ticks;
            FollowTheClock(nowTicks);
            if (OldRule) EndOldRule(nowTicks);
            if (CountRipe(nowTicks, true)) Changed?.Invoke();
        }

        private readonly bool[] wasRipe = new bool[PlotUnlockLevels.Length];

        // Every frame, so nothing is made here unless a crop has just become ripe. True when the number changed.
        private bool CountRipe(long nowTicks, bool tells)
        {
            int ripe = 0;
            List<FarmingCropDefinition> news = null;
            for (int i = 0; i < plots.Count; i++)
            {
                bool isRipe = IsRipe(plots[i], nowTicks);
                if (isRipe) ripe++;
                if (isRipe && !wasRipe[i] && tells) (news ??= new List<FarmingCropDefinition>()).Add(GetCrop(plots[i].cropId));
                wasRipe[i] = isRipe;
            }
            bool changed = ripe != RipePlots;
            RipePlots = ripe;
            if (news != null) Ripened?.Invoke(news);
            return changed;
        }

        // ---- The harvest ----

        /// <summary>Harvests one ripe plot and leaves it empty. With no room in the bank the crop stays where it is.</summary>
        public HarvestResult Harvest(int index, DateTime nowUtc) => Harvest(new[] { index }, nowUtc);

        /// <summary>Harvests every ripe plot. What the bank has no room for stays on its plot.</summary>
        public HarvestResult HarvestAll(DateTime nowUtc) => Harvest(Enumerable.Range(0, plots.Count), nowUtc);

        private HarvestResult Harvest(IEnumerable<int> which, DateTime nowUtc)
        {
            long nowTicks = nowUtc.ToUniversalTime().Ticks, xpBefore = skills.GetXp("farming");
            var result = new HarvestResult();
            foreach (int i in which)
            {
                if (!IsRipe(i, nowUtc)) continue;
                result.Ripe++;
                var plot = plots[i];
                var crop = GetCrop(plot.cropId);
                if (crop.ProduceItem == null || !inventory.CanAdd(crop.ProduceItem.Id)) continue;
                double hoursThere = TimeSpan.FromTicks(Math.Max(0, nowTicks - plot.nextHarvestUtcTicks + GrowthOf(plot))).TotalHours;
                plots[i] = new FarmingPlotEntry { index = i }; // before anything is paid, so nothing that listens can harvest it again
                long amount = Pay(crop, 1, crop.HarvestQuantity, crop.Xp, Math.Clamp(hoursThere, crop.GrowthHours, Math.Max(crop.GrowthHours, MostHoursAPlotCounts)), null);
                result.Harvested++;
                result.Crops[crop] = (result.Crops.TryGetValue(crop, out long had) ? had : 0) + amount;
            }
            result.Xp = skills.GetXp("farming") - xpBefore;
            if (result.Harvested == 0) return result;
            CountRipe(nowTicks, false);
            Changed?.Invoke();
            return result;
        }

        /// <summary>Pays harvests with every bonus of now, and says how much came in.</summary>
        /// <param name="noRoom">Takes what the bank has no slot for; null when the caller has made sure of it.</param>
        private long Pay(FarmingCropDefinition crop, long rounds, long quantity, long xp, double hoursEach, Action<string, long> noRoom)
        {
            quantity = Math.Max(1, quantity);
            int yieldPercent = Math.Clamp((equipment?.YieldBonusPercent("farming", database) ?? 0) + (extraYieldBonus?.Invoke("farming") ?? 0), 0, 100);
            // Small bonuses on small harvests: the hundredths are kept for the next one.
            yieldLeftover.TryGetValue(crop.Id, out long leftover);
            long hundredths = quantity * rounds * yieldPercent + leftover, amount = quantity * rounds + hundredths / 100;
            yieldLeftover[crop.Id] = hundredths % 100;
            var luck = Luck?.Invoke() ?? default;
            long paidRounds = rounds; // how many rounds of XP these harvests give
            for (long n = 0; n < rounds && luck.DoublePercent + luck.AgainPercent + luck.InsightPercent > 0; n++)
            {
                if (luck.DoublePercent > 0 && Random.Next(100) < luck.DoublePercent) amount += quantity;
                if (luck.AgainPercent > 0 && Random.Next(100) < luck.AgainPercent) { amount += quantity; paidRounds++; }
                if (luck.InsightPercent > 0 && Random.Next(100) < luck.InsightPercent) paidRounds++;
            }
            if (noRoom != null && !inventory.CanAdd(crop.ProduceItem.Id)) noRoom(crop.ProduceItem.Id, amount);
            else inventory.Add(crop.ProduceItem.Id, amount);
            Harvested?.Invoke(crop.ProduceItem.Id, amount);
            HarvestCompleted?.Invoke(crop, rounds, hoursEach);
            int xpPercent = Math.Clamp((equipment?.SkillXpBonusPercent("farming", database) ?? 0) + ((rewardXpBonus ?? extraXpBonus)?.Invoke("farming") ?? 0), 0, 100);
            skills.AddXp("farming", (long)Math.Round(xp * (double)paidRounds * (100 + xpPercent) / 100.0, MidpointRounding.AwayFromZero));
            return amount;
        }

        /// <summary>The seconds between two times in which at least one crop grew. The time a ripe one waited does not count.</summary>
        internal double GrowingSeconds(DateTime fromUtc, DateTime toUtc)
        {
            long from = fromUtc.ToUniversalTime().Ticks, last = from;
            foreach (var plot in plots) if (!string.IsNullOrEmpty(plot.cropId)) last = Math.Max(last, plot.nextHarvestUtcTicks);
            return TimeSpan.FromTicks(Math.Max(0, Math.Min(last, toUtc.ToUniversalTime().Ticks) - from)).TotalSeconds;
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

    /// <summary>What a click on harvest did: how many plots were ripe, how many came in, and what they gave. What is still ripe had no room in the bank.</summary>
    public sealed class HarvestResult
    {
        public int Ripe, Harvested;
        public long Xp;
        public readonly Dictionary<FarmingCropDefinition, long> Crops = new();
        public bool IsBankFull => Harvested < Ripe;
    }

    /// <summary>What a click on plant did: how many open plots were empty, which crop each planted one got, what the seeds cost, and whose seeds were too dear.</summary>
    public sealed class PlantAllResult
    {
        public int Free;
        public int Planted => Crops.Count;
        /// <summary>The crop of every plot that was planted now.</summary>
        public readonly List<FarmingCropDefinition> Crops = new();
        /// <summary>The seeds that were wanted and could not be paid.</summary>
        public string ShortOf;
        public long SeedsBought, GoldSpent;
        /// <summary>Some of the wheat was free: there were neither seeds nor gold.</summary>
        public bool Gift;
    }
}
