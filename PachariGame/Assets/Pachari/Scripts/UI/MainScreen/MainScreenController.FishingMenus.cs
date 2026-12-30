using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The menus to choose a rod and a bait on the fishing page.</summary>
    public partial class MainScreenController
    {
        // The rod and bait pickers, and the menu one of them has open (null when closed).
        private VisualElement fishingRodPicker, fishingBaitPicker, fishingMenu;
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
            if (fishingMenu != null) HideEquipmentTooltip();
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
            HideEquipmentTooltip();
            fishingMenu = new VisualElement();
            fishingMenu.AddToClassList("fishing-menu");
            var local = fishingPanel.WorldToLocal(new Vector2(picker.worldBound.xMin, picker.worldBound.yMax));
            fishingMenu.style.left = local.x;
            fishingMenu.style.top = local.y + 4;
            var heading = new Label(title);
            heading.AddToClassList("fishing-menu__title");
            fishingMenu.Add(heading);
            fishingPanel.Add(fishingMenu);
            var menu = fishingMenu;
            menu.RegisterCallback<GeometryChangedEvent>(_ => FitFishingMenu(menu));
            return fishingMenu;
        }

        private const float FishingMenuWidth = 480f; // of one column, as in MainScreen.uss

        /// <summary>A list that would end below the page stands in two columns. Set here and not by a class, so that it is right in its first picture.</summary>
        private void FitFishingMenu(VisualElement menu)
        {
            var page = skillDetail;
            if (phoneLayout || page == null) return;
            if (fishingFront != null) KeepOnPage();
            if (menu.style.flexWrap == Wrap.Wrap || menu.worldBound.yMax <= page.worldBound.yMax && menu.layout.height <= page.layout.height - 8f) return;
            menu.style.width = 2f * FishingMenuWidth;
            menu.style.flexDirection = FlexDirection.Row;
            menu.style.flexWrap = Wrap.Wrap;
            foreach (var line in menu.Children()) line.style.width = Length.Percent(line.ClassListContains("fishing-menu__row") ? 50f : 100f);

            // The two words stand in the middle of the page, so a list below them moves up and to the left until all of it is seen.
            void KeepOnPage()
            {
                float over = menu.worldBound.xMax - page.worldBound.xMax + 24f, below = menu.worldBound.yMax - page.worldBound.yMax + 6f;
                if (over > 1f) menu.style.left = Mathf.Max(0f, menu.layout.x - over);
                if (below > 1f) menu.style.top = Mathf.Max(0f, menu.layout.y - below);
            }
        }

        // One menu line: icon, name, a detail line and a state on the right.
        private void FishingMenuRow(VisualElement menu, ItemDefinition item, Texture2D icon, string name, string detail, string state,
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
            RegisterItemTooltip(row, item);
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
            var menu = OpenFishingMenu(fishingRodPicker, $"YOUR RODS  ·  at {SpotName(fishingCast)}");
            if (menu == null) return;
            var equipped = EquippedFishingRod();
            var bait = ActiveBait();
            int level = playerSkills.GetLevel("fishing");
            var rods = FishingRods();
            bool Owned(ItemDefinition rod) => rod == equipped || inventory.Count(rod.Id) > 0;
            string Detail(ItemDefinition rod)
            {
                if (rod.ToolTier < fishingCast.RequiredToolTier) return $"can't fish here  ·  needs {SuitedRodName(fishingCast)} or better";
                var table = fishingCast.CatchTableFor(rod.ToolTier);
                float junk = Enumerable.Range(0, table.Count).Where(i => table[i].junk).Sum(i => CatchOdds.Percent(table, i, bait));
                return $"bite {BiteSecondsFor(rod, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(table, bait):N0} XP  ·  {junk:0}% junk";
            }
            foreach (var rod in rods.Where(Owned).Reverse())
            {
                var chosen = rod;
                bool tooLow = rod.RequiredSkillLevel > level;
                FishingMenuRow(menu, rod, rod.Icon, rod.DisplayName, Detail(rod),
                    rod == equipped ? "EQUIPPED" : tooLow ? $"{(phoneLayout ? "Needs Lv" : "Requires level")} {rod.RequiredSkillLevel}" : "Equip",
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
                            // No spot picked, or the shown one is out of the new rod's reach: show the best one it can fish.
                            if (fishingAreaId == null || chosen.ToolTier < fishingCast.RequiredToolTier)
                            {
                                if (chosen.ToolTier < fishingCast.RequiredToolTier) fishingAreaId = null;
                                BuildActionCards();
                                return;
                            }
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
                bool known = RodKnown(rod);
                FishingMenuRow(menu, known ? rod : null, rod.Icon, RodLabel(rod), Detail(rod),
                    recipe != null ? $"{(phoneLayout ? "Woodworking" : "Requires Woodworking level")} {recipe.RequiredLevel}" : "Not owned", fishingPreviewRodId == rod.Id, false, () =>
                    {
                        fishingPreviewRodId = chosen.Id;
                        RefreshFishingPanel(force: true);
                    });
                if (!known && menu.childCount > 0)
                    foreach (var image in menu[menu.childCount - 1].Query<Image>().ToList()) image.tintColor = UnknownRodTint;
            }
            int more = allOthers.Count - others.Count;
            if (more > 0) AddFishingMenuSection(menu, $"+ {more} more {(more == 1 ? "rod" : "rods")} to carve in Woodworking");
        }

        // The bait menu: no bait, then every bait with its effect and how many are ready.
        private void OpenBaitMenu()
        {
            var menu = OpenFishingMenu(fishingBaitPicker, "BAIT  ·  optional, each cast uses one  ·  made in Cooking");
            if (menu == null) return;
            var onHook = EquippedBait();
            int level = playerSkills.GetLevel("fishing");
            FishingMenuRow(menu, null, null, "No bait", "Fish with the rod alone. Bait only changes the odds.",
                onHook == null ? "IN USE" : "Use", onHook == null, true, () => { if (EquippedBait() != null) ToggleBait(null); });
            var baits = database.EquipmentFor("fishing").Where(i => i != null && i.IsBait)
                .OrderBy(b => b.RequiredSkillLevel).ToList();
            foreach (var bait in baits)
            {
                var chosen = bait;
                long count = inventory.Count(bait.Id);
                bool tooLow = bait.RequiredSkillLevel > level;
                string state = bait == onHook ? "IN USE" : tooLow ? $"{(phoneLayout ? "Needs Lv" : "Requires level")} {bait.RequiredSkillLevel}" : count > 0 ? "Use" : "Cook some";
                FishingMenuRow(menu, bait, bait.Icon, $"{bait.DisplayName}  ·  {(count > 0 ? $"{count:N0} ready" : "none made")}", bait.BaitEffectText,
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
    }
}
