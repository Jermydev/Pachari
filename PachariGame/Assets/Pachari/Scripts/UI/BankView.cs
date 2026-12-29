using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The bank panel: a grid with one slot per bank slot (filled slots show the item and count,
    /// the rest are empty), slot usage and total value, and details for the selected item.
    /// </summary>
    public sealed partial class BankView
    {
        private readonly VisualElement root;
        private readonly VisualElement grid;
        private readonly VisualElement tabs, emptyTab;
        private string activeTab;
        private readonly Label slotsLabel, valueLabel, itemName, itemInfo;
        private readonly Image itemIcon;
        private readonly VisualElement itemPanel;
        private readonly Button useFoodButton, openChestButton, sellTypedButton, lockButton, autoSellButton, pinButton, infoButton;
        private readonly Button raidGearButton;
        private readonly RaidGearList raidGear;
        private bool raidGearOpen;
        private readonly VisualElement sellPanel, sellChoices;
        private readonly TextField searchField, sellAmountField;
        private readonly DropdownField sortField;
        // Remembered while the game runs, so the bank opens the way the player left it.
        private static BankSortMode sortMode = BankSortMode.Newest;
        private static string searchText = "";
        private static readonly WeakReference<Inventory> searchedIn = new(null);
        private readonly Button openAllButton;
        private const int MostOpenedAtOnce = 1000;
        /// <summary>Opens up to this many of a chest, geode or hollow log (GameSession.Open).</summary>
        public Func<string, int, ChestOpening> OpenChest { get; set; }
        // What the last item chest held, shown until another item is picked.
        private string lastChestFinds, lastChestId;
        private readonly Label foodBuffStatus;
        private readonly List<SlotView> slotViews = new();

        private sealed class SlotView
        {
            public VisualElement Root;
            public string ItemId;
            public Image Icon;
            public Label Name, Count;
            public VisualElement LockMark, SellMark;
            public bool HasContent = true;
            public (string Id, string Name, long Count, bool Selected, bool Locked, bool AutoSell)? Drawn; // null: nothing yet
        }

        private Inventory inventory;
        private SkillDatabase database;
        private Func<string, long, bool> sellItem;
        private Func<string, bool> useFood;
        private Func<string> getFoodBuffSummary;
        private Action itemHoverEnded;
        private string selectedItemId;
        /// <summary>The item whose buttons are on show below; null for none.</summary>
        public string PickedId => selectedItemId;

        /// <summary>Picture shown for an item (the controller matches gathered items to their card art).</summary>
        public Func<ItemDefinition, UnityEngine.Texture2D> ImageFor { get; set; } = item => item?.Icon;

        public BankView(VisualElement root)
        {
            this.root = root;
            grid = root.Q("bank-grid");
            // It takes the light out of the painting behind the shelves, so that every name can be read.
            root.Q(className: "bank__shade")?.RemoveFromHierarchy();
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.AddToClassList("bank__shade");
            root.Insert(0, shade);
            tabs = root.Q("bank-tabs");
            if (root.Q<Button>("bank-item-close") is { } close) close.clicked += () => CloseItem();
            emptyTab = root.Q("bank-tab-empty");
            slotsLabel = root.Q<Label>("bank-slots");
            valueLabel = root.Q<Label>("bank-value");
            itemPanel = root.Q("bank-item");
            itemName = root.Q<Label>("bank-item-name");
            itemInfo = root.Q<Label>("bank-item-info");
            itemIcon = root.Q<Image>("bank-item-icon");
            foodBuffStatus = root.Q<Label>("bank-food-buff");
            useFoodButton = root.Q<Button>("bank-use-food");
            if (useFoodButton != null) useFoodButton.clicked += UseSelectedFood;
            openChestButton = root.Q<Button>("bank-open-chest");
            openChestButton.clicked += () =>
            {
                OpenSelected(1);
            };
            root.Q<Button>("bank-open-all")?.RemoveFromHierarchy();
            openAllButton = new Button(() => OpenSelected(MostOpenedAtOnce)) { text = "Open all", name = "bank-open-all" };
            openAllButton.AddToClassList("button");
            openAllButton.AddToClassList("bank__use-food");
            openChestButton.parent.Insert(openChestButton.parent.IndexOf(openChestButton) + 1, openAllButton);
            void OpenSelected(int most)
            {
                var opening = selectedItemId == null ? null : OpenChest?.Invoke(selectedItemId, most);
                if (opening == null) return;
                itemHoverEnded?.Invoke();
                TellOpened(opening);
            }
            // A new view on the same root must not leave the old buttons behind.
            foreach (var old in root.Query<VisualElement>(className: "bank__mark-button").ToList()) old.RemoveFromHierarchy();
            root.Q<RaidGearList>()?.RemoveFromHierarchy();
            // Raids need a party, but shards already won are the player's own: they turn into gear here, also alone.
            raidGearButton = MarkButton(root, "Make raid gear", $"Turn {RaidCatalog.ShardsForGear} of these shards into a piece of your choice.", () => { raidGearOpen = !raidGearOpen; Refresh(); });
            raidGearButton.name = "bank-raid-gear";
            raidGear = new RaidGearList(Refresh);
            raidGear.AddToClassList("bank__raid-gear");
            itemPanel.Insert(itemPanel.IndexOf(raidGearButton.parent) + 1, raidGear);
            SetUpTabs();
            grid.RegisterCallback<GeometryChangedEvent>(_ => FitShelves());
            grid.EnableInClassList("bank__grid--names", NamesAlways);
            infoButton = MarkButton(root, "Where from, what for", "Where this item comes from and what it is used for, with the way there.", () => { if (selectedItemId != null) ShowInfo?.Invoke(selectedItemId); });
            lockButton = MarkButton(root, "Lock", "A locked item is never used up without asking: it cannot be sold, traded, given away, eaten, or used for recipes and upgrades.", ToggleLock);
            autoSellButton = MarkButton(root, "Sell automatically", "Whenever more of this arrives, it turns into gold at once.", ToggleAutoSell);
            pinButton = MarkButton(root, "Pin goal", "Show a goal for this item under Goals in the top bar.", () => { if (selectedItemId != null) TogglePin?.Invoke(selectedItemId, inventory?.Count(selectedItemId) ?? 0); Refresh(); });
            sellPanel = root.Q("bank-sell-panel");
            sellChoices = root.Q("bank-sell-choices");
            sellAmountField = root.Q<TextField>("bank-sell-amount");
            sellTypedButton = root.Q<Button>("bank-sell-typed");
            sellAmountField.RegisterValueChangedCallback(_ => RefreshTypedSell());
            sellTypedButton.clicked += () => Sell(BankListing.ParseAmount(sellAmountField.value, inventory?.Count(selectedItemId) ?? 0));
            searchField = root.Q<TextField>("bank-search");
            searchField.textEdition.placeholder = "Search items";
            searchField.SetValueWithoutNotify(searchText);
            searchField.RegisterValueChangedCallback(e =>
            {
                searchText = e.newValue ?? "";
                root.Q<ScrollView>("bank-scroll").scrollOffset = UnityEngine.Vector2.zero;
                Refresh();
            });
            sortField = root.Q<DropdownField>("bank-sort");
            sortField.choices = new List<string>(BankListing.SortNames);
            sortField.SetValueWithoutNotify(BankListing.SortNames[(int)sortMode]);
            sortField.RegisterValueChangedCallback(e =>
            {
                sortMode = (BankSortMode)Math.Max(0, Array.IndexOf(BankListing.SortNames, e.newValue));
                Refresh();
            });
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set { root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; if (value) Refresh(); }
        }

        /// <summary>What selling pays (quantity, value each); null means value times quantity. The town's Market raises it.</summary>
        public Func<long, ItemDefinition, long> SellValue;
        /// <summary>The player's raids, which turn shards into gear.</summary>
        public Func<Raids> RaidsOf;
        /// <summary>Opens the window that says where an item comes from and what it is for.</summary>
        public Action<string> ShowInfo;
        /// <summary>Pins an item goal (item id, amount held now) or takes it off, and says whether the item is pinned.</summary>
        public Action<string, long> TogglePin;
        public Func<string, bool> IsPinned;

        private long SoldFor(long amount, ItemDefinition item) => SellValue != null ? SellValue(amount, item) : item.ValueOf(amount);

        public void Bind(Inventory newInventory, SkillDatabase newDatabase, Func<string, long, bool> onSellItem = null,
            Func<string, bool> onUseFood = null, Func<string> foodBuffSummary = null,
            Action onItemHoverEnded = null)
        {
            Unbind();
            inventory = newInventory;
            // Another player's bank starts without the search of the last one: it would look empty. And without the finds of his chest.
            if (!searchedIn.TryGetTarget(out var last) || last != newInventory)
            {
                searchField.SetValueWithoutNotify(searchText = "");
                lastChestFinds = lastChestId = null;
            }
            searchedIn.SetTarget(newInventory);
            database = newDatabase;
            sellItem = onSellItem;
            useFood = onUseFood;
            getFoodBuffSummary = foodBuffSummary;
            itemHoverEnded = onItemHoverEnded;
            selectedItemId = null;
            inventory.Changed += OnChanged;
            inventory.CapacityChanged += OnCapacityChanged;
            activeTab = null;
            BindTabs();

            grid.Clear();
            slotViews.Clear();
            if (Visible) Refresh();
            else MakeSlotsInAdvance(); // opening the page draws them
        }

        private const int LeastSquares = 60, FreeSquares = 40;

        // One square per item and some free ones after them: hundreds of empty squares would only be slow and say nothing, the
        // number on top tells how many are free. (An old save may hold more kinds of items than it has slots.)
        private int SlotsNeeded => Math.Max(inventory.UsedSlots, Math.Min(inventory.Capacity, Math.Max(LeastSquares, inventory.UsedSlots + FreeSquares)));

        private void GrowGrid(int most = int.MaxValue)
        {
            int slots = (int)Math.Min(SlotsNeeded, slotViews.Count + (long)most);
            for (int i = slotViews.Count; i < slots; i++)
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
                GearLook.FitName(view.Root, view.Name);
                view.Root.Add(view.Icon);
                view.Root.Add(view.Name);
                view.Root.Add(view.Count);
                view.Root.RegisterCallback<ClickEvent>(_ => OnSlotClicked(index));
                ItemHover.Mark(view.Root, () => database?.FindItem(view.ItemId));
                grid.Add(view.Root);
                slotViews.Add(view);
            }
        }

        // On the computer the things stand on shelves (Painted.uss), as many side by side as there is room for: 8 to 18, and a shelf is always full from end to end.
        private const float ThingWidth = 106f;
        private const int FewestOnAShelf = 8, MostOnAShelf = 18;
        private int onAShelf;

        /// <summary>Whether the names stand over all things in the bank, or only over the one that is pointed at.</summary>
        internal static bool NamesAlways = true;

        private void FitShelves()
        {
            float width = grid.contentRect.width;
            if (float.IsNaN(width) || width <= 0f) return;
            int fit = Math.Clamp((int)(width / (ThingWidth * GameSettings.TextPercent / 100f)), FewestOnAShelf, MostOnAShelf);
            if (fit == onAShelf) return;
            grid.RemoveFromClassList($"bank__grid--{onAShelf}");
            grid.AddToClassList($"bank__grid--{onAShelf = fit}");
        }

        public void Unbind()
        {
            if (inventory != null) { inventory.Changed -= OnChanged; inventory.CapacityChanged -= OnCapacityChanged; }
            UnbindTabs();
            inventory = null;
            sellItem = null;
            useFood = null;
            getFoodBuffSummary = null;
            itemHoverEnded = null;
        }

        private void AddTab(string id, string title)
        {
            var button = new Button(() =>
            {
                activeTab = id;
                selectedItemId = sellArmedFor = lastChestFinds = lastChestId = null;
                itemHoverEnded?.Invoke();
                root.Q<ScrollView>("bank-scroll").scrollOffset = UnityEngine.Vector2.zero;
                foreach (var tab in tabs.Children())
                    tab.EnableInClassList("bank__tab--active", Equals(tab.userData, id));
                Refresh();
            }) { text = title, userData = id };
            button.AddToClassList("button");
            button.AddToClassList("bank__tab");
            button.EnableInClassList("bank__tab--active", id == null);
            tabs.Add(button);
        }

        // One action completion changes several counts (ingredients out, output in): the grid is
        // redrawn once, on the next frame, instead of once per change.
        private bool refreshQueued;

        private void OnCapacityChanged()
        {
            if (Visible) Refresh(); else MakeSlotsInAdvance();
        }

        private void OnChanged(string itemId, long count)
        {
            if (!Visible || refreshQueued) return;
            refreshQueued = true;
            root.schedule.Execute(() =>
            {
                refreshQueued = false;
                if (Visible) Refresh();
            });
        }

        /// <summary>Picks an item as if its slot was clicked, with every item in view.</summary>
        public void Select(string itemId)
        {
            if (inventory == null || inventory.Count(itemId) == 0) return;
            searchField.value = "";
            activeTab = null;
            foreach (var tab in tabs.Children()) tab.EnableInClassList("bank__tab--active", tab.userData == null);
            selectedItemId = itemId;
            Refresh();
            foreach (var view in slotViews) if (view.ItemId == itemId) { root.Q<ScrollView>("bank-scroll").ScrollTo(view.Root); break; }
        }

        private void OnSlotClicked(int index)
        {
            var id = slotViews[index].ItemId;
            if (inventory == null || id == null || inventory.Count(id) == 0) return;
            if (selectedItemId != id) { sellAmountField.SetValueWithoutNotify(""); raidGearOpen = false; }
            selectedItemId = id;
            Refresh();
        }

        /// <summary>The line about what was opened last, also when it was opened from the chest window.</summary>
        public void TellOpened(ChestOpening opening)
        {
            lastChestFinds = opening.Summary();
            lastChestId = opening.Opened.Id;
            Refresh();
        }

        // Kept from one refresh to the next: with a thousand items they are large, and the bank refreshes with every action.
        private readonly List<BankEntry> entries = new();
        private readonly Dictionary<string, int> skillOrder = new();
        private readonly HashSet<string> filled = new();

        /// <summary>On a phone the chosen item lies over the others (MainScreen.Phone.uss) and can be put away. False when none was chosen.</summary>
        public bool CloseItem()
        {
            if (!Visible || selectedItemId == null) return false;
            selectedItemId = lastChestFinds = lastChestId = null;
            Refresh();
            return true;
        }

        public void Refresh()
        {
            if (inventory == null) return;
            GrowGrid();
            if (selectedItemId != null && inventory.Count(selectedItemId) == 0) selectedItemId = null;

            long totalValue = 0;
            entries.Clear();
            skillOrder.Clear();
            filled.Clear();
            bool everywhere = !string.IsNullOrWhiteSpace(searchText); // a search looks in all tabs
            if (database != null)
                for (int s = 0; s < database.Skills.Count; s++)
                    if (database.Skills[s] != null) skillOrder[database.Skills[s].Id] = s;
            foreach (var id in inventory.Slots)
            {
                var n = inventory.Count(id);
                var item = database?.FindItem(id);
                if (item != null) totalValue += SoldFor(n, item);
                var skill = SkillOf(id, item);
                string key = tabsNow?.TabOf(id) is { } own ? KeyOf(own) : skill?.Id ?? "other";
                filled.Add(key);
                if (!everywhere && activeTab != null && activeTab != key) continue;
                entries.Add(new BankEntry(id, item != null ? item.DisplayName : id, n, item != null ? item.ValueEach : 0,
                    skill != null && skillOrder.TryGetValue(skill.Id, out var order) ? order : int.MaxValue, skill?.DisplayName ?? "Other"));
            }
            // Only what is shown is ordered: the bank itself keeps the order items were gained.
            int matching = 0;
            shown.Clear();
            foreach (var entry in BankListing.Arrange(entries, sortMode, searchText))
            {
                slotViews[matching++].ItemId = entry.Id;
                shown.Add(entry);
            }
            for (int i = matching; i < slotViews.Count; i++) slotViews[i].ItemId = null;
            DrawSlots();
            // Only tabs with something in them: a new bank would show seventeen empty ones.
            if (tabs != null)
                foreach (var tab in tabs.Children())
                    tab.style.display = tab.userData is not string key || key == activeTab || IsOwn(key) || filled.Contains(key) ? DisplayStyle.Flex : DisplayStyle.None;

            slotsLabel.text = $"{inventory.UsedSlots:N0} / {inventory.Capacity:N0} slots";
            if (emptyTab != null)
            {
                bool searching = !string.IsNullOrWhiteSpace(searchText);
                emptyTab.style.display = matching == 0 && (activeTab != null || searching) ? DisplayStyle.Flex : DisplayStyle.None;
                if (emptyTab is Label emptyLabel)
                    emptyLabel.text = searching ? $"Nothing matches \"{searchText.Trim()}\"." : OpenTab != null ? "This tab is empty. Drag items onto it, or right click an item and pick this tab." : "No items in this tab yet.";
            }
            slotsLabel.EnableInClassList("bank__stat--full", inventory.IsFull);
            valueLabel.text = $"Value {totalValue:N0} gold";
            RefreshSelectedItem();
        }

        // For loot every drop of every enemy is looked through, so the answer is kept: it never changes.
        private readonly Dictionary<string, SkillDefinition> skillOfItem = new();
        private SkillDatabase skillsKnownFrom;
        private SkillDefinition SkillOf(string itemId, ItemDefinition item)
        {
            if (skillsKnownFrom != database) { skillOfItem.Clear(); skillsKnownFrom = database; }
            if (!skillOfItem.TryGetValue(itemId, out var skill)) skillOfItem[itemId] = skill = SkillFor(itemId, item);
            return skill;
        }

        /// <summary>
        /// The skill an item belongs to, for its slot colour: the skill that gathers or makes it,
        /// the skill its gear is for, Farming for seeds and crops, or a combat skill for loot from
        /// enemies and dungeon chests. Null for anything else, which keeps the plain slot.
        /// </summary>
        private SkillDefinition SkillFor(string itemId, ItemDefinition item)
        {
            if (database == null) return null;
            var source = database.FindSourceAction(itemId);
            if (source != null && source.Skill != null) return source.Skill;
            if (item == null) return null;
            if (item.IsEquipment) return database.Get(item.EquipmentSkillId);
            var farming = database.Get("farming");
            if (farming != null)
                foreach (var crop in farming.Crops)
                    if (crop != null && (crop.SeedItem == item || crop.ProduceItem == item)) return farming;
            foreach (var area in database.CombatAreas)
            {
                if (area == null) continue;
                foreach (var enemy in area.Enemies)
                {
                    if (enemy == null) continue;
                    foreach (var drop in enemy.Drops)
                        if (drop?.Item == item) return database.Get("melee");
                }
            }
            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                if (dungeon.Chest == item) return database.Get("melee");
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item == item) return database.Get("melee");
            }
            return null;
        }

        /// <summary>Shows the icon, or hides the element for items that have none yet.</summary>
        private static void SetIcon(Image image, UnityEngine.Texture2D icon)
        {
            if (image == null) return;
            GearPicture.ShowSmall(image, icon);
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
            if (n >= 999_995_000) return $"{n / 1_000_000_000d:0.##}B";
            if (n >= 999_950) return $"{n / 1_000_000d:0.##}M";
            if (n >= 10_000) return $"{n / 1_000d:0.#}K";
            return n.ToString("N0");
        }
    }
}
