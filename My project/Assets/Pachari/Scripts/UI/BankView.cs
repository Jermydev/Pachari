using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The bank panel: a grid with one slot per bank slot (filled slots show the item and count,
    /// the rest are empty), slot usage and total value, and details for the selected item.
    /// </summary>
    public class BankView
    {
        private readonly VisualElement root;
        private readonly VisualElement grid;
        private readonly Label slotsLabel, valueLabel, itemName, itemInfo;
        private readonly VisualElement itemPanel;
        private readonly List<VisualElement> slotElements = new();

        private Inventory inventory;
        private SkillDatabase database;
        private string selectedItemId;

        public BankView(VisualElement root)
        {
            this.root = root;
            grid = root.Q("bank-grid");
            slotsLabel = root.Q<Label>("bank-slots");
            valueLabel = root.Q<Label>("bank-value");
            itemPanel = root.Q("bank-item");
            itemName = root.Q<Label>("bank-item-name");
            itemInfo = root.Q<Label>("bank-item-info");
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set { root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; if (value) Refresh(); }
        }

        public void Bind(Inventory newInventory, SkillDatabase newDatabase)
        {
            Unbind();
            inventory = newInventory;
            database = newDatabase;
            selectedItemId = null;
            inventory.Changed += OnChanged;

            grid.Clear();
            slotElements.Clear();
            for (int i = 0; i < inventory.Capacity; i++)
            {
                int index = i;
                var slot = new VisualElement();
                slot.AddToClassList("bank-slot");
                var name = new Label();
                name.AddToClassList("bank-slot__name");
                var count = new Label();
                count.AddToClassList("bank-slot__count");
                slot.Add(name);
                slot.Add(count);
                slot.RegisterCallback<ClickEvent>(_ => OnSlotClicked(index));
                grid.Add(slot);
                slotElements.Add(slot);
            }
            Refresh();
        }

        public void Unbind()
        {
            if (inventory != null) inventory.Changed -= OnChanged;
            inventory = null;
        }

        private void OnChanged(string itemId, long count)
        {
            if (Visible) Refresh();
        }

        private void OnSlotClicked(int index)
        {
            if (inventory == null || index >= inventory.UsedSlots) return;
            selectedItemId = inventory.Slots[index];
            Refresh();
        }

        public void Refresh()
        {
            if (inventory == null) return;
            if (selectedItemId != null && inventory.Count(selectedItemId) == 0) selectedItemId = null;

            long totalValue = 0;
            for (int i = 0; i < slotElements.Count; i++)
            {
                var slot = slotElements[i];
                var name = (Label)slot[0];
                var count = (Label)slot[1];

                if (i < inventory.UsedSlots)
                {
                    string id = inventory.Slots[i];
                    long n = inventory.Count(id);
                    var source = database != null ? database.FindSourceAction(id) : null;
                    var item = source != null ? source.Item : null;
                    if (item != null) totalValue += item.BaseValue * n;

                    slot.RemoveFromClassList("bank-slot--empty");
                    SetGroupClass(slot, source != null && source.Skill != null ? GroupClass(source.Skill.Group) : null);
                    slot.EnableInClassList("bank-slot--selected", id == selectedItemId);
                    name.text = item != null ? item.DisplayName : id;
                    count.text = ShortCount(n);
                }
                else
                {
                    SetGroupClass(slot, null);
                    slot.AddToClassList("bank-slot--empty");
                    slot.RemoveFromClassList("bank-slot--selected");
                    name.text = "";
                    count.text = "";
                }
            }

            slotsLabel.text = $"{inventory.UsedSlots} / {inventory.Capacity} slots";
            slotsLabel.EnableInClassList("bank__stat--full", inventory.IsFull);
            valueLabel.text = $"Value {totalValue:N0} gold";
            RefreshSelectedItem();
        }

        private void RefreshSelectedItem()
        {
            if (selectedItemId == null)
            {
                itemName.text = inventory.UsedSlots == 0 ? "Your bank is empty" : "Select an item";
                itemInfo.text = inventory.UsedSlots == 0
                    ? "Items you gather are stored here. Each different item uses one slot."
                    : "Click an item to see how many you have and what it's worth.";
                return;
            }

            var source = database != null ? database.FindSourceAction(selectedItemId) : null;
            var item = source != null ? source.Item : null;
            long n = inventory.Count(selectedItemId);
            itemName.text = item != null ? item.DisplayName : selectedItemId;
            string info = $"Owned: {n:N0}";
            if (item != null)
                info += $"  ·  Value: {item.BaseValue:N0} gold each  ·  Total: {item.BaseValue * n:N0} gold";
            if (source != null && source.Skill != null)
                info += $"\nGathered with {source.Skill.DisplayName} ({source.DisplayName}, level {source.RequiredLevel})";
            itemInfo.text = info;
        }

        // "bank-slot--gathering" etc., built once instead of on every refresh of every slot.
        private static readonly Dictionary<SkillGroup, string> GroupClasses = new();

        private static string GroupClass(SkillGroup group)
        {
            if (!GroupClasses.TryGetValue(group, out var name))
                GroupClasses[group] = name = $"bank-slot--{group.ToString().ToLowerInvariant()}";
            return name;
        }

        /// <summary>Swaps a slot's skill-group colour class; the current one is kept in userData.</summary>
        private static void SetGroupClass(VisualElement slot, string groupClass)
        {
            var current = slot.userData as string;
            if (current == groupClass) return;
            if (current != null) slot.RemoveFromClassList(current);
            if (groupClass != null) slot.AddToClassList(groupClass);
            slot.userData = groupClass;
        }

        /// <summary>1,234 · 12.3K · 4.56M — keeps counts inside a small slot.</summary>
        public static string ShortCount(long n)
        {
            if (n >= 1_000_000_000) return $"{n / 1_000_000_000d:0.##}B";
            if (n >= 1_000_000) return $"{n / 1_000_000d:0.##}M";
            if (n >= 10_000) return $"{n / 1_000d:0.#}K";
            return n.ToString("N0");
        }
    }
}
