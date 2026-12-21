using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The farming plots: planting, growing and harvesting.</summary>
    public partial class MainScreenController
    {
        private Image farmingHeaderIcon;
        private Label farmingOverview;

        private void BuildFarmingPlots()
        {
            farmingPlotList.Clear();
            farmPlotCards.Clear();
            if (farming == null || inventory == null) return;
            BuildFarmingTools();
            farmingAnimation ??= farmingPlotList.schedule.Execute(AnimateFarmingCrops).Every(50);
            farmingHeaderIcon ??= farmingPanel?.Q<Image>("farming-header-icon");
            farmingOverview ??= farmingPanel?.Q<Label>("farming-overview");
            if (farmingHeaderIcon != null) farmingHeaderIcon.image = database?.Get("farming")?.Icon;
            for (int i = 0; i < farming.PlotCount; i++)
            {
                int plotIndex = i;
                var card = new FarmingPlotCard { Root = new VisualElement() };
                card.Root.AddToClassList("farm-plot");

                card.Header = new VisualElement();
                card.Header.AddToClassList("farm-plot__header");
                card.Heading = new Label();
                card.Heading.AddToClassList("farm-plot__heading");
                card.State = new Label();
                card.State.AddToClassList("farm-plot__state");
                card.Header.Add(card.Heading);
                card.Header.Add(card.State);

                card.ArtPanel = new VisualElement();
                card.ArtPanel.AddToClassList("farm-plot__scene");
                card.ArtImage = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                card.ArtImage.AddToClassList("farm-plot__crop-art");
                card.ArtName = new Label { pickingMode = PickingMode.Ignore };
                card.ArtName.AddToClassList("farm-plot__crop-name");
                card.Soil = new VisualElement();
                card.Soil.AddToClassList("farm-plot__soil");
                for (int tileIndex = 0; tileIndex < 8; tileIndex++)
                {
                    var soilTile = new VisualElement { pickingMode = PickingMode.Ignore };
                    soilTile.AddToClassList("farm-plot__soil-tile");
                    soilTile.AddToClassList($"farm-plot__soil-tile--{tileIndex % 4 + 1}");
                    card.Soil.Add(soilTile);
                }
                card.ArtPanel.Add(card.ArtImage);
                // The crop picture shows its harvest's tooltip.
                var cropArt = card.ArtImage;
                RegisterItemTooltip(cropArt, () => cropArt.userData as ItemDefinition);
                card.ArtPanel.Add(card.ArtName);
                card.ArtPanel.Add(card.Soil);

                var growthRow = new VisualElement();
                growthRow.AddToClassList("farm-plot__growth-row");
                card.GrowthCaption = new Label();
                card.GrowthCaption.AddToClassList("farm-plot__growth-caption");
                card.GrowthTime = new Label();
                card.GrowthTime.AddToClassList("farm-plot__growth-time");
                growthRow.Add(card.GrowthCaption);
                growthRow.Add(card.GrowthTime);
                card.ProgressTrack = new VisualElement();
                card.ProgressTrack.AddToClassList("farm-plot__progress-track");
                card.ProgressFill = new VisualElement();
                card.ProgressFill.AddToClassList("farm-plot__progress-fill");
                card.ProgressTrack.Add(card.ProgressFill);

                card.Status = new Label();
                card.Status.AddToClassList("farm-plot__status");
                card.Supplies = new Label();
                card.Supplies.AddToClassList("farm-plot__supplies");
                card.Crop = new DropdownField();
                card.Crop.AddToClassList("farm-plot__crop");
                card.Crop.RegisterValueChangedCallback(_ => card.Chosen = true); // the page itself sets it without this
                card.Next = new Button(() => OnNextCropButton(plotIndex));
                card.Next.AddToClassList("button");
                card.Next.AddToClassList("farm-plot__button");
                card.Next.AddToClassList("farm-plot__next");
                card.Plant = new Button(() => OnFarmPlotButton(plotIndex, card));
                card.Plant.AddToClassList("button");
                card.Plant.AddToClassList("button--primary");
                card.Plant.AddToClassList("farm-plot__button");
                card.Root.Add(card.Header);
                card.Root.Add(card.ArtPanel);
                card.Root.Add(growthRow);
                card.Root.Add(card.Status);
                card.Root.Add(card.Supplies);
                card.Replant = new Toggle("Replant by itself");
                card.Replant.tooltip = "After each harvest this plot plants the same crop again, as long as there are seeds. Switch it off to leave the plot empty after the next harvest.";
                card.Replant.AddToClassList("farm-plot__replant");
                card.Replant.RegisterValueChangedCallback(e => farming?.SetReplant(plotIndex, e.newValue));
                card.Root.Add(card.Crop);
                card.Root.Add(card.Replant);
                card.Root.Add(card.Next);
                card.Root.Add(card.Plant);
                card.Root.Add(card.ProgressTrack); // at the bottom of the card, like the bar of every action
                farmingPlotList.Add(card.Root);
                farmPlotCards[i] = card;
            }
            RefreshFarmingPlots();
        }

        // ---- The tools above the plots: plant everything at once, and buy seeds without leaving the page ----

        private VisualElement farmingTools;
        private IVisualElementScheduledItem farmingAnimation;
        private Button plantAllButton, changeAllButton, buySeedsButton;

        private void BuildFarmingTools()
        {
            if (farmingTools?.parent != null || farmingPanel == null) return;
            farmingTools = new VisualElement();
            farmingTools.AddToClassList("farm-tools");
            plantAllButton = new Button(PlantAllFreePlots) { name = "farm-plant-all" };
            changeAllButton = new Button(() => ChangeAfterHarvest(farming.PlotsBehind())) { name = "farm-change-all" };
            buySeedsButton = new Button(BuySeedsForBestCrop) { name = "farm-buy-seeds" };
            foreach (var button in new[] { plantAllButton, changeAllButton, buySeedsButton })
            {
                button.AddToClassList("button");
                button.AddToClassList("farm-plot__button");
                button.AddToClassList("farm-tools__button");
                farmingTools.Add(button);
            }
            farmingPanel.Insert(farmingPanel.IndexOf(farmingPlotList), farmingTools);
        }

        private DateTime CropTimeUtc => currentSession?.CropTimeUtc ?? DateTime.UtcNow;

        // The crop the player picked for a plot by hand; null leaves it to the page.
        private string ChosenCrop(int index) =>
            farmPlotCards.TryGetValue(index, out var card) && card.Chosen && card.Crop.index >= 0 && card.Crop.index < card.Crops.Count ? card.Crops[card.Crop.index].Id : null;

        private static void SetCropChoice(FarmingPlotCard card, int choice)
        {
            card.Crop.SetValueWithoutNotify(choice >= 0 && choice < card.Crop.choices.Count ? card.Crop.choices[choice] : null);
            card.Chosen = false;
        }

        /// <summary>Plants every empty plot with the best crop, or the one the player picked for it. When the seeds run out the rest stay empty, and it says so.</summary>
        private void PlantAllFreePlots()
        {
            if (farming == null || currentSession == null) return;
            var result = currentSession.PlantAllPlots(ChosenCrop, CropTimeUtc);
            string bought = result.SeedsBought > 0 ? $". {result.SeedsBought:N0} seeds bought for {result.GoldSpent:N0} gold" : "";
            if (result.Free == 0) ShowNotice("Every open plot is planted already");
            else if (result.Planted == result.Free) ShowNotice((result.Free == 1 ? "Planted the free plot" : $"Planted all {result.Free} free plots") + bought);
            else if (result.Planted == 0) ShowNotice($"No {result.ShortOf ?? "seeds"} in your bank: buy some with the button next to this one");
            else ShowNotice($"Planted {result.Planted} of {result.Free} free plots: out of {result.ShortOf ?? "seeds"}{bought}");
            RefreshFarmingPlots();
        }

        // ---- A better crop on plots that are growing already ----

        private void OnNextCropButton(int index)
        {
            if (farming == null) return;
            if (farming.NextCrop(index) == null) { ChangeAfterHarvest(new[] { index }); return; }
            farming.SetNextCrop(index, null);
            RefreshFarmingPlots();
        }

        private void ChangeAfterHarvest(IReadOnlyList<int> plots)
        {
            if (farming == null || currentSession == null || plots.Count == 0) return;
            string crop = farming.BestCropFor(playerSkills.GetLevel("farming"))?.DisplayName;
            var result = currentSession.ChangeAfterHarvest(plots);
            string bought = result.SeedsBought > 0 ? $". {result.SeedsBought:N0} seeds bought for {result.GoldSpent:N0} gold" : "";
            ShowNotice(result.Planted == 0 ? $"You need {result.ShortOf ?? "seeds"} for that, and the gold for them is missing"
                : result.Planted == 1 ? $"{crop} comes after this harvest{bought}"
                : $"{crop} comes on {result.Planted} plots after their harvest{bought}");
            RefreshFarmingPlots();
        }

        // " · 40 gold" when the seeds for this have to be bought first.
        private string SeedCostText(FarmingCropDefinition crop, int plots) =>
            currentSession?.SeedsMissing(crop, plots + currentSession.PlotsChangingTo(crop)) is { packs: > 0 } missing ? $" · {missing.gold:N0} gold" : "";

        private static string TimesText(double times) => times >= 10 ? $"{times:0} times" : $"{times:0.#} times";

        // Asked now and then: a plot that opened while farming in the background is told once, with the way to it.
        private void TellNewPlots()
        {
            if (farming == null || farming.PlotsTold >= farming.UnlockedPlotCount) return;
            var plots = farming.TakeNewPlots();
            if (plots.Count == 0) return;
            string text = plots.Count == 1 ? $"Plot {plots[0] + 1} is open and still empty." : $"{plots.Count} plots are open and still empty.";
            ShowContentToast(database?.Get("farming")?.Icon, plots.Count == 1 ? "A new farm plot" : "New farm plots", text + " Click to plant.", () => Select(database.Get("farming")));
            notifications.AddEvent(text, DateTime.Now);
        }

        /// <summary>The seed packs that cover the empty plots with the best crop, as many as the gold allows (at least one).</summary>
        private (ShopOffer offer, int packs, long gold) SeedPurchase(FarmingCropDefinition best)
        {
            var offer = currentSession?.SeedOffer(best);
            if (offer == null) return default;
            int price = currentSession.ShopPrice(offer.GoldCost);
            int wanted = PassiveFarming.PacksToCover(Math.Max(1, farming.FreePlotCount), inventory.Count(best.SeedItem.Id), offer.UnitsPerPurchase);
            int affordable = price <= 0 ? wanted : (int)Math.Min(wanted, Math.Max(1, currentSession.Gold / price));
            return (offer, affordable, (long)price * affordable);
        }

        private void BuySeedsForBestCrop()
        {
            var best = farming?.BestCropFor(playerSkills.GetLevel("farming"));
            var (offer, packs, gold) = SeedPurchase(best);
            if (offer == null) return;
            if (!currentSession.BuyShopOffer(offer.Item.Id, packs, database))
            {
                ShowNotice(currentSession.Gold < gold ? "You do not have the gold for these seeds" : "Your bank is full: make room for the seeds");
                return;
            }
            ShowNotice($"Bought {offer.UnitsPerPurchase * packs} {offer.Item.DisplayName} for {gold:N0} gold");
            // The empty plots now start on the crop that was just bought.
            foreach (var (index, card) in farmPlotCards)
            {
                int at = card.Crops.FindIndex(c => c.Id == best.Id);
                if (at >= 0 && string.IsNullOrEmpty(farming.GetPlot(index).cropId)) SetCropChoice(card, at);
            }
            RefreshFarmingPlots();
        }

        private void RefreshFarmingTools()
        {
            if (farmingTools == null) return;
            int free = farming.FreePlotCount;
            var best = farming.BestCropFor(playerSkills.GetLevel("farming"));
            int forBest = 0;
            for (int i = 0; i < farming.UnlockedPlotCount; i++) if (string.IsNullOrEmpty(farming.GetPlot(i).cropId) && ChosenCrop(i) == null) forBest++;
            string plots = free == 1 ? "Plant the free plot" : $"Plant all {free} free plots";
            plantAllButton.text = free == 0 ? "All plots planted" : forBest > 0 && best != null ? $"{plots}: {best.DisplayName}{SeedCostText(best, forBest)}" : plots;
            plantAllButton.SetEnabled(free > 0);
            plantAllButton.tooltip = "Plants the best crop you can grow, or the one you picked for a plot. Missing seeds are bought in the shop. With too little gold it plants the best crop you have seeds for.";
            var behind = farming.PlotsBehind();
            SetDisplay(changeAllButton, behind.Count > 1);
            if (behind.Count > 1)
            {
                changeAllButton.text = $"{best.DisplayName} on {behind.Count} plots after their harvest{SeedCostText(best, behind.Count)}";
                changeAllButton.tooltip = $"What grows now is harvested first. Then {best.DisplayName} is planted there. Missing seeds are bought in the shop.";
            }
            var (offer, packs, gold) = SeedPurchase(best);
            bool sold = offer != null;
            buySeedsButton.style.display = sold ? DisplayStyle.Flex : DisplayStyle.None;
            if (!sold) return;
            buySeedsButton.text = $"Buy {offer.UnitsPerPurchase * packs} {best.SeedItem.DisplayName}, {gold:N0} gold";
            bool bankRoom = inventory.CanAdd(best.SeedItem.Id);
            buySeedsButton.SetEnabled(currentSession.Gold >= gold && bankRoom);
            buySeedsButton.tooltip = !bankRoom ? "Your bank is full. Sell something first."
                : GoldShort(gold) ?? $"{best.DisplayName} is the best crop you can grow now. The shop's own price.";
        }

        // ---- Growth you can see ----

        /// <summary>The two young stages look the same for every crop: a sprout, then a leafy plant. The last one is the crop itself, still small and pale.</summary>
        private static readonly string[] StagePictures = { "Pachari/Farm/crop_sprout", "Pachari/Farm/crop_young" };
        private static readonly Color GrownTint = new(0.9f, 0.96f, 0.8f);
        private const float GrownScale = 0.8f;

        /// <summary>Sets the picture of a planted crop from its progress: sprout, young plant, small crop, and the whole crop when ripe.</summary>
        private void ShowGrowth(FarmingPlotCard card, bool planted, bool ready, float progress)
        {
            int stage = !planted || ready ? 3 : PassiveFarming.GrowthStage(progress);
            if (stage < StagePictures.Length && Resources.Load<Texture2D>(StagePictures[stage]) is { } young) card.ArtImage.image = young;
            float scale = stage == 2 ? GrownScale : 1f;
            card.BaseScale = scale;
            card.ArtImage.tintColor = stage == 2 ? GrownTint : Color.white;
            card.ArtImage.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            // A crop that has just been harvested and sown again pops once; a ripe one (the bank is full) keeps bobbing.
            if (planted && !ready && card.LastProgress > 0.8f && progress < 0.3f) card.BounceUntil = Time.unscaledTime + 0.7f;
            card.LastProgress = planted ? progress : 0f;
            card.Ripe = planted && ready;
            if (!card.Animating) card.ArtImage.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void AnimateFarmingCrops()
        {
            if (!IsFarmingShown) return;
            float now = Time.unscaledTime;
            foreach (var card in farmPlotCards.Values)
            {
                bool popping = now < card.BounceUntil;
                if (!card.Ripe && !popping)
                {
                    if (card.Animating) { card.Animating = false; card.ArtImage.style.scale = new Scale(new Vector3(card.BaseScale, card.BaseScale, 1f)); }
                    continue;
                }
                card.Animating = true;
                float lift = popping ? Mathf.Sin(Mathf.PI * (1f - (card.BounceUntil - now) / 0.7f)) * 0.2f : Mathf.Abs(Mathf.Sin(now * 3.2f)) * 0.07f;
                float s = card.BaseScale * (1f + lift);
                card.ArtImage.style.scale = new Scale(new Vector3(s, s, 1f));
            }
        }

        private readonly Dictionary<int, FarmingPlotCard> farmPlotCards = new();

        private void OnFarmPlotButton(int index, FarmingPlotCard card)
        {
            var plot = farming.GetPlot(index);
            if (!string.IsNullOrEmpty(plot.cropId))
            {
                // Clearing throws the crop away, so it takes a second click.
                if (Time.unscaledTime > card.ClearAskedUntil)
                {
                    card.ClearAskedUntil = Time.unscaledTime + 5f;
                    RefreshFarmingPlots();
                    return;
                }
                card.ClearAskedUntil = 0;
                farming.ClearPlot(index);
                return;
            }
            if (card.NeedsSeeds) { OpenShopAt(new SearchEntry { Extra = "farming", Name = card.Crops[card.Crop.index].SeedItem.DisplayName }); return; }
            if (card.Crops.Count == 0 || card.Crop.index < 0 || card.Crop.index >= card.Crops.Count) return;
            if (!farming.TryPlant(index, card.Crops[card.Crop.index].Id, CropTimeUtc))
                ShowNotice("You need the selected seeds in your bank to plant this plot");
            RefreshFarmingPlots();
        }

        private void RefreshFarmingPlots()
        {
            if (farming == null || inventory == null || farmPlotCards.Count == 0) return;
            int level = playerSkills.GetLevel("farming");
            int unlockedPlots = farming.UnlockedPlotCount;
            if (farmingOverview != null) farmingOverview.text = $"{unlockedPlots} of {farming.PlotCount} plots open";
            // The crops on offer are the same for every plot: worked out once per refresh (this
            // runs every second while the farming page is open), not once per plot.
            var crops = farming.Crops.Where(c => c != null && c.RequiredLevel <= level && c.SeedItem != null && c.ProduceItem != null).ToList();
            var cropOptions = crops.Select(c => $"{c.DisplayName} · {GrowthText(c)}").ToList();
            if (cropOptions.Count == 0) cropOptions.Add("No crops unlocked");
            RefreshFarmingTools();
            foreach (var (index, card) in farmPlotCards)
            {
                bool unlocked = index < unlockedPlots;
                var plot = farming.GetPlot(index);
                card.Root.EnableInClassList("farm-plot--locked", !unlocked);
                bool planted = !string.IsNullOrEmpty(plot.cropId);
                long remainingTicks = planted ? plot.nextHarvestUtcTicks - CropTimeUtc.Ticks : 0;
                bool ready = planted && remainingTicks <= 0;
                var timeLeft = planted ? currentSession?.TimeUntilRipe(index, CropTimeUtc) ?? TimeSpan.FromTicks(remainingTicks) : TimeSpan.Zero;
                double growthRate = currentSession?.CropGrowthRate ?? 1;
                card.Root.EnableInClassList("farm-plot--planted", unlocked && planted);
                card.Root.EnableInClassList("farm-plot--ripe", unlocked && ready);
                card.State.text = !unlocked ? "LOCKED" : ready ? "RIPE" : planted ? "GROWING" : "EMPTY";
                card.State.EnableInClassList("farm-plot__state--locked", !unlocked);
                card.State.EnableInClassList("farm-plot__state--ready", unlocked && ready);
                card.Heading.text = $"Plot {index + 1}";
                card.Crops = crops;
                if (!cropOptions.SequenceEqual(card.Crop.choices))
                {
                    card.Crop.choices = new List<string>(cropOptions);
                    // Starts on the best crop there are seeds for.
                    SetCropChoice(card, PassiveFarming.BestCropIndex(crops, c => inventory.Count(c.SeedItem.Id)));
                }

                var crop = planted ? farming.GetCrop(plot.cropId) : card.Crops.Count > 0 ? card.Crops[Mathf.Clamp(card.Crop.index, 0, card.Crops.Count - 1)] : null;
                // An empty plot is bare soil: no crop picture, so it never looks like Wheat is growing.
                card.Root.EnableInClassList("farm-plot--empty", unlocked && !planted);
                card.ArtName.text = planted ? crop?.DisplayName ?? "Growing" : "";
                card.ArtName.style.display = planted ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtPanel.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtImage.image = unlocked && planted ? crop?.ProduceItem?.Icon : null;
                card.ArtImage.userData = unlocked && planted ? crop?.ProduceItem : null;
                card.Replant.SetValueWithoutNotify(farming.ReplantOn(index));
                card.Replant.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtImage.style.display = card.ArtImage.image != null ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtImage.style.opacity = !unlocked ? 0.22f : planted ? 1f : 0.64f;
                card.GrowthCaption.parent.style.display = planted ? DisplayStyle.Flex : DisplayStyle.None; // only while there is something to wait for
                card.GrowthCaption.text = ready ? "Ready" : growthRate > 1 ? $"Surge: {growthRate:0.0#} times as fast. Ready in" : "Ready in";
                card.GrowthTime.text = ready ? "" : FormatDuration(timeLeft);
                card.NeedsSeeds = false;
                if (planted) card.Chosen = false; // a pick by hand is for one planting
                var comes = unlocked && planted ? farming.NextCrop(index) : null;
                var better = comes == null && unlocked && planted ? farming.BetterCropFor(index) : null;
                SetDisplay(card.Next, comes != null || better != null);
                card.Supplies.EnableInClassList("farm-plot__supplies--better", comes != null || better != null);
                card.Next.text = comes != null ? $"Keep {crop?.DisplayName}" : better != null ? $"{better.DisplayName} after this harvest{SeedCostText(better, 1)}" : "";
                card.Plant.EnableInClassList("button--primary", !planted);
                if (!planted) card.ClearAskedUntil = 0;
                float progress = planted
                    ? ready ? 1f : 1f - Mathf.Clamp01((float)remainingTicks / Math.Max(1, plot.growthDurationTicks))
                    : 0f;
                card.ProgressFill.style.width = Length.Percent(progress * 100f);
                ShowGrowth(card, unlocked && planted, ready, progress);
                card.ProgressFill.EnableInClassList("farm-plot__progress-fill--ripe", ready);
                card.ProgressTrack.style.visibility = unlocked && planted ? Visibility.Visible : Visibility.Hidden; // only while something grows
                card.Crop.style.display = unlocked && !planted ? DisplayStyle.Flex : DisplayStyle.None;
                card.Plant.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (!unlocked)
                {
                    card.Status.text = $"Opens at Farming level {farming.UnlockLevelFor(index)}";
                    card.Supplies.text = "";
                    card.Plant.text = "Locked";
                    card.Plant.SetEnabled(false);
                }
                else if (planted && crop != null)
                {
                    if (remainingTicks > 0)
                    {
                        card.Status.text = GivesText(crop);
                        card.Supplies.text = comes != null
                            ? inventory.Count(comes.SeedItem.Id) > 0 ? $"{comes.DisplayName} comes after this harvest." : $"{comes.DisplayName} comes next, but you have no {comes.SeedItem.DisplayName}."
                            : better != null ? $"{better.DisplayName} can grow here now: {TimesText(PassiveFarming.XpTimes(better, crop))} the XP." : "";
                    }
                    else
                    {
                        bool canCollect = inventory.CanAdd(crop.ProduceItem.Id) && (crop.SeedReturn <= 0 || inventory.CanAdd(crop.SeedItem.Id));
                        card.Status.text = canCollect ? "It goes into your bank by itself." : "Your bank is full. Make room and it is collected.";
                        card.Supplies.text = "";
                    }
                    card.Plant.text = Time.unscaledTime < card.ClearAskedUntil ? "Click again: the crop is lost" : "Clear plot";
                    card.Plant.SetEnabled(true);
                }
                else
                {
                    long seedCount = crop?.SeedItem != null ? inventory.Count(crop.SeedItem.Id) : 0;
                    card.Status.text = crop == null ? "No crops unlocked yet." : $"{GivesText(crop)} every {GrowthText(crop)}";
                    card.Supplies.text = crop == null ? "" : $"You have {seedCount:N0} {crop.SeedItem.DisplayName}." + (crop.SeedReturn > 0 ? " A harvest gives the seed back." : "");
                    card.NeedsSeeds = crop != null && seedCount == 0;
                    card.Plant.text = card.NeedsSeeds ? "Get seeds in the Shop" : "Plant";
                    card.Plant.SetEnabled(crop != null);
                }
            }
        }

        private static string GrowthText(FarmingCropDefinition crop) => crop.GrowthHours < 1 ? $"{crop.GrowthHours * 60:0} min" : crop.GrowthHours == 1 ? "1 hour" : $"{crop.GrowthHours:0.#} hours";
        private static string GivesText(FarmingCropDefinition crop) => $"Gives {crop.HarvestQuantity} {crop.ProduceItem.DisplayName} and {crop.Xp:N0} XP";

        private bool IsFarmingShown => selected != null && selected.Id == "farming";

        private void OnFarmingChanged()
        {
            if (!IsFarmingShown) return;
            RefreshFarmingPlots();
            QueueForecastRefresh();
        }
    }
}
