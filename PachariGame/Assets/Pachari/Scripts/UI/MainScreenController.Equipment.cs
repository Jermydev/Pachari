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
    /// <summary>The equipment drawer: the paper-doll slots and cycling what is worn.</summary>
    public partial class MainScreenController
    {
        private void ToggleEquipmentDrawer()
        {
            if (selected == null || equipmentDrawer == null) return;
            bool open = equipmentDrawer.style.display != DisplayStyle.Flex;
            equipmentDrawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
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
            foreach (var row in EquipmentLayout)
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
                    var button = new Button(() => CycleEquipment(slot));
                    button.AddToClassList("equipment-doll__slot");
                    var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("equipment-doll__icon");
                    button.Add(icon);
                    var card = new EquipmentCard { Button = button, Icon = icon };
                    button.RegisterCallback<PointerEnterEvent>(_ => { hoveredSlot = slot; equipmentInfo.text = card.Info; });
                    button.RegisterCallback<PointerLeaveEvent>(_ => { hoveredSlot = null; equipmentInfo.text = EquipmentHint; });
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

        private const string EquipmentHint = "Hover a slot for details · click to cycle the gear you own";

        private void CycleEquipment(EquipmentSlot slot)
        {
            if (selected == null || database == null) return;
            string currentId = equipment.GetItemId(selected.Id, slot);
            var owned = new List<ItemDefinition>();
            foreach (var item in database.WearableBy(selected.Id))
            {
                if (item == null || !item.Fits(selected.Id, slot)) continue;
                if (inventory.Count(item.Id) > 0 || item.Id == currentId) owned.Add(item);
            }
            int index = owned.FindIndex(item => item.Id == currentId);
            bool changed;
            if (owned.Count == 0)
            {
                statusText.text = $"No {SlotName(slot).ToLowerInvariant()} in your bank yet";
                return;
            }
            int level = playerSkills.GetLevel(selected.Id);
            var eligible = owned.Where(item => item.RequiredSkillLevel <= level).ToList();
            if (eligible.Count == 0)
            {
                int required = owned.Min(item => item.RequiredSkillLevel);
                statusText.text = $"Requires {selected.DisplayName} level {required} to equip this gear";
                return;
            }
            index = eligible.FindIndex(item => item.Id == currentId);
            if (index < 0) changed = equipment.TryEquip(selected.Id, slot, eligible[0], inventory, level);
            else if (index + 1 < eligible.Count) changed = equipment.TryEquip(selected.Id, slot, eligible[index + 1], inventory, level);
            else changed = equipment.Unequip(selected.Id, slot, inventory);
            if (!changed) statusText.text = "Bank is full; make room before changing gear";
            else statusText.text = $"{selected.DisplayName} {SlotName(slot)} updated";
            RefreshEquipment();
            RefreshCards();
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
                card.Info = current != null
                    ? $"{SlotName(slot)}: {current.DisplayName}\n{BonusText(current)}"
                    : preview != null
                        ? $"{SlotName(slot)}: empty\nSet piece: {preview.DisplayName} · requires level {preview.RequiredSkillLevel}"
                        : $"{SlotName(slot)}: empty\nFind or craft gear for this slot";
                card.Button.tooltip = current != null ? $"{current.DisplayName} · click to cycle or unequip" : $"{SlotName(slot)} · empty";
            }
            if (equipmentInfo != null)
                equipmentInfo.text = hoveredSlot is { } shown && equipmentCards.TryGetValue(shown, out var hovered) ? hovered.Info : EquipmentHint;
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
            }
            combatPanel?.Refresh();
            RefreshCards();
        }

        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => "Weapon / Tool", EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2",
            _ => slot.ToString(),
        };
        private static string BonusText(ItemDefinition item)
        {
            string bonuses = $"+{item.SkillXpBonusPercent}% XP · −{item.ActionSpeedBonusPercent}% time · +{item.YieldBonusPercent}% yield";
            if (item.CombatPower > 0) bonuses += $" · +{item.CombatPower} combat power";
            if (item.CombatGuard > 0) bonuses += $" · +{item.CombatGuard} guard";
            return bonuses;
        }
    }
}
