using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The field on a computer: every plot is a bed with its crop standing in it, and the seeds lie on one shelf below. What is chosen there is planted next,
    /// in one bed or in all of them. A phone keeps a list to choose from in every plot.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class SeedSack
        {
            public FarmingCropDefinition Crop;
            public Button Root;
            public Label Count, Name, Time;
            public Image Picture;
        }

        private VisualElement farmSeeds;
        private readonly List<SeedSack> seedSacks = new();
        private string chosenSeed; // null: the best one, as "plant all" would take it

        private void MakeBeds()
        {
            farmSeeds?.RemoveFromHierarchy();
            farmSeeds = null;
            seedSacks.Clear();
            if (phoneLayout || farmingPanel == null) return;
            foreach (var card in farmPlotCards.Values)
            {
                card.Root.AddToClassList("farm-bed");
                card.Row = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                card.Row.AddToClassList("farm-bed__picture");
                card.ArtPanel.Insert(0, card.Row);
                card.Root.Insert(card.Root.IndexOf(card.GrowthCaption.parent) + 1, card.ProgressTrack);
            }
            farmingPanel.Add(farmSeeds = Div("farm-seeds"));
            SoftShade.Behind(farmSeeds);
            foreach (var crop in farming.Crops.Where(c => c?.SeedItem != null && c.ProduceItem != null).OrderBy(c => c.RequiredLevel))
            {
                var sack = new SeedSack { Crop = crop };
                sack.Root = new Button(() => { chosenSeed = crop.Id; RefreshFarmingPlots(); }) { name = "farm-seed-" + crop.Id };
                sack.Root.AddToClassList("farm-seed");
                sack.Picture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                sack.Picture.AddToClassList("farm-seed__picture");
                GearPicture.ShowSmall(sack.Picture, crop.SeedItem.Icon);
                sack.Root.Add(sack.Picture);
                sack.Root.Add(sack.Count = Still(Words("", "farm-seed__count")));
                sack.Root.Add(sack.Name = Still(Words("", "farm-seed__name")));
                sack.Root.Add(sack.Time = Still(Words("", "farm-seed__time")));
                ItemHover.MarkRow(sack.Root, () => sack.Root.enabledSelf ? crop.ProduceItem : null, sack.Picture, sack.Name);
                farmSeeds.Add(sack.Root);
                seedSacks.Add(sack);
            }
        }

        /// <summary>The seed that is planted next: the chosen one, or the best the player can grow and pay for.</summary>
        private int SeedToPlant(List<FarmingCropDefinition> crops)
        {
            int chosen = crops.FindIndex(c => c.Id == chosenSeed);
            if (chosen >= 0) return chosen;
            int free = Enumerable.Range(0, farming.UnlockedPlotCount).FirstOrDefault(i => string.IsNullOrEmpty(farming.GetPlot(i).cropId));
            var offered = currentSession?.PlanPlanting(new[] { free }, null, out _).Select(p => p.Crop).FirstOrDefault();
            return offered != null ? crops.IndexOf(offered) : crops.Count - 1;
        }

        private void RefreshSeeds(List<FarmingCropDefinition> open, int next)
        {
            foreach (var sack in seedSacks)
            {
                var crop = sack.Crop;
                bool known = open.Contains(crop);
                sack.Root.EnableInClassList("farm-seed--closed", !known);
                sack.Root.EnableInClassList("farm-seed--chosen", next >= 0 && next < open.Count && open[next] == crop);
                sack.Count.text = known ? $"{inventory.Count(crop.SeedItem.Id):N0}" : "";
                sack.Name.text = known ? crop.DisplayName : $"Level {crop.RequiredLevel}";
                sack.Time.text = known ? GrowthText(crop) : "";
                sack.Root.tooltip = known ? $"{GivesText(crop)} after {GrowthText(crop)}. A plot takes {PassiveFarming.SeedsPerPlot} seeds, and what you lack is bought in the shop."
                    : $"Requires Farming level {crop.RequiredLevel}";
                sack.Root.SetEnabled(known);
            }
        }

        internal const string BedFolder = "Pachari/Farm/bed_";

        /// <summary>The whole bed is one picture: bare soil, the first sprouts, young plants, and at last the ripe crop.</summary>
        internal static string BedPicture(string crop, bool planted, bool ripe, int stage) => BedFolder + (!planted ? "empty" : ripe ? crop : stage == 0 ? "planted" : "half");

        private void ShowBed(FarmingPlotCard card, bool planted, bool ripe, int stage)
        {
            if (card.Row is not Image bed) return;
            string file = BedPicture(card.CropId, planted, ripe, stage);
            if (card.BedShown == file) return;
            card.BedShown = file;
            bed.image = Resources.Load<Texture2D>(file) ?? Resources.Load<Texture2D>(BedFolder + "half");
        }
    }
}
