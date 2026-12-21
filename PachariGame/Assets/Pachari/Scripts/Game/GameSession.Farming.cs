using System;
using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The farm and the shop together: seeds that are missing are bought while planting, for the gold that is there.</summary>
    public partial class GameSession
    {
        // The shop's seed offers never change in a session; looked up once each.
        private readonly Dictionary<string, ShopOffer> seedOffers = new();

        public ShopOffer SeedOffer(FarmingCropDefinition crop)
        {
            string seedId = crop?.SeedItem?.Id;
            if (seedId == null) return null;
            if (!seedOffers.TryGetValue(seedId, out var offer)) seedOffers[seedId] = offer = ShopCatalog.FindOffer(seedId, skillDatabase);
            return offer;
        }

        /// <summary>The packs that make up for the seeds missing for this many plots, as many as the gold allows. No packs when nothing is missing, it is not sold, or the bank has no room.</summary>
        public (ShopOffer offer, int packs, long gold) SeedsMissing(FarmingCropDefinition crop, int plots)
        {
            var offer = SeedOffer(crop);
            if (offer == null) return default;
            long missing = plots - Inventory.Count(crop.SeedItem.Id);
            if (missing <= 0 || NoRoomForSeeds(crop)) return default;
            int price = ShopPrice(offer.GoldCost), packs = PassiveFarming.PacksToCover(missing, 0, offer.UnitsPerPurchase);
            if (price > 0) packs = (int)Math.Min(packs, Gold / price);
            return packs <= 0 ? default : (offer, packs, (long)price * packs);
        }

        // Bought seeds are never sold on arrival, so they always need a slot.
        private bool NoRoomForSeeds(FarmingCropDefinition crop) => Inventory.IsFull && Inventory.Count(crop.SeedItem.Id) == 0;

        // What stands in the way of buying these seeds now.
        private SeedShortage ShortageOf(FarmingCropDefinition crop) =>
            SeedOffer(crop) == null ? SeedShortage.None : NoRoomForSeeds(crop) ? SeedShortage.Bank : SeedShortage.Gold;

        private bool BuySeeds(FarmingCropDefinition crop, int plots, ref PlantAllResult result)
        {
            var (offer, packs, gold) = SeedsMissing(crop, plots);
            if (packs <= 0 || !BuyShopOffer(offer.Item.Id, packs, skillDatabase)) return false;
            result.SeedsBought += offer.UnitsPerPurchase * packs;
            result.GoldSpent += gold;
            return true;
        }

        /// <summary>
        /// Plants every empty plot: with the crop the player chose for it, or else with the best one open to them. Missing seeds of the
        /// best one are bought. Without the gold or the room for them it is the best crop there are seeds for.
        /// </summary>
        public PlantAllResult PlantAllPlots(Func<int, string> chosen, DateTime nowUtc)
        {
            int level = Skills.GetLevel("farming");
            var forBest = new List<int>();
            for (int i = 0; i < Farming.UnlockedPlotCount; i++)
                if (string.IsNullOrEmpty(Farming.GetPlot(i).cropId) && chosen?.Invoke(i) == null) forBest.Add(i);
            var bought = new PlantAllResult();
            var best = Farming.BestCropFor(level);
            if (forBest.Count > 0) BuySeeds(best, forBest.Count + PlotsChangingTo(best), ref bought);
            var shortage = best == null ? SeedShortage.None : ShortageOf(best); // asked now: planting frees slots
            var result = Farming.PlantAll(i => chosen?.Invoke(i) ?? (BestWithSeeds(level) ?? best)?.Id, nowUtc);
            result.SeedsBought = bought.SeedsBought;
            result.GoldSpent = bought.GoldSpent;
            if (best != null && forBest.Exists(i => Farming.GetPlot(i).cropId != best.Id)) (result.ShortOf, result.Shortage) = (best.SeedItem.DisplayName, shortage);
            return result;
        }

        /// <summary>The crop that <see cref="PlantAllPlots"/> would begin with now on this many plots without a pick by hand.</summary>
        public FarmingCropDefinition CropForPlantAll(int plots)
        {
            int level = Skills.GetLevel("farming");
            var best = Farming.BestCropFor(level);
            return best == null || SeedsMissing(best, plots).packs > 0 ? best : BestWithSeeds(level) ?? best;
        }

        private FarmingCropDefinition BestWithSeeds(int level)
        {
            FarmingCropDefinition best = null;
            foreach (var crop in Farming.Crops)
                if (crop?.SeedItem != null && crop.ProduceItem != null && crop.RequiredLevel <= level && Inventory.Count(crop.SeedItem.Id) > 0
                    && (best == null || crop.RequiredLevel > best.RequiredLevel)) best = crop;
            return best;
        }

        /// <summary>How many seeds of this crop are wanted by plots that change to it after their harvest.</summary>
        public int PlotsChangingTo(FarmingCropDefinition crop)
        {
            int count = 0;
            for (int i = 0; i < Farming.PlotCount; i++) if (crop != null && Farming.NextCrop(i) == crop) count++;
            return count;
        }

        /// <summary>The best crop comes on these plots after their harvest. Missing seeds are bought now; a plot without one keeps its crop, and is not counted as planted.</summary>
        public PlantAllResult ChangeAfterHarvest(IReadOnlyList<int> plots, DateTime nowUtc)
        {
            var result = new PlantAllResult { Free = plots?.Count ?? 0 };
            var best = Farming.BestCropFor(Skills.GetLevel("farming"));
            if (best == null || result.Free == 0) return result;
            int waiting = PlotsChangingTo(best);
            BuySeeds(best, waiting + result.Free, ref result);
            var shortage = ShortageOf(best);
            long seeds = Inventory.Count(best.SeedItem.Id) - waiting;
            foreach (int plot in plots)
                if (result.Planted < seeds && Farming.SetNextCrop(plot, best.Id, nowUtc)) result.Planted++;
            if (result.Planted < result.Free) (result.ShortOf, result.Shortage) = (best.SeedItem.DisplayName, shortage);
            return result;
        }
    }
}
