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
        private readonly Image itemIcon;
        private readonly VisualElement itemPanel;
        private readonly List<SlotView> slotViews = new();

        private sealed class SlotView
        {
            public VisualElement Root;
            public Image Icon;
            public Label Name, Count;
        }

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
            itemIcon = root.Q<Image>("bank-item-icon");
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
            slotViews.Clear();
            for (int i = 0; i < inventory.Capacity; i++)
            {
                int index = i;
                var view = new SlotView
                {
                    Root = new VisualElement(),
                    // Behind the labels, so the count reads over the icon's corner.
                    Icon = new Image { scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore },
                    Name = new Label(),
                    Count = new Label(),
                };
                view.Root.AddToClassList("bank-slot");
                view.Icon.AddToClassList("bank-slot__icon");
                view.Name.AddToClassList("bank-slot__name");
                view.Count.AddToClassList("bank-slot__count");
                view.Root.Add(view.Icon);
                view.Root.Add(view.Name);
                view.Root.Add(view.Count);
                view.Root.RegisterCallback<ClickEvent>(_ => OnSlotClicked(index));
                grid.Add(view.Root);
                slotViews.Add(view);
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
            for (int i = 0; i < slotViews.Count; i++)
            {
                var view = slotViews[i];
                var slot = view.Root;
                var name = view.Name;
                var count = view.Count;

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
                    SetIcon(view.Icon, item != null ? item.Icon : null);
                }
                else
                {
                    SetGroupClass(slot, null);
                    slot.AddToClassList("bank-slot--empty");
                    slot.RemoveFromClassList("bank-slot--selected");
                    name.text = "";
                    count.text = "";
                    SetIcon(view.Icon, null);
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
                SetIcon(itemIcon, null);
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
            SetIcon(itemIcon, item != null ? item.Icon : null);
            string info = $"Owned: {n:N0}";
            if (item != null)
                info += $"  ·  Value: {item.BaseValue:N0} gold each  ·  Total: {item.BaseValue * n:N0} gold";
            if (source != null && source.Skill != null)
                info += $"\nGathered with {source.Skill.DisplayName} ({source.DisplayName}, level {source.RequiredLevel})";
            itemInfo.text = info;
        }

        /// <summary>Shows the icon, or hides the element for items that have none yet.</summary>
        private static void SetIcon(Image image, UnityEngine.Texture2D icon)
        {
            if (image == null) return;
            if (image.image != icon) image.image = icon;
            var display = icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (image.style.display != display) image.style.display = display;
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
