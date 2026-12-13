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
    /// <summary>The equipment drawer, bank-backed item picker, and equipped slot display.</summary>
    public partial class MainScreenController
    {
        private VisualElement equipmentTooltip, equipmentTooltipHost, equipmentTooltipStats;
        private VisualElement equipmentTooltipDetails;
        private Image equipmentTooltipIcon;
        private Label equipmentTooltipName, equipmentTooltipRarity;
        private Label equipmentTooltipValue;
        private VisualElement equipmentTooltipAnchor;
        private IVisualElementScheduledItem equipmentTooltipHideSchedule;

        private void BuildEquipmentTooltip(VisualElement root)
        {
            if (root == null || equipmentTooltipHost == root) return;
            equipmentTooltipHost = root;
            equipmentTooltip = new VisualElement { pickingMode = PickingMode.Position };
            equipmentTooltip.AddToClassList("equipment-tooltip");
            var header = new VisualElement();
            header.AddToClassList("equipment-tooltip__header");
            equipmentTooltipIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            equipmentTooltipIcon.AddToClassList("equipment-tooltip__icon");
            var title = new VisualElement();
            title.AddToClassList("equipment-tooltip__title");
            equipmentTooltipName = new Label();
            equipmentTooltipName.AddToClassList("equipment-tooltip__name");
            equipmentTooltipRarity = new Label();
            equipmentTooltipRarity.AddToClassList("equipment-tooltip__rarity");
            title.Add(equipmentTooltipName);
            title.Add(equipmentTooltipRarity);
            var value = new VisualElement();
            value.AddToClassList("equipment-tooltip__value");
            var coin = new VisualElement();
            coin.AddToClassList("equipment-tooltip__coin");
            equipmentTooltipValue = new Label();
            equipmentTooltipValue.AddToClassList("equipment-tooltip__value-label");
            value.Add(coin);
            value.Add(equipmentTooltipValue);
            header.Add(equipmentTooltipIcon);
            header.Add(title);
            header.Add(value);
            equipmentTooltipStats = new VisualElement();
            equipmentTooltipStats.AddToClassList("equipment-tooltip__stats");
            equipmentTooltipDetails = new VisualElement();
            equipmentTooltipDetails.AddToClassList("equipment-tooltip__details");
            equipmentTooltip.Add(header);
            equipmentTooltip.Add(equipmentTooltipStats);
            equipmentTooltip.Add(equipmentTooltipDetails);
            equipmentTooltip.style.position = Position.Absolute;
            equipmentTooltip.style.display = DisplayStyle.None;
            equipmentTooltip.RegisterCallback<PointerEnterEvent>(_ => CancelEquipmentTooltipHide());
            equipmentTooltip.RegisterCallback<PointerLeaveEvent>(_ => ScheduleEquipmentTooltipHide());
            equipmentTooltip.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.size != evt.oldRect.size) PositionEquipmentTooltip();
            });
            root.Add(equipmentTooltip);
            root.RegisterCallback<GeometryChangedEvent>(_ => PositionEquipmentTooltip());
        }

        private void RegisterItemTooltip(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            element.RegisterCallback<PointerEnterEvent>(_ => ShowEquipmentTooltip(item, element), TrickleDown.TrickleDown);
            element.RegisterCallback<PointerLeaveEvent>(_ => ScheduleEquipmentTooltipHide(), TrickleDown.TrickleDown);
            // Game-view input can arrive through the mouse event path on some platforms,
            // while bank and editor-hosted UI use pointer events. Support both paths.
            element.RegisterCallback<MouseEnterEvent>(_ => ShowEquipmentTooltip(item, element), TrickleDown.TrickleDown);
            element.RegisterCallback<MouseLeaveEvent>(_ => ScheduleEquipmentTooltipHide(), TrickleDown.TrickleDown);
            element.RegisterCallback<PointerMoveEvent>(_ => ShowEquipmentTooltip(item, element));
            element.RegisterCallback<MouseMoveEvent>(_ => ShowEquipmentTooltip(item, element));
        }

        private void ShowEquipmentTooltip(ItemDefinition item, VisualElement anchor)
        {
            if (item == null || anchor == null || equipmentTooltip == null)
            {
                HideEquipmentTooltip();
                return;
            }
            if (equipmentTooltipAnchor == anchor && equipmentTooltip.style.display == DisplayStyle.Flex) return;
            CancelEquipmentTooltipHide();
            equipmentTooltipAnchor = anchor;
            equipmentTooltipIcon.image = ItemImage(item);
            equipmentTooltipName.text = item.DisplayName;
            equipmentTooltipRarity.text = item.Rarity;
            SetDisplay(equipmentTooltipRarity, !string.IsNullOrWhiteSpace(item.Rarity));
            equipmentTooltipValue.text = item.BaseValue > 0 ? item.BaseValue.ToString("N0") : "—";
            equipmentTooltipValue.parent.tooltip = item.BaseValue > 0 ? $"Worth {item.BaseValue:N0} gold" : "No shop value";
            equipmentTooltipStats.Clear();
            if (item.IsEquipment && item.RequiredSkillLevel > 0)
                AddEquipmentTooltipStat("Level", item.RequiredSkillLevel.ToString());
            if (item.SkillXpBonusPercent > 0) AddEquipmentTooltipStat("XP", $"+{item.SkillXpBonusPercent}%");
            if (item.ActionSpeedBonusPercent > 0) AddEquipmentTooltipStat("Action time", $"−{item.ActionSpeedBonusPercent}%");
            if (item.YieldBonusPercent > 0) AddEquipmentTooltipStat("Yield", $"+{item.YieldBonusPercent}%");
            if (item.ToolTier > 0) AddEquipmentTooltipStat("Tool tier", item.ToolTier.ToString());
            if (item.BiteSeconds > 0) AddEquipmentTooltipStat("Bite every", $"{item.BiteSeconds:0.#}s");
            if (item.IsBait) AddEquipmentTooltipStat("Bait", item.BaitEffectText);
            if (item.CombatPower > 0) AddEquipmentTooltipStat("Combat power", $"+{item.CombatPower}");
            if (item.AutoPotionThresholdBonus > 0) AddEquipmentTooltipStat("Auto-potion threshold", $"+{item.AutoPotionThresholdBonus} percentage points");
            if (item.CombatGuard > 0) AddEquipmentTooltipStat("Combat guard", $"+{item.CombatGuard}");
            var armourSet = SmithingArmourSet.ForPiece(item.Id);
            if (armourSet != null)
            {
                int worn = armourSet.CountWorn(equipment);
                AddEquipmentTooltipStat($"{armourSet.Name} set", $"{worn}/4 equipped");
                AddEquipmentTooltipStat(worn == 4 ? "Active bonus" : "Full set bonus", armourSet.Effect);
            }
            if (item.HealingAmount > 0) AddEquipmentTooltipStat("Healing", $"{item.HealingAmount} HP");
            if (item.HasSkillBuff)
            {
                string buffSkill = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                string parts = item.SkillBuffXpPercent > 0 ? $"+{item.SkillBuffXpPercent}% XP" : "";
                if (item.SkillBuffActionSpeedPercent > 0)
                    parts += (parts.Length > 0 ? " · " : "") + $"−{item.SkillBuffActionSpeedPercent}% time";
                AddEquipmentTooltipStat($"{buffSkill} buff", $"{parts} · {item.SkillBuffDurationSeconds / 60} min");
            }
            var dungeon = database?.DungeonForChest(item.Id);
            if (dungeon != null)
            {
                AddEquipmentTooltipStat("From", dungeon.DisplayName);
                AddEquipmentTooltipStat("Open in bank", "One reward");
                foreach (var drop in dungeon.ChestDrops)
                {
                    string amount = drop.MinimumQuantity == drop.MaximumQuantity
                        ? $"×{drop.MinimumQuantity}" : $"×{drop.MinimumQuantity}–{drop.MaximumQuantity}";
                    AddEquipmentTooltipStat($"{drop.Item.DisplayName}  {amount}", $"{drop.ChancePercent}%", drop.Item.Icon);
                }
            }
            else if (item.IsChest)
            {
                AddEquipmentTooltipStat("Open in bank", item.ChestRolls > 1 ? $"{item.ChestRolls} finds, each rolled" : "One find");
                foreach (var drop in item.ChestLoot.Where(d => d.item != null).OrderByDescending(d => d.chancePercent))
                {
                    string amount = drop.minimum == drop.maximum ? $"×{drop.minimum}" : $"×{drop.minimum}–{drop.maximum}";
                    AddEquipmentTooltipStat($"{drop.item.DisplayName}  {amount}", $"{drop.chancePercent:0.#}%", drop.item.Icon);
                }
            }

            equipmentTooltipDetails.Clear();
            // The chest rows already show the dungeon and every possible result.
            SetDisplay(equipmentTooltipDetails, dungeon == null);
            SetDisplay(equipmentTooltipValue.parent, dungeon == null || item.BaseValue > 0);
            if (dungeon == null)
            {
                foreach (var section in ItemCatalog.GetVisualProvenance(item, database))
                {
                    var group = new VisualElement();
                    group.AddToClassList("equipment-tooltip__section");
                    var heading = new Label(section.Title);
                    heading.AddToClassList("equipment-tooltip__section-title");
                    var entries = new VisualElement();
                    entries.AddToClassList("equipment-tooltip__section-icons");
                    group.Add(heading);
                    if (section.Entries.Count == 0)
                    {
                        var empty = new Label(section.EmptyText);
                        empty.AddToClassList("equipment-tooltip__section-empty");
                        entries.Add(empty);
                    }
                    else
                    {
                        foreach (var entry in section.Entries)
                            AddEquipmentTooltipProvenanceChip(entries, entry);
                    }
                    group.Add(entries);
                    equipmentTooltipDetails.Add(group);
                }
            }
            equipmentTooltip.style.display = DisplayStyle.Flex;
            equipmentTooltip.BringToFront();
            equipmentTooltip.schedule.Execute(PositionEquipmentTooltip).StartingIn(0);
        }

        private void AddEquipmentTooltipStat(string label, string value, Texture2D rewardIcon = null)
        {
            var row = new VisualElement();
            row.AddToClassList("equipment-tooltip__stat");
            if (rewardIcon != null)
            {
                row.AddToClassList("equipment-tooltip__stat--drop");
                var icon = new Image { image = rewardIcon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("equipment-tooltip__drop-icon");
                row.Add(icon);
            }
            var name = new Label(label);
            name.AddToClassList("equipment-tooltip__stat-name");
            var amount = new Label(value);
            amount.AddToClassList("equipment-tooltip__stat-value");
            row.Add(name);
            row.Add(amount);
            equipmentTooltipStats.Add(row);
        }

        private static void AddEquipmentTooltipProvenanceChip(VisualElement container, ItemProvenanceVisual entry)
        {
            var chip = new VisualElement { tooltip = BuildProvenanceTooltip(entry) };
            chip.AddToClassList("equipment-tooltip__source-chip");
            if (entry.Icon != null)
            {
                var icon = new Image { image = entry.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("equipment-tooltip__source-icon");
                chip.Add(icon);
            }
            else
            {
                string glyph = entry.Name.IndexOf("shop", StringComparison.OrdinalIgnoreCase) >= 0 ? "G" :
                    entry.Name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) >= 0 ? "C" : "?";
                var fallback = new Label(glyph) { pickingMode = PickingMode.Ignore };
                fallback.AddToClassList("equipment-tooltip__source-fallback");
                chip.Add(fallback);
            }
            container.Add(chip);
        }

        private static string BuildProvenanceTooltip(ItemProvenanceVisual entry)
        {
            if (entry == null) return string.Empty;
            var details = entry.Details.Where(detail => !string.IsNullOrWhiteSpace(detail));
            string joined = string.Join("\n", details);
            return string.IsNullOrWhiteSpace(joined) ? entry.Name : $"{entry.Name}\n{joined}";
        }

        private void PositionEquipmentTooltip()
        {
            if (equipmentTooltip?.style.display != DisplayStyle.Flex || equipmentTooltipAnchor == null) return;
            var anchorPosition = equipmentTooltipHost.WorldToLocal(equipmentTooltipAnchor.worldBound.position);
            float width = Mathf.Max(280, equipmentTooltip.resolvedStyle.width);
            float height = Mathf.Max(100, equipmentTooltip.resolvedStyle.height);
            float hostWidth = equipmentTooltipHost.contentRect.width;
            float hostHeight = equipmentTooltipHost.contentRect.height;
            if (!float.IsFinite(width) || !float.IsFinite(height)) return;
            float left = anchorPosition.x + equipmentTooltipAnchor.worldBound.width + 10;
            if (left + width > hostWidth - 8) left = anchorPosition.x - width - 10;
            float top = anchorPosition.y;
            if (left < 8)
            {
                // A wide action or bank footer leaves room above or below instead.
                left = anchorPosition.x;
                top = anchorPosition.y >= height + 12 ? anchorPosition.y - height - 5
                    : anchorPosition.y + equipmentTooltipAnchor.worldBound.height + 5;
            }
            if (top + height > hostHeight - 8) top = hostHeight - height - 8;
            equipmentTooltip.style.left = Mathf.Clamp(left, 8, Mathf.Max(8, hostWidth - width - 8));
            equipmentTooltip.style.top = Mathf.Clamp(top, 8, Mathf.Max(8, hostHeight - height - 8));
        }

        private void HideEquipmentTooltip()
        {
            CancelEquipmentTooltipHide();
            if (equipmentTooltip != null) equipmentTooltip.style.display = DisplayStyle.None;
            equipmentTooltipAnchor = null;
        }

        private void ScheduleEquipmentTooltipHide()
        {
            if (equipmentTooltip == null) return;
            CancelEquipmentTooltipHide();
            equipmentTooltipHideSchedule = equipmentTooltip.schedule.Execute(() =>
            {
                equipmentTooltipHideSchedule = null;
                HideEquipmentTooltip();
            }).StartingIn(180);
        }

        private void CancelEquipmentTooltipHide()
        {
            equipmentTooltipHideSchedule?.Pause();
            equipmentTooltipHideSchedule = null;
        }

        private void ShowSkillEquipmentTooltip(EquipmentSlot slot, VisualElement anchor)
        {
            if (selected == null || equipment == null || database == null)
            {
                HideEquipmentTooltip();
                return;
            }
            ShowEquipmentTooltip(database.FindItem(equipment.GetItemId(selected.Id, slot)), anchor);
        }

        private void ToggleEquipmentDrawer()
        {
            if (selected == null || equipmentDrawer == null) return;
            bool open = equipmentDrawer.style.display != DisplayStyle.Flex;
            equipmentDrawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open)
            {
                CloseSkillEquipmentPicker();
                hoveredSlot = null;
                HideEquipmentTooltip();
            }
            if (open) equipmentDrawer.BringToFront();   // draw over the skill header and action cards
            equipmentToggle.text = open ? "Hide Equipment" : "Equipment";
        }

        private void BuildEquipment()
        {
            equipmentList.Clear();
            equipmentCards.Clear();
            hoveredSlot = null;
            var doll = new VisualElement();
            doll.AddToClassList("equipment-doll");
            foreach (var row in selected?.Id == "fishing" ? FishingEquipmentLayout : EquipmentLayout)
            {
                var line = new VisualElement();
                line.AddToClassList("equipment-doll__row");
                foreach (var cell in row)
                {
                    if (cell is not EquipmentSlot slot)
                    {
                        var gap = new VisualElement();
                        gap.AddToClassList("equipment-doll__gap");
                        line.Add(gap);
                        continue;
                    }
                    var button = new Button(() => OpenSkillEquipmentPicker(slot));
                    button.AddToClassList("equipment-doll__slot");
                    var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("equipment-doll__icon");
                    button.Add(icon);
                    var card = new EquipmentCard { Button = button, Icon = icon };
                    button.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        hoveredSlot = slot;
                        equipmentInfo.text = card.Info;
                        ShowSkillEquipmentTooltip(slot, button);
                    }, TrickleDown.TrickleDown);
                    button.RegisterCallback<PointerLeaveEvent>(_ =>
                    {
                        hoveredSlot = null;
                        equipmentInfo.text = EquipmentHint;
                        ScheduleEquipmentTooltipHide();
                    }, TrickleDown.TrickleDown);
                    line.Add(button);
                    equipmentCards[slot] = card;
                }
                doll.Add(line);
            }
            equipmentList.Add(doll);
            equipmentInfo = new Label(EquipmentHint);
            equipmentInfo.AddToClassList("equipment-doll__info");
            equipmentList.Add(equipmentInfo);
        }

        private const string EquipmentHint = "Hover a slot for details · click to choose gear from your bank";

        private void OpenSkillEquipmentPicker(EquipmentSlot slot)
        {
            if (selected == null || database == null || inventory == null || IsCombatSkill(selected.Id)
                || skillEquipmentModal == null) return;
            HideEquipmentTooltip();
            skillEquipmentPickerSlot = slot;
            skillEquipmentTitle.text = $"{selected.DisplayName} {PickerSlotName(slot)}";
            skillEquipmentCaption.text = "Only compatible items in your bank are shown. Gear above your level is locked.";
            if (skillEquipmentSearch != null) skillEquipmentSearch.value = string.Empty;
            skillEquipmentModal.style.display = DisplayStyle.Flex;
            skillEquipmentModal.BringToFront();
            RefreshSkillEquipmentPicker();
        }

        private void RefreshSkillEquipmentPicker()
        {
            if (skillEquipmentModal?.style.display != DisplayStyle.Flex || selected == null || database == null
                || inventory == null || skillEquipmentPickerSlot is not EquipmentSlot slot
                || skillEquipmentPickerItems == null) return;

            skillEquipmentPickerDirty = false;
            skillEquipmentPickerItems.Clear();
            var candidates = new List<(ItemDefinition Item, long Count)>();
            foreach (var entry in inventory.All)
            {
                if (entry.Value <= 0) continue;
                var item = database.FindItem(entry.Key);
                if (item != null && item.Fits(selected.Id, slot)) candidates.Add((item, entry.Value));
            }
            candidates.Sort((a, b) =>
            {
                int levelOrder = a.Item.RequiredSkillLevel.CompareTo(b.Item.RequiredSkillLevel);
                return levelOrder != 0 ? levelOrder : string.Compare(a.Item.DisplayName, b.Item.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            string query = skillEquipmentSearch?.value?.Trim() ?? string.Empty;
            int level = playerSkills.GetLevel(selected.Id);
            int shown = 0;
            foreach (var candidate in candidates)
            {
                var item = candidate.Item;
                if (!string.IsNullOrEmpty(query) && item.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown++;
                var choice = new Button(() => EquipFromSkillEquipmentPicker(item));
                choice.AddToClassList("skill-equipment-choice");
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("skill-equipment-choice__icon");
                var details = new VisualElement();
                details.AddToClassList("skill-equipment-choice__details");
                var name = new Label(item.DisplayName);
                name.AddToClassList("skill-equipment-choice__name");
                string requirement = item.RequiredSkillLevel > level
                    ? $"Requires {selected.DisplayName} level {item.RequiredSkillLevel}"
                    : $"Requires level {item.RequiredSkillLevel}";
                var info = new Label($"{requirement} · {BonusText(item)}");
                info.AddToClassList("skill-equipment-choice__info");
                details.Add(name);
                details.Add(info);
                var count = new Label($"×{candidate.Count}");
                count.AddToClassList("skill-equipment-choice__count");
                choice.Add(icon);
                choice.Add(details);
                choice.Add(count);
                RegisterItemTooltip(choice, item);
                choice.tooltip = item.RequiredSkillLevel > level
                    ? $"Requires {selected.DisplayName} level {item.RequiredSkillLevel}"
                    : $"Equip {item.DisplayName}";
                choice.SetEnabled(item.RequiredSkillLevel <= level);
                skillEquipmentPickerItems.Add(choice);
            }

            if (skillEquipmentCount != null)
                skillEquipmentCount.text = $"{shown} {(shown == 1 ? "item" : "items")} in bank";
            string equippedId = equipment?.GetItemId(selected.Id, slot);
            if (skillEquipmentUnequip != null) skillEquipmentUnequip.SetEnabled(!string.IsNullOrEmpty(equippedId));
        }

        private void EquipFromSkillEquipmentPicker(ItemDefinition item)
        {
            if (selected == null || item == null || skillEquipmentPickerSlot is not EquipmentSlot slot
                || inventory == null || equipment == null || database == null) return;
            int level = playerSkills.GetLevel(selected.Id);
            if (!item.Fits(selected.Id, slot) || inventory.Count(item.Id) < 1)
            {
                skillEquipmentCaption.text = "That item is no longer available in your bank.";
                RefreshSkillEquipmentPicker();
                return;
            }
            if (!equipment.TryEquip(selected.Id, slot, item, inventory, level))
            {
                skillEquipmentCaption.text = item.RequiredSkillLevel > level
                    ? $"Requires {selected.DisplayName} level {item.RequiredSkillLevel}."
                    : "Your bank is full; make room before swapping this gear.";
                return;
            }
            ShowNotice($"{item.DisplayName} equipped for {selected.DisplayName}");
            CloseSkillEquipmentPicker();
        }

        private void UnequipFromSkillEquipmentPicker()
        {
            if (selected == null || skillEquipmentPickerSlot is not EquipmentSlot slot || equipment == null || inventory == null) return;
            if (!equipment.Unequip(selected.Id, slot, inventory))
            {
                skillEquipmentCaption.text = "Your bank is full; make room before unequipping this gear.";
                return;
            }
            ShowNotice($"{selected.DisplayName} {PickerSlotName(slot)} unequipped");
            CloseSkillEquipmentPicker();
        }

        private void CloseSkillEquipmentPicker()
        {
            if (skillEquipmentModal != null) skillEquipmentModal.style.display = DisplayStyle.None;
            skillEquipmentPickerSlot = null;
            skillEquipmentPickerDirty = false;
        }

        private void OnSkillEquipmentModalPointerDown(PointerDownEvent evt)
        {
            if (evt.target == skillEquipmentModal) CloseSkillEquipmentPicker();
        }

        private void RefreshEquipment()
        {
            if (selected == null || equipment == null || database == null || equipmentCards.Count == 0) return;
            foreach (var (slot, card) in equipmentCards)
            {
                string currentId = equipment.GetItemId(selected.Id, slot);
                var current = database.FindItem(currentId);
                ItemDefinition preview = null;
                foreach (var item in selected.EquipmentItems)
                    if (item != null && item.EquipmentSlot == slot) { preview = item; break; }
                card.Icon.image = current != null ? current.Icon : EquipmentSlotIcons.For(slot);
                card.Button.EnableInClassList("equipment-doll__slot--filled", current != null);
                card.Info = current != null && current.IsBait
                    ? $"Bait: {current.DisplayName} · {inventory.Count(current.Id):N0} left (one per cast)\n{BonusText(current)}"
                    : current != null
                    ? $"{SlotName(slot)}: {current.DisplayName}\n{BonusText(current)}"
                    : preview != null
                        ? $"{SlotName(slot)}: empty\nSet piece: {preview.DisplayName} · requires level {preview.RequiredSkillLevel}"
                        : slot == EquipmentSlot.Bait
                            ? "Bait: none (optional)\nCook bait in Cooking (Bait tab) from worms and raw meat"
                            : $"{SlotName(slot)}: empty\nFind or craft gear for this slot";
                card.Button.tooltip = current != null ? $"{current.DisplayName} · click to choose gear or unequip" : $"{SlotName(slot)} · click to choose gear from your bank";
            }
            if (equipmentInfo != null)
                equipmentInfo.text = hoveredSlot is { } shown && equipmentCards.TryGetValue(shown, out var hovered) ? hovered.Info : EquipmentHint;
            if (hoveredSlot is { } tooltipSlot && equipmentCards.TryGetValue(tooltipSlot, out var tooltipCard))
            {
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) HideEquipmentTooltip();
                else ShowSkillEquipmentTooltip(tooltipSlot, tooltipCard.Button);
            }
            int xp = equipment.SkillXpBonusPercent(selected.Id, database);
            int speed = equipment.ActionSpeedBonusPercent(selected.Id, database);
            int yield = equipment.YieldBonusPercent(selected.Id, database);
            equipmentBonuses.text = xp + speed + yield == 0 ? "No bonuses yet · gear is unique to each skill, rings fit any" : $"Equipped bonuses  ·  +{xp}% XP  ·  −{speed}% action time  ·  +{yield}% yield";
        }

        private void OnEquipmentChanged(string skillId)
        {
            if (selected != null && selected.Id == skillId)
            {
                RefreshEquipment();
                QueueForecastRefresh();
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) skillEquipmentPickerDirty = true;
            }
            combatPanel?.Refresh();
            RefreshCards();
            RefreshCraftingPanels();
        }

        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => "Weapon / Tool", EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2",
            _ => slot.ToString(),
        };
        private static string PickerSlotName(EquipmentSlot slot) => slot == EquipmentSlot.Tool ? "Tool" : SlotName(slot);
        private static string BonusText(ItemDefinition item)
        {
            if (item.IsBait) return item.BaitEffectText;
            string bonuses = $"+{item.SkillXpBonusPercent}% XP · −{item.ActionSpeedBonusPercent}% time · +{item.YieldBonusPercent}% yield";
            if (item.CombatPower > 0) bonuses += $" · +{item.CombatPower} combat power";
            if (item.CombatGuard > 0) bonuses += $" · +{item.CombatGuard} guard";
            return bonuses;
        }
    }
}
