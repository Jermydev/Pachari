using System.Linq;

namespace Pachari.Game
{
    /// <summary>What the farm says after a click for many plots: which crops were planted, and why it was not the best one.</summary>
    public static class FarmingNotices
    {
        public static string PlantAll(PlantAllResult result)
        {
            if (result.Free == 0) return "Every open plot is planted already";
            if (result.Planted == 0) return "Nothing was planted" + Why(result);
            var kinds = result.Crops.GroupBy(c => c.DisplayName).ToList();
            string crops = kinds.Count == 1 ? kinds[0].Key : string.Join(", ", kinds.Select(k => $"{k.Count()} {k.Key}"));
            string done = result.Planted < result.Free ? $"Planted {result.Planted} of {result.Free} free plots: {crops}"
                : result.Free == 1 ? $"Planted {crops}"
                : kinds.Count == 1 ? $"Planted {crops} on all {result.Free} free plots" : $"Planted all {result.Free} free plots: {crops}";
            return done + Why(result) + Bought(result);
        }

        public static string AfterHarvest(string crop, PlantAllResult result) =>
            result.Planted == 0 ? $"{crop} can't come yet{Why(result)}"
            : (result.Planted < result.Free ? $"{crop} comes on {result.Planted} of {result.Free} plots after the harvest"
                : result.Free == 1 ? $"{crop} comes after this harvest" : $"{crop} comes on {result.Planted} plots after their harvest") + Why(result) + Bought(result);

        private static string Why(PlantAllResult result) => result.ShortOf == null ? "" : result.Shortage switch
        {
            SeedShortage.Gold => $". You have too little gold for {result.ShortOf}",
            SeedShortage.Bank => $". Your bank has no room for {result.ShortOf}",
            _ => $". You have no {result.ShortOf} left",
        };

        private static string Bought(PlantAllResult result) => result.SeedsBought > 0 ? $". {result.SeedsBought:N0} seeds bought for {result.GoldSpent:N0} gold" : "";
    }
}
