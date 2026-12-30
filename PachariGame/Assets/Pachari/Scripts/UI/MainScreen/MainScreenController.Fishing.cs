using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Fishing is a cast at a spot: a water's shallows or its deep spot. Each spot needs a rod tier (rod N
    /// fishes water N's shallows and water N-1's deep), and what comes up depends on the spot, the rod and
    /// the bait. The screen shows a tile per water with its two spots, a rod picker and a bait picker (each
    /// opens a menu to switch quickly), the cast for the chosen spot and the catch table of the rod there
    /// (each fish, junk and rare find with its chance and XP, with the bait on). Bait is cooked in Cooking.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement fishingPanel, fishingTable;
        private SkillAction fishingCast;
        // The spot shown: null picks the one being fished, else the best one the equipped rod can fish.
        private string fishingAreaId;
        private sealed class FishingWaterTile
        {
            public SkillAction Shallows, Deep; public VisualElement Tile, ShallowChip, DeepChip; public Label Name, Need;
        }
        private readonly List<FishingWaterTile> fishingWaterTiles = new();
        // The rod whose table is shown: null follows the equipped rod.
        private string fishingPreviewRodId;
        // On PC the waters sit in the skill's header row, top and centre; this is that strip.
        private VisualElement fishingHeaderWaters;
        // On PC the rod, bait and start button sit in the header's left column, under the skill's description.
        private VisualElement fishingSideGear;
        // The lore and tip pinned to the bottom corners of the fishing screen (PC).
        private readonly List<VisualElement> fishingCorners = new List<VisualElement>();

        private void RemoveFishingHeaderWaters()
        {
            fishingHeaderWaters?.parent?.RemoveFromClassList("detail__heading--fishing");
            fishingHeaderWaters?.RemoveFromHierarchy();
            fishingHeaderWaters = null;
            fishingSideGear?.RemoveFromHierarchy();
            fishingSideGear = null;
            foreach (var corner in fishingCorners) corner.RemoveFromHierarchy();
            fishingCorners.Clear();
            actionsSection?.RemoveFromClassList("actions--fishing-header");
        }
        // The big Start / Stop fishing button beside the pickers.
        private Button fishingStartButton;
        private Label fishingStartTitle, fishingStartSub;
        private Image fishingRodPickIcon, fishingBaitPickIcon;
        private Label fishingRodPickName, fishingRodPickSub, fishingBaitPickName, fishingBaitPickSub;

        private bool IsFishingShown => fishingPanel != null && selected != null && selected.Id == "fishing";

        private IReadOnlyList<ItemDefinition> FishingRods() =>
            database == null ? new List<ItemDefinition>() : database.EquipmentFor("fishing")
                .Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit"))
                .OrderBy(i => i.ToolTier).ThenBy(i => i.RequiredSkillLevel).ToList();

        private ItemDefinition EquippedFishingRod() =>
            database?.FindItem(equipment?.GetItemId("fishing", EquipmentSlot.Tool));

        /// <summary>The bait in the Bait slot, even when none is left in the bank.</summary>
        private ItemDefinition EquippedBait() =>
            database?.FindItem(equipment?.GetItemId("fishing", EquipmentSlot.Bait));

        /// <summary>The bait the next cast will use: the equipped one while the bank holds some.</summary>
        private ItemDefinition ActiveBait()
        {
            var bait = EquippedBait();
            return bait != null && bait.IsBait && inventory.Count(bait.Id) > 0 ? bait : null;
        }

        /// <summary>
        /// Seconds between bites with a rod and bait, with the player's speed bonuses (gear, meals,
        /// upgrades) taken from the cast as the runner times it now.
        /// </summary>
        private float BiteSecondsFor(ItemDefinition rod, ItemDefinition bait)
        {
            float wait = CatchOdds.BiteSeconds(rod, bait, fishingCast.Duration);
            var equipped = EquippedFishingRod();
            if (runner == null || equipped == null || !equipped.IsFishingRod) return wait;
            float now = CatchOdds.BiteSeconds(equipped, ActiveBait(), fishingCast.Duration);
            return now > 0 ? wait * runner.DurationFor(fishingCast) / now : wait;
        }

        /// <summary>The rod whose table is shown: the picked one, else the equipped one, else the first.</summary>
        private ItemDefinition ShownFishingRod()
        {
            var picked = database?.FindItem(fishingPreviewRodId);
            if (picked != null) return picked;
            var equipped = EquippedFishingRod();
            if (equipped != null && equipped.IsFishingRod) return equipped;
            return FishingRods().FirstOrDefault();
        }

        private static List<SkillAction> WatersOf(SkillDefinition fishing) => fishing.Actions.Where(a => a != null && a.CatchesFromTool)
            .OrderBy(a => a.RequiredToolTier).ThenBy(a => a.IsDeepSpot).ToList();

        // The picked spot (any spot in a water that is open), else the one being fished, else the best
        // spot the equipped rod can fish.
        private SkillAction CastNow(List<SkillAction> areas)
        {
            int rodTier = EquippedFishingRod()?.ToolTier ?? 0;
            return areas.FirstOrDefault(a => a.Id == fishingAreaId && !a.IsAhead(playerSkills))
                ?? (runner?.Current != null && areas.Contains(runner.Current) ? runner.Current : null)
                ?? areas.Where(a => !a.IsAhead(playerSkills) && a.RequiredToolTier <= rodTier)
                    .OrderBy(a => a.RequiredToolTier).ThenBy(a => !a.IsDeepSpot).LastOrDefault()
                ?? areas.FirstOrDefault();
        }

        private void BuildFishingWaters()
        {
            actionTabs.Clear();
            actionTabs.style.display = DisplayStyle.None;
            SetDisplay(actionsEmpty, false);
            SetDisplay(actionsHint, false);
            var areas = WatersOf(selected);
            if (areas.Count == 0) return;
            fishingCast = CastNow(areas);
            ShowBackdrop();

            fishingPanel = new VisualElement();
            fishingPanel.AddToClassList("fishing");
            RemoveFishingHeaderWaters();
            fishingFront = null;
            if (!phoneLayout) { BuildFishingPlace(areas); return; }
            var heading = skillDetail?.Q(className: "detail__heading");
            var headerSpot = heading?.Q("equipment-toggle");
            bool inHeader = !phoneLayout && heading != null && headerSpot != null;
            if (inHeader)
            {
                fishingHeaderWaters = new VisualElement();
                fishingHeaderWaters.AddToClassList("fishing-header");
                var caption = new Label("WHERE TO FISH  ·  the rod a spot needs is green when you hold it, orange when it is in your bank");
                caption.AddToClassList("fishing-header__caption");
                fishingHeaderWaters.Add(caption);
                heading.Insert(heading.IndexOf(headerSpot), fishingHeaderWaters);
                // The waters make this row tall; the icon, title and buttons stay at its top, as on other skills.
                heading.AddToClassList("detail__heading--fishing");
            }
            else AddFishingHeading("WHERE TO FISH  ·  each water has its own fish, junk and treasure");
            var waters = new VisualElement();
            waters.AddToClassList("fishing__areas");
            waters.EnableInClassList("fishing__areas--header", inHeader);
            fishingWaterTiles.Clear();
            // One tile per water (in rod order), with a chip for its shallows and one for its deep spot.
            foreach (var group in areas.GroupBy(a => a.WaterName))
            {
                var shallows = group.FirstOrDefault(a => !a.IsDeepSpot) ?? group.First();
                var deep = group.FirstOrDefault(a => a.IsDeepSpot);
                var entry = new FishingWaterTile { Shallows = shallows, Deep = deep };
                var tile = new VisualElement { pickingMode = PickingMode.Position };
                tile.AddToClassList("fishing-area");
                var backdrop = Resources.Load<Texture2D>("Pachari/Frontier/" + shallows.AreaScene);
                if (backdrop != null) tile.style.backgroundImage = new StyleBackground(backdrop);
                var shade = new VisualElement { pickingMode = PickingMode.Ignore };
                shade.AddToClassList("fishing-area__shade");
                tile.Add(shade);
                var name = new Label(shallows.WaterName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("fishing-area__name");
                shade.Add(name);
                var need = new Label { pickingMode = PickingMode.Ignore };
                need.AddToClassList("fishing-area__need");
                shade.Add(need);
                var chips = new VisualElement { pickingMode = PickingMode.Ignore };
                chips.AddToClassList("fishing-spots");
                shade.Add(chips);
                entry.ShallowChip = FishingSpotChip(chips, shallows, "Shallow");
                if (deep != null) entry.DeepChip = FishingSpotChip(chips, deep, "Deep");
                // Locked waters show as a dark silhouette with a padlock and the level they open at.
                var lockBadge = new VisualElement { pickingMode = PickingMode.Ignore };
                lockBadge.AddToClassList("fishing-area__lock");
                var shackle = new VisualElement { pickingMode = PickingMode.Ignore };
                shackle.AddToClassList("fishing-area__shackle");
                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("fishing-area__lock-body");
                var lockLevel = new Label($"LV {shallows.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                lockLevel.AddToClassList("fishing-area__lock-level");
                var padlock = new VisualElement { pickingMode = PickingMode.Ignore };
                padlock.AddToClassList("fishing-area__padlock");
                padlock.Add(shackle);
                padlock.Add(body);
                lockBadge.Add(padlock);
                lockBadge.Add(lockLevel);
                tile.Add(lockBadge);
                // Clicking the water (not a spot row) shows the best spot there the equipped rod can fish.
                tile.RegisterCallback<ClickEvent>(_ =>
                {
                    if (shallows.IsAhead(playerSkills)) return;
                    if (deep != null && CanFishSpot(deep, notify: false)) ShowFishingSpot(deep);
                    else ShowFishingSpot(shallows);
                });
                entry.Tile = tile;
                entry.Name = name;
                entry.Need = need;
                waters.Add(tile);
                fishingWaterTiles.Add(entry);
            }            if (inHeader) fishingHeaderWaters.Add(waters);
            else fishingPanel.Add(waters);

            // Rod and bait: two pickers, each opening a menu to switch in one click.
            var gear = new VisualElement();
            gear.AddToClassList("fishing__gear");
            fishingRodPicker = FishingPicker("ROD", out fishingRodPickIcon, out fishingRodPickName, out fishingRodPickSub, OpenRodMenu);
            fishingBaitPicker = FishingPicker("BAIT", out fishingBaitPickIcon, out fishingBaitPickName, out fishingBaitPickSub, OpenBaitMenu);
            gear.Add(fishingRodPicker);
            gear.Add(fishingBaitPicker);
            // Hovering a picker shows the rod or bait that's on now.
            RegisterItemTooltip(fishingRodPicker, () => EquippedFishingRod());
            RegisterItemTooltip(fishingBaitPicker, () => EquippedBait());
            gear.Add(MakeFishingStart());
            // On PC they sit in the header's left column, compact, under the skill's description, so the
            // catch table below can sit higher. Phones keep them full width in the panel.
            var identity = inHeader ? heading.Q(className: "detail__identity") : null;
            if (identity != null)
            {
                gear.AddToClassList("fishing__gear--side");
                // The left column: rod, bait and Start, then the shown spot's picture card (added below).
                fishingSideGear = new VisualElement();
                fishingSideGear.AddToClassList("fishing-side");
                fishingSideGear.Add(gear);
                identity.Add(fishingSideGear);
            }
            else if (inHeader) fishingHeaderWaters.Add(gear);
            else fishingPanel.Add(gear);
            fishingMenu = null;
            fishingPanel.RegisterCallback<PointerDownEvent>(CloseFishingMenuOutside, TrickleDown.TrickleDown);
            fishingHeaderWaters?.RegisterCallback<PointerDownEvent>(CloseFishingMenuOutside, TrickleDown.TrickleDown);
            fishingSideGear?.RegisterCallback<PointerDownEvent>(CloseFishingMenuOutside, TrickleDown.TrickleDown);

            var top = new VisualElement();
            top.AddToClassList("fishing__top");
            var castColumn = new VisualElement();
            castColumn.AddToClassList("fishing__cast");
            castColumn.Add(CreateCard(fishingCast));
            if (!string.IsNullOrEmpty(fishingCast.AreaDescription))
            {
                var about = new Label(fishingCast.AreaDescription);
                about.AddToClassList("fishing__about");
                castColumn.Add(about);
            }
            var castHint = new Label("Each new rod opens the shallows of the next water, and a few levels later the deep water here. Better rods catch bigger fish, less junk and more treasure.");
            castHint.AddToClassList("fishing__hint");
            castColumn.Add(castHint);
            fishingTable = new VisualElement();
            fishingTable.AddToClassList("fishing__table");
            if (fishingSideGear != null)
            {
                // PC: the catch table sits right under the waters, centred; the spot card goes in the left
                // column, so the section below has nothing left (its title is hidden too).
                fishingTable.AddToClassList("fishing__table--header");
                fishingHeaderWaters.Add(fishingTable);
                fishingSideGear.Add(castColumn);
                // Pinned to the screen's bottom corners so they never move with the table's height:
                // the water's lore bottom left, the general fishing tip bottom right. (The table names
                // the spot, rod, bite and XP, so the spot box keeps only its progress bar.)
                foreach (var text in castColumn.Query<Label>().ToList())
                {
                    bool about = text.ClassListContains("fishing__about");
                    if (!about && !text.ClassListContains("fishing__hint")) continue;
                    var corner = new VisualElement { pickingMode = PickingMode.Ignore };
                    corner.AddToClassList("fishing-corner");
                    corner.AddToClassList(about ? "fishing-corner--left" : "fishing-corner--right");
                    corner.Add(text);
                    skillDetailHost.Add(corner);
                    fishingCorners.Add(corner);
                }
                actionsSection?.AddToClassList("actions--fishing-header");
            }
            else
            {
                top.Add(castColumn);
                top.Add(fishingTable);
                fishingPanel.Add(top);
            }

            actionList.Add(fishingPanel);
            RefreshFishingPanel(force: true);
        }

        // A click anywhere else on the fishing screen closes an open menu.
        private void CloseFishingMenuOutside(PointerDownEvent evt)
        {
            if (fishingMenu == null || evt.target is not VisualElement target) return;
            // Contains() is false for the element itself, so the menu and pickers are checked too:
            // a click on the open picker is left to its own handler, which closes the menu.
            bool Inside(VisualElement element) => element == target || element.Contains(target);
            if (Inside(fishingMenu) || Inside(fishingRodPicker) || Inside(fishingBaitPicker)) return;
            CloseFishingMenu();
        }

        private Button MakeFishingStart()
        {
            // Start / Stop fishing at the shown spot: the same as clicking its cast card, but easy to find.
            fishingStartButton = new Button(() =>
            {
                CloseFishingMenu();
                if (runner?.Current != fishingCast && !CanFishSpot(fishingCast, notify: false))
                {
                    // Nothing to fish with: to the recipe of the rod, or to the rods in the bank.
                    if (RodToMake() is { } recipe) OpenFound(Pachari.Game.NextSteps.RecipeLink(recipe));
                    else if (RodToPutOn() is { } rod) PutOnRod(rod);
                    else if (!fishingCast.IsAhead(playerSkills) && FishingRods().Any(r => inventory.Count(r.Id) > 0)) OpenRodMenu();
                    else CanFishSpot(fishingCast, notify: true);
                    return;
                }
                OnCardClicked(fishingCast);
                RefreshFishingPanel();
            });
            fishingStartButton.AddToClassList("fishing-start");
            fishingStartTitle = new Label { pickingMode = PickingMode.Ignore };
            fishingStartTitle.AddToClassList("fishing-start__title");
            fishingStartButton.Add(fishingStartTitle);
            fishingStartSub = new Label { pickingMode = PickingMode.Ignore };
            fishingStartSub.AddToClassList("fishing-start__sub");
            fishingStartButton.Add(fishingStartSub);
            if (!phoneLayout) fishingStartButton.AddToClassList("button");
            return fishingStartButton;
        }

        // A spot row on a water tile: the spot's name and the rod it needs (with that rod's icon).
        // Clicking it shows that spot, if the equipped rod can fish there; otherwise it says which rod to equip.
        private VisualElement FishingSpotChip(VisualElement row, SkillAction spot, string label)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Position };
            chip.AddToClassList("fishing-spot");
            var rod = database?.ToolForTier("fishing", spot.RequiredToolTier);
            var text = new Label(label) { pickingMode = PickingMode.Ignore };
            text.AddToClassList("fishing-spot__name");
            chip.Add(text);
            var icon = new Image { image = rod?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fishing-spot__icon");
            chip.Add(icon);
            var rodName = new Label(rod != null ? rod.DisplayName : $"Tier {spot.RequiredToolTier} rod") { pickingMode = PickingMode.Ignore };
            rodName.AddToClassList("fishing-spot__rod");
            chip.Add(rodName);
            // The rod's icon and name show the rod's tooltip, once the rod is discovered.
            RegisterItemTooltip(icon, () => rod != null && RodKnown(rod) ? rod : null);
            RegisterItemTooltip(rodName, () => rod != null && RodKnown(rod) ? rod : null);
            chip.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                if (!spot.IsAhead(playerSkills)) ShowFishingSpot(spot);
                else CanFishSpot(spot, notify: true);
            });
            row.Add(chip);
            return chip;
        }

        // True when the equipped rod and the Fishing level both reach a spot. With notify, says what is missing.
        private bool CanFishSpot(SkillAction spot, bool notify)
        {
            var rod = EquippedFishingRod();
            if (spot.IsAhead(playerSkills))
            {
                if (notify) ShowNotice($"{SpotName(spot)} needs Fishing level {spot.RequiredLevel} and {SuitedRodName(spot)}");
                return false;
            }
            if (rod == null || !rod.IsFishingRod || rod.ToolTier < spot.RequiredToolTier)
            {
                if (notify) ShowNotice($"{SpotName(spot)} needs {SuitedRodName(spot)} or better. Equip one with the Rod picker.");
                return false;
            }
            return true;
        }

        private void ShowFishingSpot(SkillAction spot)
        {
            fishingAreaId = spot.Id;
            BuildActionCards();
        }

        /// <summary>Counts, rod and bait states and, when the rod or bait changed, the table.</summary>
        private void RefreshFishingPanel(bool force = false)
        {
            if (!IsFishingShown) return;
            var shown = ShownFishingRod();
            var equipped = EquippedFishingRod();
            var bait = ActiveBait();
            if (force || shown?.Id != fishingDrawnRodId || equipped?.Id != fishingDrawnEquippedId || bait?.Id != fishingDrawnBaitId)
                DrawFishingTable(shown, equipped, bait);
            int level = playerSkills.GetLevel("fishing");
            int rodTier = equipped != null && equipped.IsFishingRod ? equipped.ToolTier : 0;
            // The best rod the player owns (equipped or in the bank).
            int ownedTier = Mathf.Max(rodTier, FishingRods().Where(r => inventory.Count(r.Id) > 0).Select(r => r.ToolTier).DefaultIfEmpty(0).Max());
            if (fishingFront != null)
            {
                RefreshFishingPlace(shown, equipped, bait, rodTier, ownedTier);
                foreach (var (item, held) in fishingCounts) held.text = inventory.Count(item.Id).ToString("N0");
                return;
            }
            foreach (var water in fishingWaterTiles)
            {
                bool locked = water.Shallows.IsAhead(playerSkills);
                bool isShown = water.Shallows == fishingCast || water.Deep == fishingCast;
                water.Tile.EnableInClassList("fishing-area--shown", isShown);
                water.Tile.EnableInClassList("fishing-area--active", runner?.Current == water.Shallows || runner?.Current == water.Deep);
                water.Tile.EnableInClassList("fishing-area--locked", locked);
                // Show the area name while keeping the catches hidden.
                water.Name.text = water.Shallows.WaterName;
                water.Need.text = locked ? "Locked" : "";
                water.Need.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
                water.Tile.tooltip = locked
                    ? $"Needs Fishing level {water.Shallows.RequiredLevel}."
                    : $"{water.Shallows.WaterName}: shallows need {SuitedRodName(water.Shallows)}" +
                      (water.Deep != null ? $", the deep needs {SuitedRodName(water.Deep)}." : ".");
                foreach (var (spot, chip) in new[] { (water.Shallows, water.ShallowChip), (water.Deep, water.DeepChip) })
                {
                    if (spot == null || chip == null) continue;
                    bool ready = spot.RequiredToolTier <= rodTier && !spot.IsAhead(playerSkills);
                    chip.EnableInClassList("fishing-spot--on", spot == fishingCast);
                    chip.EnableInClassList("fishing-spot--ready", ready);
                    chip.EnableInClassList("fishing-spot--active", runner?.Current == spot);
                    chip.style.display = locked ? DisplayStyle.None : DisplayStyle.Flex;
                    // Green: the equipped rod fishes here. Orange: you own a rod that does. Red: you don't have one yet.
                    bool owned = spot.RequiredToolTier <= ownedTier;
                    chip.EnableInClassList("fishing-spot--blocked", !ready);
                    chip.EnableInClassList("fishing-spot--missing", !ready && !owned);
                    var needed = database?.ToolForTier("fishing", spot.RequiredToolTier);
                    bool known = RodKnown(needed);
                    var rodLabel = chip.Q<Label>(className: "fishing-spot__rod");
                    // The rod icon is beside it, so the row drops the word "Rod" ("Elderwood"): the long names fit.
                    if (rodLabel != null) rodLabel.text = SpotRodLabel(needed);
                    var rodIcon = chip.Q<Image>(className: "fishing-spot__icon");
                    if (rodIcon != null) rodIcon.tintColor = known ? Color.white : UnknownRodTint;
                    chip.EnableInClassList("fishing-spot--unknown", !known);
                    chip.tooltip = $"{SpotName(spot)}: needs {SuitedRodName(spot)}" + (known ? " or better" : "") + $" (Fishing {spot.RequiredLevel})" +
                                   (ready ? "" : owned ? ". You have one: equip it with the Rod picker."
                                   : known ? ". You don't have one yet: carve it in Woodworking."
                                   : ". Raise your Woodworking level to discover it.");
                }
            }
            // The pickers: what is on now.
            fishingRodPickIcon.image = equipped?.Icon;
            fishingRodPickName.text = equipped != null ? equipped.DisplayName : "No rod equipped";
            bool cantReach = equipped != null && equipped.ToolTier < fishingCast.RequiredToolTier;
            fishingRodPickSub.text = equipped == null ? FishingRods().Any(r => inventory.Count(r.Id) > 0) ? "Click to pick one of your rods" : "You don't have one yet"
                : cantReach ? $"Can't fish here: needs {SuitedRodName(fishingCast)} or better"
                : $"bite every {BiteSecondsFor(equipped, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(fishingCast.CatchTableFor(equipped.ToolTier), bait):N0} XP per catch here";
            fishingRodPicker.EnableInClassList("fishing-picker--weak", cantReach);
            var onHook = EquippedBait();
            fishingBaitPickIcon.image = onHook?.Icon;
            fishingBaitPickName.text = onHook == null ? "No bait" : onHook.DisplayName;
            fishingBaitPickSub.text = onHook == null ? "You can fish without it"
                : bait == null ? "None left: fishing without bait"
                : $"{inventory.Count(bait.Id):N0} left  ·  {bait.BaitEffectText}";
            fishingBaitPicker.EnableInClassList("fishing-picker--on", bait != null);

            // The start button: what a click will do here.
            bool fishingHere = runner?.Current == fishingCast;
            bool canFish = CanFishSpot(fishingCast, notify: false);
            fishingStartButton.EnableInClassList("fishing-start--running", fishingHere);
            var waitingRod = fishingHere || canFish ? null : RodToPutOn();
            fishingStartButton.EnableInClassList("fishing-start--blocked", !fishingHere && !canFish && waitingRod == null && RodToMake() == null);
            // The spot's own box is only its progress bar, so it shows while there is progress.
            if (fishingSideGear != null && cards.TryGetValue(fishingCast, out var spotCard)) SetDisplay(spotCard.Root, fishingHere);
            fishingStartTitle.text = fishingHere ? "■  STOP FISHING" : canFish ? "▶  START FISHING" : waitingRod != null ? $"PUT ON {waitingRod.DisplayName.ToUpperInvariant()}" : RodToMake() is { } rodRecipe ? $"MAKE {WithArticle(rodRecipe.Item.DisplayName).ToUpperInvariant()}" : "CAN'T FISH HERE";
            fishingStartSub.text = fishingHere ? $"at {SpotName(fishingCast)}"
                : canFish ? $"at {SpotName(fishingCast)}"
                : fishingCast.RequiredLevel > level ? $"Needs Fishing level {fishingCast.RequiredLevel}"
                : waitingRod != null ? "It is in your bank"
                : RodToMake() != null ? "You need it to fish here"
                : $"Needs {SuitedRodName(fishingCast)}";

            foreach (var (item, count) in fishingCounts)
                count.text = inventory.Count(item.Id).ToString("N0");
        }

        /// <summary>The header's right side: equipped, an Equip button, or how to get the rod.</summary>
        private VisualElement FishingRodAction(ItemDefinition rod, ItemDefinition equipped)
        {
            int level = playerSkills.GetLevel("fishing");
            if (rod == equipped)
            {
                var tag = new Label("EQUIPPED");
                tag.AddToClassList("fishing-table__state");
                tag.AddToClassList("fishing-table__state--equipped");
                return tag;
            }
            if (inventory.Count(rod.Id) > 0 && rod.RequiredSkillLevel <= level)
            {
                var equip = new Button(() => PutOnRod(rod)) { text = "Equip" };
                equip.AddToClassList("button");
                equip.AddToClassList("button--primary");
                equip.AddToClassList("fishing-table__equip");
                return equip;
            }
            var recipe = database?.Get("woodworking")?.Actions.FirstOrDefault(a => a != null && a.Item == rod);
            string how = rod.RequiredSkillLevel > level ? $"Needs Fishing {rod.RequiredSkillLevel}"
                : inventory.Count(rod.Id) > 0 ? "In your bank"
                : recipe != null ? playerSkills.GetLevel("woodworking") >= recipe.RequiredLevel ? "You can make it" : $"Needs Woodworking level {recipe.RequiredLevel}" : "Not owned";
            var state = new Label(how);
            state.AddToClassList("fishing-table__state");
            return state;
        }

        private void PutOnRod(ItemDefinition rod)
        {
            if (equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, inventory, playerSkills.GetLevel("fishing")))
            {
                fishingPreviewRodId = null;
                ShowNotice($"{rod.DisplayName} equipped for Fishing");
                RefreshFishingPanel(force: true);
            }
            else ShowNotice("Your bank is full; make room before swapping rods.");
        }

        // The best rod in the bank that fishes this spot, when a rod is all that is missing; null otherwise.
        private ItemDefinition RodToPutOn()
        {
            int level = playerSkills.GetLevel("fishing");
            return fishingCast == null || fishingCast.RequiredLevel > level ? null
                : FishingRods().LastOrDefault(r => r.ToolTier >= fishingCast.RequiredToolTier && r.RequiredSkillLevel <= level && inventory.Count(r.Id) > 0);
        }

        // The recipe of the rod this spot needs, when the player has none that does and can make it now; null otherwise.
        private SkillAction RodToMake()
        {
            if (fishingCast == null || fishingCast.RequiredLevel > playerSkills.GetLevel("fishing")) return null;
            if (FishingRods().Any(r => r.ToolTier >= fishingCast.RequiredToolTier && (inventory.Count(r.Id) > 0 || r == EquippedFishingRod()))) return null;
            var rod = database?.ToolForTier("fishing", fishingCast.RequiredToolTier);
            var recipe = rod == null ? null : database.Get("woodworking")?.Actions.FirstOrDefault(a => a != null && a.Item == rod);
            return recipe != null && recipe.IsUnlocked(playerSkills) ? recipe : null;
        }

        // The rod a spot needs, such as "a Yew Rod" (or an undiscovered rod, while its name is hidden).
        private string SuitedRodName(SkillAction area)
        {
            var rod = database?.ToolForTier("fishing", area.RequiredToolTier);
            return rod == null ? "a better rod" : RodKnown(rod) ? WithArticle(rod.DisplayName) : "a rod you haven't discovered yet";
        }

        // A rod is discovered once you own one or your Woodworking level can carve it; until then
        // its name shows as "? ? ?" and its icon as a black silhouette.
        private bool RodKnown(ItemDefinition rod)
        {
            if (rod == null) return false;
            if (rod == EquippedFishingRod() || inventory.Count(rod.Id) > 0) return true;
            var carve = database?.FindSourceAction(rod.Id);
            return carve == null || carve.Skill == null || playerSkills.GetLevel(carve.Skill.Id) >= carve.RequiredLevel;
        }

        private string RodLabel(ItemDefinition rod) => rod == null ? "a better rod" : RodKnown(rod) ? rod.DisplayName : "? ? ?";

        private string SpotRodLabel(ItemDefinition rod)
        {
            string label = RodLabel(rod);
            return label.EndsWith(" Rod") ? label.Substring(0, label.Length - 4) : label;
        }

        private static readonly Color UnknownRodTint = new(0f, 0f, 0f, 0.9f);

        // The cast card: the equipped rod's bite time and XP, the water it fishes and the biggest fish it can catch.
        private void UpdateCastCard(ItemDefinition rod, ItemDefinition bait)
        {
            if (fishingCast == null || !cards.TryGetValue(fishingCast, out var card)) return;
            var info = card.Root.Q<Label>(className: "action-card__info");
            if (info != null)
                info.text = rod == null ? "Equip a fishing rod to cast"
                    : rod.ToolTier < fishingCast.RequiredToolTier ? $"Needs {SuitedRodName(fishingCast)} or better"
                    : $"Bite every {BiteSecondsFor(rod, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(fishingCast.CatchTableFor(rod.ToolTier), bait):N0} XP per catch";
            var scene = card.Root.Q(className: "landscape");
            var subject = scene?.Q<Image>(className: "landscape__subject");
            if (scene == null || subject == null) return;
            var table = fishingCast.CatchTableFor(rod?.ToolTier ?? 0);
            if (table.Count == 0) table = fishingCast.RodTables.LastOrDefault()?.catches ?? new List<CatchEntry>();
            var biggest = table.LastOrDefault(c => c.item != null && !c.junk && !c.rare).item;
            string species = biggest != null ? biggest.Id.Replace("raw_", "") : "minnow";
            var art = Resources.Load<Texture2D>($"Pachari/Frontier/fishing_{species}");
            subject.image = art != null ? art : biggest?.Icon;
            var water = Resources.Load<Texture2D>("Pachari/Frontier/" + (string.IsNullOrEmpty(fishingCast.AreaScene) ? "lake" : fishingCast.AreaScene));
            if (water != null) scene.style.backgroundImage = new StyleBackground(water);
        }
    }
}
