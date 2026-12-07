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
        private void BuildFarmingPlots()
        {
            farmingPlotList.Clear();
            farmPlotCards.Clear();
            if (farming == null || inventory == null) return;
            for (int i = 0; i < farming.PlotCount; i++)
            {
                int plotIndex = i;
                var card = new FarmingPlotCard { Root = new VisualElement() };
                card.Root.AddToClassList("farm-plot");
                card.Heading = new Label();
                card.Heading.AddToClassList("farm-plot__heading");
                card.Status = new Label();
                card.Status.AddToClassList("farm-plot__status");
                card.Supplies = new Label();
                card.Supplies.AddToClassList("farm-plot__supplies");
                card.Crop = new DropdownField();
                card.Crop.AddToClassList("farm-plot__crop");
                card.Plant = new Button(() => OnFarmPlotButton(plotIndex, card));
                card.Plant.AddToClassList("button");
                card.Plant.AddToClassList("button--primary");
                card.Plant.AddToClassList("farm-plot__button");
                card.Root.Add(card.Heading);
                card.Root.Add(card.Status);
                card.Root.Add(card.Supplies);
                card.Root.Add(card.Crop);
                card.Root.Add(card.Plant);
                farmingPlotList.Add(card.Root);
                farmPlotCards[i] = card;
            }
            RefreshFarmingPlots();
        }

        private readonly Dictionary<int, FarmingPlotCard> farmPlotCards = new();

        private void OnFarmPlotButton(int index, FarmingPlotCard card)
        {
            var plot = farming.GetPlot(index);
            if (!string.IsNullOrEmpty(plot.cropId))
            {
                farming.ClearPlot(index);
                return;
            }
            if (card.Crops.Count == 0 || card.Crop.index < 0 || card.Crop.index >= card.Crops.Count) return;
            if (!farming.TryPlant(index, card.Crops[card.Crop.index].Id, DateTime.UtcNow))
                statusText.text = "You need the selected seeds in your bank to plant this plot";
            RefreshFarmingPlots();
        }

        private void RefreshFarmingPlots()
        {
            if (farming == null || inventory == null || farmPlotCards.Count == 0) return;
            int level = playerSkills.GetLevel("farming");
            int unlockedPlots = farming.UnlockedPlotCount;
            // The crops on offer are the same for every plot: worked out once per refresh (this
            // runs every second while the farming page is open), not once per plot.
            var crops = farming.Crops.Where(c => c != null && c.RequiredLevel <= level && c.SeedItem != null && c.ProduceItem != null).ToList();
            var cropOptions = crops.Select(c => $"{c.DisplayName} · {c.GrowthHours:0.#}h").ToList();
            if (cropOptions.Count == 0) cropOptions.Add("No crops unlocked");
            foreach (var (index, card) in farmPlotCards)
            {
                bool unlocked = index < unlockedPlots;
                var plot = farming.GetPlot(index);
                card.Root.EnableInClassList("farm-plot--locked", !unlocked);
                card.Heading.text = unlocked ? $"Plot {index + 1}" : $"Plot {index + 1} · unlocks at level {farming.UnlockLevelFor(index)}";
                card.Crops = crops;
                if (!cropOptions.SequenceEqual(card.Crop.choices))
                {
                    card.Crop.choices = new List<string>(cropOptions);
                    card.Crop.index = 0;
                }

                bool planted = !string.IsNullOrEmpty(plot.cropId);
                var crop = planted ? farming.GetCrop(plot.cropId) : card.Crops.Count > 0 ? card.Crops[Mathf.Clamp(card.Crop.index, 0, card.Crops.Count - 1)] : null;
                card.Crop.style.display = unlocked && !planted ? DisplayStyle.Flex : DisplayStyle.None;
                card.Plant.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (!unlocked)
                {
                    card.Status.text = "Reach the farming level shown above to unlock this plot.";
                    card.Supplies.text = "";
                    card.Plant.text = "Locked";
                    card.Plant.SetEnabled(false);
                }
                else if (planted && crop != null)
                {
                    long remainingTicks = plot.nextHarvestUtcTicks - DateTime.UtcNow.Ticks;
                    if (remainingTicks > 0)
                    {
                        card.Status.text = $"Growing · ready in {FormatDuration(TimeSpan.FromTicks(remainingTicks))}";
                        card.Supplies.text = $"Harvest: {crop.HarvestQuantity} {crop.ProduceItem.DisplayName} · +{crop.Xp} Farming XP";
                    }
                    else
                    {
                        bool canCollect = inventory.CanAdd(crop.ProduceItem.Id) && (crop.SeedReturn <= 0 || inventory.CanAdd(crop.SeedItem.Id));
                        card.Status.text = canCollect ? "Ready · collecting automatically" : "Ready · make room in your bank to collect";
                        card.Supplies.text = $"Returns {crop.SeedReturn} seed per harvest so this plot keeps growing.";
                    }
                    card.Plant.text = "Clear plot";
                    card.Plant.SetEnabled(true);
                }
                else
                {
                    long seedCount = crop?.SeedItem != null ? inventory.Count(crop.SeedItem.Id) : 0;
                    card.Status.text = crop == null ? "No crops unlocked yet." : $"Empty · {crop.GrowthHours:0.#} hour{(crop.GrowthHours == 1 ? "" : "s")} per harvest";
                    card.Supplies.text = crop == null ? "" : $"{crop.SeedItem.DisplayName}: {seedCount:N0} · a seed is returned on each harvest";
                    card.Plant.text = seedCount > 0 ? "Plant" : "Need seeds";
                    card.Plant.SetEnabled(crop != null && seedCount > 0);
                }
            }
        }

        private bool IsFarmingShown => selected != null && selected.Id == "farming";

        private void OnFarmingChanged()
        {
            if (!IsFarmingShown) return;
            RefreshFarmingPlots();
            QueueForecastRefresh();
        }
    }
}
