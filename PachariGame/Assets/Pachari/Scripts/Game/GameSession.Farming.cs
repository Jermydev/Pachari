using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>What is planted on one plot, and how its seeds are come by.</summary>
        public readonly struct Planting
        {
            public readonly int Plot;
            public readonly FarmingCropDefinition Crop;
            /// <summary>Packs that have to be bought for it, and what they cost.</summary>
            public readonly int Packs;
            public readonly long Gold;
            /// <summary>Neither seeds nor gold: this wheat costs nothing, so nobody is ever stuck.</summary>
            public readonly bool IsGift;
            public Planting(int plot, FarmingCropDefinition crop, int packs = 0, long gold = 0, bool isGift = false) => (Plot, Crop, Packs, Gold, IsGift) = (plot, crop, packs, gold, isGift);
        }

        /// <summary>The best crop for the player now: the one with the most XP, or one just as easy to grow that a quest is waiting for.</summary>
        public FarmingCropDefinition BestCrop
        {
            get
            {
                var best = Farming.BestCropFor(Skills.GetLevel("farming"));
                return best == null ? null : Farming.Crops.FirstOrDefault(c => c?.SeedItem != null && c.ProduceItem != null && c.RequiredLevel == best.RequiredLevel && Quests.MissingOf(c.ProduceItem.Id) > 0) ?? best;
            }
        }

        /// <summary>
        /// What a click on "plant" would do now on these plots. The crop the player chose for a plot, or else the best one. Seeds come from the bank first,
        /// and missing ones from the shop. Without the gold for the best crop it is the next best one that can be paid, and in the end free wheat.
        /// </summary>
        /// <param name="shortOf">The seeds of the first crop that was wanted and could not be paid; null when there was none.</param>
        public List<Planting> PlanPlanting(IEnumerable<int> plots, Func<int, string> chosen, out string shortOf)
        {
            shortOf = null;
            int level = Skills.GetLevel("farming");
            long gold = Gold;
            var seedsLeft = new Dictionary<string, long>();
            var plan = new List<Planting>();
            bool TryPlan(int plot, FarmingCropDefinition crop)
            {
                string seed = crop.SeedItem.Id;
                if (!seedsLeft.TryGetValue(seed, out long have)) have = Inventory.Count(seed);
                var offer = have >= PassiveFarming.SeedsPerPlot ? null : SeedOffer(crop);
                int packs = offer == null ? 0 : (int)((PassiveFarming.SeedsPerPlot - have + offer.UnitsPerPurchase - 1) / offer.UnitsPerPurchase);
                if (packs == 0 && have < PassiveFarming.SeedsPerPlot) return false; // not sold
                long price = packs * (long)ShopPrice(offer?.GoldCost ?? 0);
                bool isGift = price > gold && crop.Id == "wheat";
                if (price > gold && !isGift) return false;
                plan.Add(isGift ? new Planting(plot, crop, isGift: true) : new Planting(plot, crop, packs, price));
                if (isGift) return true;
                gold -= price;
                seedsLeft[seed] = have + packs * (offer?.UnitsPerPurchase ?? 0) - PassiveFarming.SeedsPerPlot;
                return true;
            }
            var best = BestCrop;
            var byXp = Farming.Crops.Where(c => c?.SeedItem != null && c.ProduceItem != null && c.RequiredLevel <= level).OrderByDescending(c => c == best).ThenByDescending(c => c.RequiredLevel).ThenByDescending(c => c.Xp).ToList();
            foreach (int plot in plots)
            {
                if (plot >= Farming.UnlockedPlotCount || !string.IsNullOrEmpty(Farming.GetPlot(plot).cropId)) continue;
                var wanted = chosen?.Invoke(plot) is { } id ? byXp.FindAll(c => c.Id == id) : byXp;
                foreach (var crop in wanted)
                {
                    if (TryPlan(plot, crop)) break;
                    shortOf ??= crop.SeedItem.DisplayName;
                }
            }
            return plan;
        }

        /// <summary>Plants every empty plot, see <see cref="PlanPlanting"/>.</summary>
        public PlantAllResult PlantAllPlots(Func<int, string> chosen, DateTime nowUtc) => Plant(Enumerable.Range(0, Farming.PlotCount), chosen, nowUtc);

        /// <summary>Plants these plots, as far as they are open and empty, and buys the seeds that are missing.</summary>
        public PlantAllResult Plant(IEnumerable<int> plots, Func<int, string> chosen, DateTime nowUtc)
        {
            var which = plots.Where(i => i < Farming.UnlockedPlotCount && string.IsNullOrEmpty(Farming.GetPlot(i).cropId)).ToList();
            var plan = PlanPlanting(which, chosen, out string shortOf);
            var result = new PlantAllResult { Free = which.Count, ShortOf = shortOf };
            foreach (var planting in plan)
            {
                bool isPaid = planting.IsGift;
                if (planting.Packs > 0)
                {
                    var offer = SeedOffer(planting.Crop);
                    // With a full bank and none of these seeds in it, they go from the shop straight into the ground.
                    if (Inventory.CanAdd(offer.Item.Id)) { if (!BuyShopOffer(offer.Item.Id, planting.Packs, skillDatabase)) continue; }
                    else if (planting.Packs * offer.UnitsPerPurchase != PassiveFarming.SeedsPerPlot || !(isPaid = TakeGold(planting.Gold))) continue;
                    result.SeedsBought += planting.Packs * offer.UnitsPerPurchase;
                    result.GoldSpent += planting.Gold;
                }
                if (!Farming.TryPlant(planting.Plot, planting.Crop.Id, nowUtc, isPaid)) continue;
                result.Crops.Add(planting.Crop);
                result.Gift |= planting.IsGift;
            }
            return result;
        }
    }
}
