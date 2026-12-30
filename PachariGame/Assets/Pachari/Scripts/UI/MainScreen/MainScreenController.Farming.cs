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
                ItemHover.MarkRow(card.Root, () => cropArt.userData as ItemDefinition, cropArt);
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
                card.Crop.RegisterValueChangedCallback(_ => { card.Chosen = true; card.CropPicture.image = card.Picked?.Icon; }); // the page itself sets it without this
                card.Crop.Q(className: "unity-base-field__input").Insert(0, card.CropPicture = ItemChip.Picture(null));
                card.CropPicture.RemoveFromClassList("item-chip__picture--gold");
                RegisterItemTooltip(card.Crop, () => card.Picked);
                card.Plant = new Button(() => OnFarmPlotButton(plotIndex, card));
                card.Plant.AddToClassList("button");
                card.Plant.AddToClassList("button--primary");
                card.Plant.AddToClassList("farm-plot__button");
                card.Root.Add(card.Header);
                card.Root.Add(card.ArtPanel);
                card.Root.Add(growthRow);
                card.Root.Add(card.Status);
                card.Root.Add(card.Supplies);
                card.Root.Add(card.Crop);
                card.Root.Add(card.Plant);
                card.Root.Add(card.ProgressTrack); // at the bottom of the card, like the bar of every action
                farmingPlotList.Add(card.Root);
                farmPlotCards[i] = card;
            }
            MakeBeds();
            RefreshFarmingPlots();
        }

        // ---- The two buttons above the plots: harvest everything, and plant everything ----

        private VisualElement farmingTools;
        private IVisualElementScheduledItem farmingAnimation;
        private Button harvestAllButton, plantAllButton;

        private void BuildFarmingTools()
        {
            if (farmingTools?.parent != null || farmingPanel == null) return;
            farmingTools = new VisualElement();
            farmingTools.AddToClassList("farm-tools");
            harvestAllButton = new Button(HarvestAllPlots) { name = "farm-harvest-all" };
            plantAllButton = new Button(PlantAllFreePlots) { name = "farm-plant-all" };
            foreach (var button in new[] { harvestAllButton, plantAllButton })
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

        private void HarvestAllPlots()
        {
            if (farming == null) return;
            ShowNotice(FarmingNotices.Harvest(farming.HarvestAll(CropTimeUtc)));
            RefreshFarmingPlots();
        }

        /// <summary>Plants every empty plot with the best crop, or the one the player picked for it. Missing seeds are bought, and it says so.</summary>
        private void PlantAllFreePlots()
        {
            if (farming == null || currentSession == null) return;
            var result = currentSession.PlantAllPlots(ChosenCrop, CropTimeUtc);
            ShowNotice(FarmingNotices.PlantAll(result));
            RefreshFarmingPlots();
        }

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

        private void RefreshFarmingTools()
        {
            if (farmingTools == null) return;
            int ripe = farming.RipePlots, free = farming.FreePlotCount;
            harvestAllButton.text = ripe == 0 ? "Nothing is ripe yet" : ripe == 1 ? "Harvest the ripe crop" : $"Harvest all {ripe} ripe crops";
            harvestAllButton.SetEnabled(ripe > 0);
            harvestAllButton.EnableInClassList("button--primary", ripe > 0);
            harvestAllButton.tooltip = "Brings every ripe crop into your bank. The plots are empty after that.";
            var plan = currentSession.PlanPlanting(Enumerable.Range(0, farming.PlotCount), ChosenCrop, out _);
            long gold = plan.Sum(p => p.Gold);
            var kinds = plan.Select(p => p.Crop.DisplayName).Distinct().ToList();
            plantAllButton.text = free == 0 ? "All plots planted" : (free == 1 ? "Plant the free plot" : $"Plant all {free} free plots") + (kinds.Count == 1 ? $": {kinds[0]}" : "") + (gold > 0 ? $" · {gold:N0} gold" : "");
            plantAllButton.SetEnabled(free > 0);
            plantAllButton.EnableInClassList("button--primary", free > 0 && ripe == 0);
            plantAllButton.tooltip = "Plants the best crop you can grow, or the one you picked for a plot. Missing seeds are bought in the shop. With too little gold it plants the next best crop.";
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
            card.BaseScale = card.Row != null ? 1f : scale;
            card.ArtImage.tintColor = stage == 2 ? GrownTint : Color.white;
            ShowBed(card, planted, ready, stage);
            var moves = card.Row ?? card.ArtImage;
            moves.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            // A ripe crop keeps bobbing until it is harvested.
            card.Ripe = planted && ready;
            if (!card.Animating) moves.style.scale = card.Row != null ? new Scale(Vector3.one) : new Scale(new Vector3(scale, scale, 1f));
        }

        private void AnimateFarmingCrops()
        {
            if (!IsFarmingShown) return;
            float now = Time.unscaledTime;
            foreach (var card in farmPlotCards.Values)
            {
                if (!card.Ripe && !card.Animating) continue;
                card.Animating = card.Ripe;
                float s = card.BaseScale * (card.Ripe ? 1f + Mathf.Abs(Mathf.Sin(now * 3.2f)) * 0.07f : 1f);
                (card.Row ?? card.ArtImage).style.scale = new Scale(new Vector3(card.Row != null ? 1f : s, card.Row != null ? 1f + (s - 1f) * .4f : s, 1f));
            }
        }

        private readonly Dictionary<int, FarmingPlotCard> farmPlotCards = new();

        private void OnFarmPlotButton(int index, FarmingPlotCard card)
        {
            // The second click of a double click on "Harvest" must not plant at once.
            if (Time.unscaledTime < card.HarvestedAt + 0.5f) return;
            var plot = farming.GetPlot(index);
            if (farming.IsRipe(index, CropTimeUtc))
            {
                var result = farming.Harvest(index, CropTimeUtc);
                if (result.Harvested > 0) card.HarvestedAt = Time.unscaledTime;
                ShowNotice(FarmingNotices.Harvest(result));
                RefreshFarmingPlots();
                return;
            }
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
            if (card.Picked == null || currentSession == null) return;
            string crop = card.Crops[card.Crop.index].Id;
            ShowNotice(FarmingNotices.PlantAll(currentSession.Plant(new[] { index }, _ => crop, CropTimeUtc)));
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
            int next = phoneLayout || crops.Count == 0 ? -1 : SeedToPlant(crops);
            if (!phoneLayout)
                foreach (var (index, card) in farmPlotCards)
                    if (index < unlockedPlots && string.IsNullOrEmpty(farming.GetPlot(index).cropId) && next >= 0)
                    {
                        if (!cropOptions.SequenceEqual(card.Crop.choices)) card.Crop.choices = new List<string>(cropOptions);
                        card.Crops = crops;
                        SetCropChoice(card, next);
                        card.Chosen = chosenSeed != null;
                    }
            RefreshFarmingTools();
            if (!phoneLayout) RefreshSeeds(crops, next);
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
                    card.Chosen = false;
                }
                // Until the player picks one, an empty plot offers what "plant all" would plant there.
                if (!card.Chosen && !planted && unlocked)
                {
                    var offered = currentSession?.PlanPlanting(new[] { index }, null, out _).Select(p => p.Crop).FirstOrDefault();
                    int choice = Mathf.Max(0, crops.IndexOf(offered));
                    if (card.Crop.index != choice) SetCropChoice(card, choice);
                }

                var crop = planted ? farming.GetCrop(plot.cropId) : card.Crops.Count > 0 ? card.Crops[Mathf.Clamp(card.Crop.index, 0, card.Crops.Count - 1)] : null;
                card.CropPicture.image = card.Picked?.Icon;
                // An empty plot is bare soil: no crop picture, so it never looks like Wheat is growing.
                card.Root.EnableInClassList("farm-plot--empty", unlocked && !planted);
                card.ArtName.text = planted ? crop?.DisplayName ?? "Growing" : "";
                card.ArtName.style.display = planted && card.Row == null ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtPanel.style.display = unlocked || card.Row != null ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtImage.image = unlocked && planted ? crop?.ProduceItem?.Icon : null;
                card.ArtImage.userData = unlocked && planted ? crop?.ProduceItem : null;
                card.ArtImage.style.display = card.ArtImage.image != null ? DisplayStyle.Flex : DisplayStyle.None;
                card.ArtImage.style.opacity = !unlocked ? 0.22f : planted ? 1f : 0.64f;
                card.GrowthCaption.parent.style.display = planted ? DisplayStyle.Flex : DisplayStyle.None; // only while there is something to wait for
                card.GrowthCaption.text = ready ? "Ripe" : growthRate > 1 ? $"Surge: {growthRate:0.0#} times as fast. Ready in" : "Ready in";
                card.GrowthTime.text = ready ? "" : FormatDuration(timeLeft);
                if (planted) card.Chosen = false; // a pick by hand is for one planting
                card.Plant.EnableInClassList("button--primary", !planted || ready);
                if (!planted || ready) card.ClearAskedUntil = 0;
                float progress = planted
                    ? ready ? 1f : 1f - Mathf.Clamp01((float)remainingTicks / Math.Max(1, plot.growthDurationTicks))
                    : 0f;
                card.ProgressFill.style.width = Length.Percent(progress * 100f);
                card.CropId = planted ? plot.cropId : null;
                ShowGrowth(card, unlocked && planted, ready, progress);
                card.ProgressFill.EnableInClassList("farm-plot__progress-fill--ripe", ready);
                card.ProgressTrack.style.visibility = unlocked && planted ? Visibility.Visible : Visibility.Hidden; // only while something grows
                card.Crop.style.display = unlocked && !planted && card.Row == null ? DisplayStyle.Flex : DisplayStyle.None;
                card.Plant.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (card.Row != null && planted)
                {
                    // Under the bed stands what grows there and how long it still takes.
                    card.GrowthCaption.text = crop?.DisplayName ?? "";
                    card.GrowthTime.text = ready ? "ripe" : FormatDuration(timeLeft);
                    card.GrowthCaption.parent.tooltip = !ready && growthRate > 1 ? $"A surge lets it grow {growthRate:0.0#} times as fast" : "";
                }
                if (!unlocked)
                {
                    card.Status.text = card.Row != null ? $"Level {farming.UnlockLevelFor(index)}" : $"Opens at Farming level {farming.UnlockLevelFor(index)}";
                    card.Status.tooltip = $"{(card.Row != null ? "Requires" : "Opens at")} Farming level {farming.UnlockLevelFor(index)}";
                    card.Supplies.text = "";
                    card.Plant.text = "Locked";
                    card.Plant.SetEnabled(false);
                }
                else if (planted && crop != null)
                {
                    card.Status.text = GivesText(crop);
                    bool hasRoom = inventory.CanAdd(crop.ProduceItem.Id);
                    card.Supplies.text = !ready ? "" : hasRoom ? card.Row != null ? "" : "It waits here for you." : "Your bank is full. The crop waits here until you make room.";
                    card.Plant.text = ready ? "Harvest" : Time.unscaledTime < card.ClearAskedUntil ? "Click again: the crop is lost" : "Clear plot";
                    card.Plant.tooltip = "";
                    card.Plant.SetEnabled(!ready || hasRoom);
                }
                else
                {
                    long seeds = crop?.SeedItem != null ? inventory.Count(crop.SeedItem.Id) : 0;
                    card.Status.text = crop == null ? "No crops unlocked yet." : $"{GivesText(crop)} after {GrowthText(crop)}";
                    card.Supplies.text = crop == null ? "" : $"Needs {PassiveFarming.SeedsPerPlot} {crop.SeedItem.DisplayName}. You have {seeds:N0}.";
                    var plan = crop == null || currentSession == null ? default : currentSession.PlanPlanting(new[] { index }, _ => crop.Id, out _).FirstOrDefault();
                    long price = currentSession?.SeedOffer(crop) is { } offer ? currentSession.ShopPrice(offer.GoldCost) : 0;
                    card.Plant.text = plan.IsGift ? "Plant · free" : seeds >= PassiveFarming.SeedsPerPlot ? "Plant" : $"Plant · {price:N0} gold";
                    card.Plant.tooltip = plan.IsGift ? "You have no seeds and no gold, so this wheat is free." : plan.Crop == null ? GoldShort(price) ?? "" : seeds >= PassiveFarming.SeedsPerPlot ? "" : "The missing seeds are bought in the shop.";
                    card.Plant.SetEnabled(plan.Crop != null);
                }
                if (card.Row == null || !unlocked) continue;
                if (crop != null) card.Status.text = $"{crop.HarvestQuantity} {crop.ProduceItem.DisplayName}, {crop.Xp:N0} XP";
                if (!planted)
                {
                    card.Plant.tooltip = card.Plant.tooltip.Length > 0 ? card.Plant.tooltip : card.Supplies.text;
                    card.Supplies.text = "";
                }
            }
        }

        private static string GrowthText(FarmingCropDefinition crop) => crop.GrowthHours < 1 ? $"{crop.GrowthHours * 60:0} min" : crop.GrowthHours == 1 ? "1 hour" : $"{crop.GrowthHours:0.#} hours";
        private static string GivesText(FarmingCropDefinition crop) => $"Gives {crop.HarvestQuantity} {crop.ProduceItem.DisplayName} and {crop.Xp:N0} XP";

        private bool IsFarmingShown => selected != null && selected.Id == "farming";

        private void OnFarmingChanged()
        {
            RefreshReadyDot("farming");
            if (!IsFarmingShown) return;
            RefreshFarmingPlots();
            QueueForecastRefresh();
        }
    }
}
