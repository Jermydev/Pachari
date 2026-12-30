using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Fishing on a computer: small paintings of all waters stand on one shelf, the chosen water is the page itself with the rod in front of it, and what can be
    /// caught there lies on the shelf below, each with its chance. A phone keeps its lists.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement fishingFront, fishingTrack, fishingFill;
        private Label fishingNumbers, fishingWeak;
        private Image fishingRodLarge;
        private readonly List<(SkillAction spot, Button word, Label needs)> fishingSpotWords = new();

        // The edge of the plank is narrow: with larger letters "Willow" has to do.
        private string RodOnShelf(FishingWaterTile water)
        {
            string rod = RodLabel(database?.ToolForTier("fishing", water.Shallows.RequiredToolTier));
            return LettersLarger > .1f && rod.EndsWith(" Rod") ? rod.Substring(0, rod.Length - 4) : rod;
        }

        private void BuildFishingPlace(List<SkillAction> areas)
        {
            fishingPanel.AddToClassList("fishing--place");
            var shelf = Div("water-shelf");
            SoftShade.Behind(shelf);
            fishingWaterTiles.Clear();
            foreach (var group in areas.GroupBy(a => a.WaterName))
            {
                var shallows = group.FirstOrDefault(a => !a.IsDeepSpot) ?? group.First();
                var deep = group.FirstOrDefault(a => a.IsDeepSpot);
                var tile = new Button(() =>
                {
                    if (shallows.IsAhead(playerSkills)) return;
                    ShowFishingSpot(deep != null && CanFishSpot(deep, notify: false) ? deep : shallows);
                });
                tile.AddToClassList("water");
                var picture = Still(Div("water__picture"));
                if (Resources.Load<Texture2D>("Pachari/Frontier/" + shallows.AreaScene) is { } scene) picture.style.backgroundImage = new StyleBackground(scene);
                tile.Add(picture);
                var entry = new FishingWaterTile { Shallows = shallows, Deep = deep, Tile = tile };
                tile.Add(entry.Need = Still(Words("", "water__rod")));
                tile.Add(entry.Name = Still(Words(shallows.WaterName, "water__name")));
                ItemHover.MarkRow(tile, () => shallows.IsAhead(playerSkills) ? null : database?.ToolForTier("fishing", shallows.RequiredToolTier), entry.Need);
                shelf.Add(tile);
                fishingWaterTiles.Add(entry);
            }
            fishingPanel.Add(shelf);

            fishingPanel.Add(fishingFront = Div("water-front"));
            fishingRodLarge = new Image { scaleMode = ScaleMode.ScaleToFit };
            fishingRodLarge.AddToClassList("water-front__rod");
            RegisterItemTooltip(fishingRodLarge, () => fishingRodLarge.userData as ItemDefinition);
            fishingFront.Add(fishingRodLarge);
            var side = Div("water-front__side");
            fishingFront.Add(side);
            SoftShade.Behind(side);
            var line = Div("water-front__line");
            var name = Words(fishingCast.WaterName, "water-front__name");
            name.tooltip = fishingCast.AreaDescription;
            line.Add(name);
            fishingSpotWords.Clear();
            foreach (var spot in areas.Where(a => a.WaterName == fishingCast.WaterName))
            {
                var one = spot;
                var word = new Button(() => { if (!one.IsAhead(playerSkills)) ShowFishingSpot(one); else CanFishSpot(one, notify: true); })
                    { text = spot.IsDeepSpot ? "Deep" : "Shallow", name = spot.IsDeepSpot ? "fishing-deep" : "fishing-shallow" };
                word.AddToClassList("water-spot");
                var pair = Div("water-spot-pair"); // the depth and the rod it needs stay together when the line is full
                line.Add(pair);
                pair.Add(word);
                var needs = Words("", "water-spot__needs");
                pair.Add(needs);
                fishingSpotWords.Add((spot, word, needs));
            }
            side.Add(line);
            side.Add(fishingNumbers = Words("", "water-front__numbers"));
            side.Add(fishingWeak = Words("", "fishing-table__weak"));
            side.Add(fishingTrack = Div("water-front__bar"));
            fishingTrack.Add(fishingFill = Div("water-front__bar-fill"));
            var buttons = Div("water-front__buttons");
            buttons.Add(MakeFishingStart());
            fishingRodPicker = FishingPicker("ROD", out fishingRodPickIcon, out fishingRodPickName, out fishingRodPickSub, OpenRodMenu);
            fishingBaitPicker = FishingPicker("BAIT", out fishingBaitPickIcon, out fishingBaitPickName, out fishingBaitPickSub, OpenBaitMenu);
            RegisterItemTooltip(fishingRodPicker, () => EquippedFishingRod());
            RegisterItemTooltip(fishingBaitPicker, () => EquippedBait());
            buttons.Add(fishingRodPicker);
            buttons.Add(fishingBaitPicker);
            side.Add(buttons);

            fishingPanel.Add(fishingTable = Div("water-catch"));
            fishingMenu = null;
            fishingPanel.RegisterCallback<PointerDownEvent>(CloseFishingMenuOutside, TrickleDown.TrickleDown);
            actionList.Add(fishingPanel);
            RefreshFishingPanel(force: true);
        }

        private void RefreshFishingPlace(ItemDefinition shown, ItemDefinition equipped, ItemDefinition bait, int rodTier, int ownedTier)
        {
            foreach (var water in fishingWaterTiles)
            {
                bool locked = water.Shallows.IsAhead(playerSkills), here = water.Shallows == fishingCast || water.Deep == fishingCast;
                water.Tile.EnableInClassList("water--shown", here);
                water.Tile.EnableInClassList("water--closed", locked);
                water.Tile.EnableInClassList("water--ready", !locked && water.Shallows.RequiredToolTier <= rodTier);
                water.Tile.EnableInClassList("water--owned", !locked && water.Shallows.RequiredToolTier > rodTier && water.Shallows.RequiredToolTier <= ownedTier);
                water.Need.text = locked ? $"Level {water.Shallows.RequiredLevel}" : RodOnShelf(water);
                water.Tile.tooltip = locked ? $"Requires Fishing level {water.Shallows.RequiredLevel}"
                    : $"The shallows need {SuitedRodName(water.Shallows)}" + (water.Deep != null ? $", the deep needs {SuitedRodName(water.Deep)}" : "");
            }
            foreach (var (spot, word, needs) in fishingSpotWords)
            {
                bool ready = spot.RequiredToolTier <= rodTier && !spot.IsAhead(playerSkills);
                word.EnableInClassList("water-spot--on", spot == fishingCast);
                needs.text = ready ? "" : spot.IsAhead(playerSkills) ? $"level {spot.RequiredLevel}" : $"needs {SuitedRodName(spot)}";
                needs.EnableInClassList("water-spot__needs--owned", !ready && spot.RequiredToolTier <= ownedTier);
                SetDisplay(needs, needs.text.Length > 0);
            }
            // With a rod that does not reach this water, the numbers and the catch are those of the rod it needs.
            var rod = shown != null && shown.ToolTier < fishingCast.RequiredToolTier ? database?.ToolForTier("fishing", fishingCast.RequiredToolTier) ?? shown : shown;
            fishingRodLarge.image = (equipped ?? rod)?.Icon;
            fishingRodLarge.userData = equipped;
            fishingRodLarge.EnableInClassList("water-front__rod--none", equipped == null);
            fishingNumbers.text = rod == null ? "" : $"<b>{CatchOdds.ExpectedXp(fishingCast.CatchTableFor(rod.ToolTier), bait):N0} XP</b> a catch, a bite every {BiteSecondsFor(rod, bait):0.#} seconds"
                + (rod == equipped ? "" : $" with {(RodKnown(rod) ? WithArticle(rod.DisplayName) : "that rod")}");

            bool fishing = runner?.Current == fishingCast, can = CanFishSpot(fishingCast, notify: false);
            var waiting = fishing || can ? null : RodToPutOn();
            var make = fishing || can || waiting != null ? null : RodToMake();
            fishingTrack.style.visibility = fishing ? Visibility.Visible : Visibility.Hidden;
            fishingStartButton.EnableInClassList("button--primary", !fishing);
            fishingStartButton.EnableInClassList("fishing-start--blocked", !fishing && !can && waiting == null && make == null);
            fishingStartTitle.text = fishing ? "Stop" : can ? "Fish" : waiting != null ? $"Put on {waiting.DisplayName}" : make != null ? $"Make {WithArticle(make.Item.DisplayName)}" : "Out of reach";
            fishingStartSub.text = "";
            SetDisplay(fishingStartSub, false);
            fishingStartButton.tooltip = fishing ? "" : can ? $"At {SpotName(fishingCast)}" : waiting != null ? "It is in your bank" : make != null ? "You need it to fish here"
                : fishingCast.RequiredLevel > playerSkills.GetLevel("fishing") ? $"Requires Fishing level {fishingCast.RequiredLevel}" : $"Needs {SuitedRodName(fishingCast)}";

            fishingRodPickIcon.image = equipped?.Icon;
            fishingRodPickName.text = equipped != null ? equipped.DisplayName : "No rod";
            var hook = EquippedBait();
            fishingBaitPickIcon.image = hook?.Icon;
            fishingBaitPickName.text = hook == null ? "No bait" : bait == null ? $"{hook.DisplayName}, none left" : $"{hook.DisplayName} {inventory.Count(bait.Id):N0}";
            SetDisplay(fishingRodPickIcon, equipped != null);
            SetDisplay(fishingBaitPickIcon, hook != null);
            fishingBaitPicker.tooltip = hook == null ? "You can fish without it" : bait == null ? "None left: fishing without bait" : bait.BaitEffectText;
            fishingRodPicker.tooltip = equipped == null ? FishingRods().Any(r => inventory.Count(r.Id) > 0) ? "Click to pick one of your rods" : "You don't have one yet" : "";
        }

        /// <summary>What can come up here with this rod: fish, junk and rare finds, each group a little apart from the next.</summary>
        private void DrawCatch(ItemDefinition rod, ItemDefinition bait)
        {
            fishingWeak.text = "";
            if (rod != null && rod.ToolTier < fishingCast.RequiredToolTier)
            {
                fishingWeak.text = WeakRodText(rod, database?.ToolForTier("fishing", fishingCast.RequiredToolTier) ?? rod);
                rod = database?.ToolForTier("fishing", fishingCast.RequiredToolTier) ?? rod;
            }
            SetDisplay(fishingWeak, fishingWeak.text.Length > 0);
            if (rod == null) return;
            var table = fishingCast.CatchTableFor(rod.ToolTier);
            var lines = Enumerable.Range(0, table.Count).Where(i => table[i].item != null && CatchOdds.Percent(table, i, bait) >= .005f).ToList();
            var shelves = Div("water-catch__groups");
            fishingTable.Add(shelves);
            foreach (var (kind, which) in new (string, System.Func<CatchEntry, bool>)[] { ("fish", c => !c.junk && !c.rare), ("junk", c => c.junk), ("rare", c => c.rare) })
            {
                var some = lines.Where(i => which(table[i])).ToList();
                if (some.Count == 0) continue;
                var group = Div("catch-group", "catch-group--" + kind);
                foreach (int line in some) group.Add(OneCatch(table, line, bait));
                shelves.Add(group);
            }
            fishingTable.Add(Words(CatchSummary(table, lines, bait), "water-catch__summary"));
        }

        private VisualElement OneCatch(IReadOnlyList<CatchEntry> table, int line, ItemDefinition bait)
        {
            var entry = table[line];
            var one = Div("catch");
            var picture = new Image { image = ItemImage(entry.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("catch__picture");
            one.Add(picture);
            float percent = CatchOdds.Percent(table, line, bait), plain = CatchOdds.Percent(table, line, null);
            var chance = Words(Chance(percent), "catch__chance");
            chance.EnableInClassList("catch__chance--up", bait != null && percent > plain + .005f);
            chance.EnableInClassList("catch__chance--down", bait != null && percent < plain - .005f);
            if (bait != null) chance.tooltip = $"{Chance(plain)} without bait";
            one.Add(chance);
            one.Add(Words(entry.item.DisplayName.Replace("Raw ", ""), "catch__name"));
            var count = Words("", "catch__count");
            one.Add(count);
            fishingCounts.Add((entry.item, count));
            one.Add(Words($"{entry.xp:N0} XP", "catch__xp"));
            RegisterItemTooltip(one, entry.item);
            MakeItemLink(one, entry.item);
            return one;
        }

        private void MoveFishingBar(float progress)
        {
            if (fishingFill?.panel != null && runner?.Current == fishingCast) SetMovingFill(fishingFill, progress);
        }
    }
}
