using System.Linq;

namespace Pachari.Game
{
    /// <summary>What the farm says after a click: what was harvested or planted, and why something was not.</summary>
    public static class FarmingNotices
    {
        /// <summary>For a save from before crops waited for the player.</summary>
        public const string CropsWaitNow = "Crops wait for you now. When one is ripe, harvest it under Farming and plant new seeds, 5 for each plot. Each harvest gives more than before. Everything your plots grew until now is yours.";

        public static string Harvest(HarvestResult result)
        {
            if (result.Ripe == 0) return "Nothing is ripe yet";
            if (result.Harvested == 0) return "Your bank is full. The crops stay on their plots until you make room";
            string crops = string.Join(", ", result.Crops.Select(c => $"{c.Value:N0} {c.Key.DisplayName}"));
            return $"Harvested {crops}. +{result.Xp:N0} Farming XP" + (result.IsBankFull ? ". Your bank is full, so the rest stays on the plots" : "");
        }

        public static string PlantAll(PlantAllResult result)
        {
            if (result.Free == 0) return "Every open plot is planted already";
            if (result.Planted == 0) return "Nothing was planted" + Why(result);
            var kinds = result.Crops.GroupBy(c => c.DisplayName).ToList();
            string crops = kinds.Count == 1 ? kinds[0].Key : string.Join(", ", kinds.Select(k => $"{k.Count()} {k.Key}"));
            string done = result.Planted < result.Free ? $"Planted {result.Planted} of {result.Free} free plots: {crops}"
                : result.Free == 1 ? $"Planted {crops}"
                : kinds.Count == 1 ? $"Planted {crops} on all {result.Free} free plots" : $"Planted all {result.Free} free plots: {crops}";
            return done + Why(result) + (result.SeedsBought > 0 ? $". {result.SeedsBought:N0} seeds bought for {result.GoldSpent:N0} gold" : "") + (result.Gift ? ". You had no seeds and no gold, so the wheat was free" : "");
        }

        private static string Why(PlantAllResult result) => result.ShortOf == null ? "" : $". You have too little gold for {result.ShortOf}";
    }
}
