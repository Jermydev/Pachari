using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Fishing is a cast in one of several waters (areas); what comes up depends on the water, the rod
    /// and the bait. The screen shows the waters across the top, a rod picker and a bait picker (each
    /// opens a menu to switch quickly), the cast for the chosen water and the catch table of the rod there
    /// (each fish, junk and rare find with its chance and XP, with the bait on). Bait is cooked in Cooking.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement fishingPanel, fishingTable;
        private SkillAction fishingCast;
        // The water shown: null picks the one being fished, else the best one open.
        private string fishingAreaId;
        private readonly List<(SkillAction area, VisualElement tile, Label need)> fishingAreaTiles = new();
        // The rod whose table is shown: null follows the equipped rod.
        private string fishingPreviewRodId;
        private string fishingDrawnRodId, fishingDrawnEquippedId, fishingDrawnBaitId;
        private readonly List<(ItemDefinition item, Label count)> fishingCounts = new();

        // The rod and bait pickers, and the menu one of them has open (null when closed).
        private VisualElement fishingRodPicker, fishingBaitPicker, fishingMenu;
        // On PC the waters sit in the skill's header row, top and centre; this is that strip.
        private VisualElement fishingHeaderWaters;

        private void RemoveFishingHeaderWaters()
        {
            fishingHeaderWaters?.parent?.RemoveFromClassList("detail__heading--fishing");
            fishingHeaderWaters?.RemoveFromHierarchy();
            fishingHeaderWaters = null;
        }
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

        private void BuildFishingWaters()
        {
            actionTabs.Clear();
            actionTabs.style.display = DisplayStyle.None;
            SetDisplay(actionsEmpty, false);
            SetDisplay(actionsHint, false);
            var areas = selected.Actions.Where(a => a != null && a.CatchesFromTool).OrderBy(a => a.RequiredLevel).ToList();
            if (areas.Count == 0) return;
            int fishingLevel = playerSkills.GetLevel("fishing");
            fishingCast = areas.FirstOrDefault(a => a.Id == fishingAreaId && a.RequiredLevel <= fishingLevel)
                ?? (runner?.Current != null && areas.Contains(runner.Current) ? runner.Current : null)
                ?? areas.LastOrDefault(a => a.RequiredLevel <= fishingLevel) ?? areas[0];

            fishingPanel = new VisualElement();
            fishingPanel.AddToClassList("fishing");
            RemoveFishingHeaderWaters();
            var heading = skillDetail?.Q(className: "detail__heading");
            var headerSpot = heading?.Q("equipment-toggle");
            bool inHeader = !phoneLayout && heading != null && headerSpot != null;
            if (inHeader)
            {
                fishingHeaderWaters = new VisualElement();
                fishingHeaderWaters.AddToClassList("fishing-header");
                var caption = new Label("WHERE TO FISH  ·  each water has its own fish, junk and treasure");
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
            fishingAreaTiles.Clear();
            foreach (var area in areas)
            {
                var shownArea = area;
                var tile = new VisualElement { pickingMode = PickingMode.Position };
                tile.AddToClassList("fishing-area");
                var backdrop = Resources.Load<Texture2D>("Pachari/Frontier/" + area.AreaScene);
                if (backdrop != null) tile.style.backgroundImage = new StyleBackground(backdrop);
                var shade = new VisualElement { pickingMode = PickingMode.Ignore };
                shade.AddToClassList("fishing-area__shade");
                tile.Add(shade);
                var name = new Label(area.DisplayName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("fishing-area__name");
                shade.Add(name);
                var minRod = database?.ToolForTier("fishing", area.RequiredToolTier);
                var need = new Label { pickingMode = PickingMode.Ignore };
                need.AddToClassList("fishing-area__need");
                shade.Add(need);
                // Locked waters show as a dark silhouette with a padlock and the level they open at.
                var lockBadge = new VisualElement { pickingMode = PickingMode.Ignore };
                lockBadge.AddToClassList("fishing-area__lock");
                var shackle = new VisualElement { pickingMode = PickingMode.Ignore };
                shackle.AddToClassList("fishing-area__shackle");
                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("fishing-area__lock-body");
                var lockLevel = new Label($"LV {area.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                lockLevel.AddToClassList("fishing-area__lock-level");
                var padlock = new VisualElement { pickingMode = PickingMode.Ignore };
                padlock.AddToClassList("fishing-area__padlock");
                padlock.Add(shackle);
                padlock.Add(body);
                lockBadge.Add(padlock);
                lockBadge.Add(lockLevel);
                tile.Add(lockBadge);
                tile.RegisterCallback<ClickEvent>(_ =>
                {
                    if (shownArea.RequiredLevel > playerSkills.GetLevel("fishing")) return;
                    fishingAreaId = shownArea.Id;
                    BuildActionCards();
                });
                waters.Add(tile);
                fishingAreaTiles.Add((area, tile, need));
            }
            if (inHeader) fishingHeaderWaters.Add(waters);
            else fishingPanel.Add(waters);

            // Rod and bait: two pickers, each opening a menu to switch in one click.
            var gear = new VisualElement();
            gear.AddToClassList("fishing__gear");
            fishingRodPicker = FishingPicker("ROD", out fishingRodPickIcon, out fishingRodPickName, out fishingRodPickSub, OpenRodMenu);
            fishingBaitPicker = FishingPicker("BAIT", out fishingBaitPickIcon, out fishingBaitPickName, out fishingBaitPickSub, OpenBaitMenu);
            gear.Add(fishingRodPicker);
            gear.Add(fishingBaitPicker);
            // On PC the pickers sit in the header too, right under the water tiles.
            if (inHeader) fishingHeaderWaters.Add(gear);
            else fishingPanel.Add(gear);
            fishingMenu = null;
            // A click anywhere else on the fishing screen closes an open menu.
            void CloseOnOutsideClick(PointerDownEvent evt)
            {
                if (fishingMenu == null || evt.target is not VisualElement target) return;
                // Contains() is false for the element itself, so the menu and pickers are checked too:
                // a click on the open picker is left to its own handler, which closes the menu.
                bool Inside(VisualElement element) => element == target || element.Contains(target);
                if (Inside(fishingMenu) || Inside(fishingRodPicker) || Inside(fishingBaitPicker)) return;
                CloseFishingMenu();
            }
            fishingPanel.RegisterCallback<PointerDownEvent>(CloseOnOutsideClick, TrickleDown.TrickleDown);
            fishingHeaderWaters?.RegisterCallback<PointerDownEvent>(CloseOnOutsideClick, TrickleDown.TrickleDown);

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
            var castHint = new Label("Each cast waits for a bite, then rolls the table for your rod in this water. Better rods wait a little longer, but reach bigger fish, skip the small ones, and bring up less junk and more treasure.");
            castHint.AddToClassList("fishing__hint");
            castColumn.Add(castHint);
            top.Add(castColumn);
            fishingTable = new VisualElement();
            fishingTable.AddToClassList("fishing__table");
            top.Add(fishingTable);
            fishingPanel.Add(top);

            actionList.Add(fishingPanel);
            RefreshFishingPanel(force: true);
        }

        // A picker: a dropdown-style box with a caption, the current choice and a line about it.
        private VisualElement FishingPicker(string caption, out Image icon, out Label name, out Label sub, System.Action open)
        {
            var picker = new VisualElement { pickingMode = PickingMode.Position };
            picker.AddToClassList("fishing-picker");
            icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fishing-picker__icon");
            picker.Add(icon);
            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("fishing-picker__texts");
            var head = new Label(caption) { pickingMode = PickingMode.Ignore };
            head.AddToClassList("fishing-picker__caption");
            texts.Add(head);
            name = new Label { pickingMode = PickingMode.Ignore };
            name.AddToClassList("fishing-picker__name");
            texts.Add(name);
            sub = new Label { pickingMode = PickingMode.Ignore };
            sub.AddToClassList("fishing-picker__sub");
            texts.Add(sub);
            picker.Add(texts);
            var arrow = new Label("▾") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("fishing-picker__arrow");
            picker.Add(arrow);
            picker.RegisterCallback<ClickEvent>(_ => open());
            return picker;
        }

        private void CloseFishingMenu()
        {
            fishingMenu?.RemoveFromHierarchy();
            fishingMenu = null;
            fishingRodPicker?.RemoveFromClassList("fishing-picker--open");
            fishingBaitPicker?.RemoveFromClassList("fishing-picker--open");
        }

        // Opens a menu under a picker (or closes it when that picker's menu is already open).
        private VisualElement OpenFishingMenu(VisualElement picker, string title)
        {
            bool wasOpen = picker.ClassListContains("fishing-picker--open");
            CloseFishingMenu();
            if (wasOpen) return null;
            picker.AddToClassList("fishing-picker--open");
            fishingMenu = new VisualElement();
            fishingMenu.AddToClassList("fishing-menu");
            var local = fishingPanel.WorldToLocal(new Vector2(picker.worldBound.xMin, picker.worldBound.yMax));
            fishingMenu.style.left = local.x;
            fishingMenu.style.top = local.y + 4;
            var heading = new Label(title);
            heading.AddToClassList("fishing-menu__title");
            fishingMenu.Add(heading);
            fishingPanel.Add(fishingMenu);
            return fishingMenu;
        }

        // One menu line: icon, name, a detail line and a state on the right.
        private void FishingMenuRow(VisualElement menu, Texture2D icon, string name, string detail, string state,
            bool current, bool usable, System.Action pick)
        {
            var row = new VisualElement { pickingMode = PickingMode.Position };
            row.AddToClassList("fishing-menu__row");
            row.EnableInClassList("fishing-menu__row--current", current);
            row.EnableInClassList("fishing-menu__row--muted", !usable);
            var image = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList("fishing-menu__icon");
            row.Add(image);
            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("fishing-menu__texts");
            var title = new Label(name) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("fishing-menu__name");
            texts.Add(title);
            var line = new Label(detail) { pickingMode = PickingMode.Ignore };
            line.AddToClassList("fishing-menu__detail");
            texts.Add(line);
            row.Add(texts);
            var tag = new Label(state) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("fishing-menu__state");
            tag.EnableInClassList("fishing-menu__state--current", current);
            row.Add(tag);
            row.RegisterCallback<ClickEvent>(_ =>
            {
                CloseFishingMenu();
                pick();
            });
            menu.Add(row);
        }

        private void AddFishingMenuSection(VisualElement menu, string text)
        {
            var label = new Label(text);
            label.AddToClassList("fishing-menu__section");
            menu.Add(label);
        }

        // The rod menu: your rods first (click to equip), then the rest (click to see what they'd catch here).
        private void OpenRodMenu()
        {
            var menu = OpenFishingMenu(fishingRodPicker, $"YOUR RODS  ·  at {fishingCast.DisplayName}");
            if (menu == null) return;
            var equipped = EquippedFishingRod();
            var bait = ActiveBait();
            int level = playerSkills.GetLevel("fishing");
            var rods = FishingRods();
            bool Owned(ItemDefinition rod) => rod == equipped || inventory.Count(rod.Id) > 0;
            string Detail(ItemDefinition rod)
            {
                var table = fishingCast.CatchTableFor(rod.ToolTier);
                float junk = Enumerable.Range(0, table.Count).Where(i => table[i].junk).Sum(i => CatchOdds.Percent(table, i, bait));
                return $"bite {BiteSecondsFor(rod, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(table, bait):N0} XP  ·  {junk:0}% junk" +
                       (rod.ToolTier < fishingCast.SuitedRodTier ? "  ·  weak here" : "");
            }
            foreach (var rod in rods.Where(Owned).Reverse())
            {
                var chosen = rod;
                bool tooLow = rod.RequiredSkillLevel > level;
                FishingMenuRow(menu, rod.Icon, rod.DisplayName, Detail(rod),
                    rod == equipped ? "EQUIPPED" : tooLow ? $"Needs Lv {rod.RequiredSkillLevel}" : "Equip",
                    rod == equipped, !tooLow, () =>
                    {
                        if (chosen == equipped || tooLow)
                        {
                            fishingPreviewRodId = chosen == equipped ? null : chosen.Id;
                            RefreshFishingPanel(force: true);
                            return;
                        }
                        if (equipment.TryEquip("fishing", EquipmentSlot.Tool, chosen, inventory, playerSkills.GetLevel("fishing")))
                        {
                            fishingPreviewRodId = null;
                            ShowNotice($"{chosen.DisplayName} equipped for Fishing");
                        }
                        else ShowNotice("Your bank is full; make room before swapping rods.");
                        RefreshFishingPanel(force: true);
                    });
            }
            if (!rods.Any(Owned))
            {
                var none = new Label("You don't have a rod yet. Carve a Wooden Rod in Woodworking.");
                none.AddToClassList("fishing-menu__empty");
                menu.Add(none);
            }
            // Only the next few rods to work towards, so the menu stays short.
            var allOthers = rods.Where(r => !Owned(r)).ToList();
            var best = rods.Where(Owned).Select(r => r.ToolTier).DefaultIfEmpty(0).Max();
            var others = allOthers.Where(r => r.ToolTier > best).Take(3).ToList();
            if (others.Count == 0) others = allOthers.Take(3).ToList();
            if (others.Count == 0) return;
            AddFishingMenuSection(menu, "NEXT RODS  ·  click one to see what it would catch");
            var woodworking = database?.Get("woodworking");
            foreach (var rod in others)
            {
                var chosen = rod;
                var recipe = woodworking?.Actions.FirstOrDefault(a => a != null && a.Item == rod);
                FishingMenuRow(menu, rod.Icon, rod.DisplayName, Detail(rod),
                    recipe != null ? $"Woodworking {recipe.RequiredLevel}" : "Not owned", fishingPreviewRodId == rod.Id, false, () =>
                    {
                        fishingPreviewRodId = chosen.Id;
                        RefreshFishingPanel(force: true);
                    });
            }
            int more = allOthers.Count - others.Count;
            if (more > 0) AddFishingMenuSection(menu, $"+ {more} more rods to carve in Woodworking");
        }

        // The bait menu: no bait, then every bait with its effect and how many are ready.
        private void OpenBaitMenu()
        {
            var menu = OpenFishingMenu(fishingBaitPicker, "BAIT  ·  optional, each cast uses one  ·  made in Cooking");
            if (menu == null) return;
            var onHook = EquippedBait();
            int level = playerSkills.GetLevel("fishing");
            FishingMenuRow(menu, null, "No bait", "Fish with the rod alone. Bait only changes the odds.",
                onHook == null ? "IN USE" : "Use", onHook == null, true, () => { if (EquippedBait() != null) ToggleBait(null); });
            var baits = database.EquipmentFor("fishing").Where(i => i != null && i.IsBait)
                .OrderBy(b => b.RequiredSkillLevel).ToList();
            foreach (var bait in baits)
            {
                var chosen = bait;
                long count = inventory.Count(bait.Id);
                bool tooLow = bait.RequiredSkillLevel > level;
                string state = bait == onHook ? "IN USE" : tooLow ? $"Needs Lv {bait.RequiredSkillLevel}" : count > 0 ? "Use" : "Cook some";
                FishingMenuRow(menu, bait.Icon, $"{bait.DisplayName}  ·  {(count > 0 ? $"{count:N0} ready" : "none made")}", bait.BaitEffectText,
                    state, bait == onHook, !tooLow && count > 0, () =>
                    {
                        if (chosen == EquippedBait()) return;
                        ToggleBait(chosen);
                    });
            }
        }

        private void AddFishingHeading(string text)
        {
            var heading = new Label(text);
            heading.AddToClassList("fishing__heading");
            fishingPanel.Add(heading);
        }

        private void ToggleBait(ItemDefinition bait)
        {
            if (equipment == null || inventory == null) return;
            if (bait == null || EquippedBait() == bait)
            {
                bait ??= EquippedBait();
                if (bait == null) return;
                equipment.Unequip("fishing", EquipmentSlot.Bait, inventory);
                ShowNotice($"{bait.DisplayName} taken off");
            }
            else if (equipment.TryEquip("fishing", EquipmentSlot.Bait, bait, inventory, playerSkills.GetLevel("fishing")))
                ShowNotice($"{bait.DisplayName} on the hook · one is used each cast");
            else ShowNotice(bait.RequiredSkillLevel > playerSkills.GetLevel("fishing")
                ? $"{bait.DisplayName} needs Fishing level {bait.RequiredSkillLevel}"
                : $"Make some {bait.DisplayName} first");
            RefreshFishingPanel(force: true);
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
            foreach (var (area, tile, need) in fishingAreaTiles)
            {
                bool locked = area.RequiredLevel > level;
                string suited = SuitedRodName(area);
                tile.EnableInClassList("fishing-area--shown", area == fishingCast);
                tile.EnableInClassList("fishing-area--active", runner?.Current == area);
                tile.EnableInClassList("fishing-area--locked", locked);
                need.text = locked ? "Locked" : $"Fishing Lv {area.RequiredLevel}";
                tile.tooltip = locked
                    ? $"{area.DisplayName} is locked. Reach Fishing level {area.RequiredLevel} to fish here."
                    : $"{area.DisplayName}: any rod can fish here; a {suited} or better keeps the junk down.";
            }
            // The pickers: what is on now.
            fishingRodPickIcon.image = equipped?.Icon;
            fishingRodPickName.text = equipped != null ? equipped.DisplayName : "No rod equipped";
            fishingRodPickSub.text = equipped == null ? "Pick one of your rods"
                : $"bite every {BiteSecondsFor(equipped, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(fishingCast.CatchTableFor(equipped.ToolTier), bait):N0} XP per catch here";
            fishingRodPicker.EnableInClassList("fishing-picker--weak", equipped != null && equipped.ToolTier < fishingCast.SuitedRodTier);
            var onHook = EquippedBait();
            fishingBaitPickIcon.image = onHook?.Icon;
            fishingBaitPickName.text = onHook == null ? "No bait" : onHook.DisplayName;
            fishingBaitPickSub.text = onHook == null ? "Optional: fishing with the rod alone"
                : bait == null ? "None left: fishing without bait"
                : $"{inventory.Count(bait.Id):N0} left  ·  {bait.BaitEffectText}";
            fishingBaitPicker.EnableInClassList("fishing-picker--on", bait != null);

            foreach (var (item, count) in fishingCounts)
                count.text = inventory.Count(item.Id).ToString("N0");
        }

        private void DrawFishingTable(ItemDefinition rod, ItemDefinition equipped, ItemDefinition bait)
        {
            fishingDrawnRodId = rod?.Id;
            fishingDrawnEquippedId = equipped?.Id;
            fishingDrawnBaitId = bait?.Id;
            fishingTable.Clear();
            fishingCounts.Clear();
            UpdateCastCard(equipped ?? rod, bait);
            if (rod == null)
            {
                var none = new Label("No fishing rods yet.");
                none.AddToClassList("fishing__hint");
                fishingTable.Add(none);
                return;
            }

            // Header: the rod, its bite time and average XP, and what the player can do with it.
            var header = new VisualElement();
            header.AddToClassList("fishing-table__header");
            var icon = new Image { image = rod.Icon, scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("fishing-table__rod-icon");
            header.Add(icon);
            var titles = new VisualElement();
            titles.AddToClassList("fishing-table__titles");
            var title = new Label(rod.DisplayName);
            title.text = $"{rod.DisplayName}  ·  {fishingCast.DisplayName}";
            title.AddToClassList("fishing-table__title");
            titles.Add(title);
            var table = fishingCast.CatchTableFor(rod.ToolTier);
            var sub = new Label($"Fishing Lv {rod.RequiredSkillLevel}  ·  bite every {BiteSecondsFor(rod, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(table, bait):N0} XP per catch");
            sub.AddToClassList("fishing-table__sub");
            titles.Add(sub);
            if (bait != null)
            {
                var withBait = new Label($"Chances with {bait.DisplayName}: {bait.BaitEffectText}");
                withBait.AddToClassList("fishing-table__bait");
                titles.Add(withBait);
            }
            header.Add(titles);
            header.Add(FishingRodAction(rod, equipped));
            fishingTable.Add(header);

            if (rod.ToolTier < fishingCast.SuitedRodTier)
            {
                var weak = new Label($"The {rod.DisplayName} is weak for {fishingCast.DisplayName}: it snags a lot of junk here. A {SuitedRodName(fishingCast)} or better fishes it properly.");
                weak.AddToClassList("fishing-table__weak");
                fishingTable.Add(weak);
            }

            // The table itself, in three groups. The chance column is what the player compares.
            var lines = Enumerable.Range(0, table.Count).Where(i => table[i].item != null).ToList();
            AddCatchGroup(table, bait, "FISH", lines.Where(i => !table[i].junk && !table[i].rare), "");
            AddCatchGroup(table, bait, "JUNK", lines.Where(i => table[i].junk), "fishing-catch--junk");
            AddCatchGroup(table, bait, "RARE FINDS", lines.Where(i => table[i].rare), "fishing-catch--rare");

            float Share(System.Func<CatchEntry, bool> which) => lines.Where(i => which(table[i])).Sum(i => CatchOdds.Percent(table, i, bait));
            float rareShare = Share(c => c.rare);
            var summary = new Label($"{Chance(Share(c => !c.junk && !c.rare))} fish  ·  {Chance(Share(c => c.junk))} junk" +
                                    (rareShare > 0 ? $"  ·  {Chance(rareShare)} rare" : "  ·  no rare finds with this rod"));
            summary.AddToClassList("fishing-table__summary");
            fishingTable.Add(summary);
        }

        private void AddCatchGroup(IReadOnlyList<CatchEntry> table, ItemDefinition bait, string heading, IEnumerable<int> lines, string rowClass)
        {
            var list = lines.ToList();
            if (list.Count == 0) return;
            var caption = new VisualElement();
            caption.AddToClassList("fishing-catch__caption");
            foreach (var (text, cls) in new[] { (heading, "fishing-catch__name"), ("CHANCE", "fishing-catch__chance"), ("XP", "fishing-catch__xp"), ("BANK", "fishing-catch__bank") })
            {
                var label = new Label(text);
                label.AddToClassList(cls);
                caption.Add(label);
            }
            fishingTable.Add(caption);
            foreach (int line in list)
            {
                var entry = table[line];
                var row = new VisualElement();
                row.AddToClassList("fishing-catch");
                if (!string.IsNullOrEmpty(rowClass)) row.AddToClassList(rowClass);
                RegisterItemTooltip(row, entry.item);
                var nameBox = new VisualElement();
                nameBox.AddToClassList("fishing-catch__name");
                var icon = new Image { image = ItemImage(entry.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("fishing-catch__icon");
                nameBox.Add(icon);
                var name = new Label(entry.item.DisplayName.Replace("Raw ", "")) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("fishing-catch__label");
                nameBox.Add(name);
                row.Add(nameBox);
                float percent = CatchOdds.Percent(table, line, bait);
                var chance = new Label(Chance(percent));
                chance.AddToClassList("fishing-catch__chance");
                // Green when the bait raises a chance, grey when it lowers one.
                if (bait != null)
                {
                    float plain = CatchOdds.Percent(table, line, null);
                    chance.EnableInClassList("fishing-catch__chance--up", percent > plain + .005f);
                    chance.EnableInClassList("fishing-catch__chance--down", percent < plain - .005f);
                    chance.tooltip = $"{Chance(plain)} without bait";
                }
                row.Add(chance);
                var xp = new Label(entry.xp.ToString("N0"));
                xp.AddToClassList("fishing-catch__xp");
                row.Add(xp);
                var count = new Label();
                count.AddToClassList("fishing-catch__bank");
                row.Add(count);
                fishingCounts.Add((entry.item, count));
                fishingTable.Add(row);
            }
        }

        // 20%, 4.8%, 0.33%: enough digits to tell small chances apart.
        private static string Chance(float percent) =>
            percent >= 10 ? $"{percent:0.#}%" : $"{percent:0.0#}%";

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
                var equip = new Button(() =>
                {
                    if (equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, inventory, playerSkills.GetLevel("fishing")))
                    {
                        fishingPreviewRodId = null;
                        ShowNotice($"{rod.DisplayName} equipped for Fishing");
                        RefreshFishingPanel(force: true);
                    }
                    else ShowNotice("Your bank is full; make room before swapping rods.");
                }) { text = "Equip" };
                equip.AddToClassList("button");
                equip.AddToClassList("button--primary");
                equip.AddToClassList("fishing-table__equip");
                return equip;
            }
            var recipe = database?.Get("woodworking")?.Actions.FirstOrDefault(a => a != null && a.Item == rod);
            string how = rod.RequiredSkillLevel > level ? $"Needs Fishing {rod.RequiredSkillLevel}"
                : inventory.Count(rod.Id) > 0 ? "In your bank"
                : recipe != null ? $"Carve it: Woodworking {recipe.RequiredLevel}" : "Not owned";
            var state = new Label(how);
            state.AddToClassList("fishing-table__state");
            return state;
        }

        // The rod a water is meant for: weaker rods still fish there, but mostly bring up junk.
        private string SuitedRodName(SkillAction area) =>
            database?.ToolForTier("fishing", area.SuitedRodTier)?.DisplayName ?? "better rod";

        // The cast card: the equipped rod's bite time and XP, the water it fishes and the biggest fish it can catch.
        private void UpdateCastCard(ItemDefinition rod, ItemDefinition bait)
        {
            if (fishingCast == null || !cards.TryGetValue(fishingCast, out var card)) return;
            var info = card.Root.Q<Label>(className: "action-card__info");
            if (info != null)
                info.text = rod == null ? "Equip a fishing rod to cast"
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
