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
        private string autoSellArmedFor;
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
        private Action<ItemDefinition, VisualElement> itemHovered;
        private Action itemHoverEnded;
        private string selectedItemId;
        /// <summary>The item whose buttons are on show below; null for none.</summary>
        public string PickedId => selectedItemId;
        private int? hoveredIndex;

        /// <summary>Picture shown for an item (the controller matches gathered items to their card art).</summary>
        public Func<ItemDefinition, UnityEngine.Texture2D> ImageFor { get; set; } = item => item?.Icon;

        public BankView(VisualElement root)
        {
            this.root = root;
            grid = root.Q("bank-grid");
            tabs = root.Q("bank-tabs");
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
            raidGear = new RaidGearList(Refresh) { ItemHovered = (item, over) => itemHovered?.Invoke(item, over), ItemHoverEnded = () => itemHoverEnded?.Invoke() };
            raidGear.AddToClassList("bank__raid-gear");
            itemPanel.Insert(itemPanel.IndexOf(raidGearButton.parent) + 1, raidGear);
            SetUpTabs();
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
        public Func<long, long, long> SellValue;
        /// <summary>The player's raids, which turn shards into gear.</summary>
        public Func<Raids> RaidsOf;
        /// <summary>Opens the window that says where an item comes from and what it is for.</summary>
        public Action<string> ShowInfo;
        /// <summary>Pins an item goal (item id, amount held now) or takes it off, and says whether the item is pinned.</summary>
        public Action<string, long> TogglePin;
        public Func<string, bool> IsPinned;

        private long SoldFor(long amount, long unitValue) => SellValue != null ? SellValue(amount, unitValue) : BankListing.GoldFor(amount, unitValue);

        public void Bind(Inventory newInventory, SkillDatabase newDatabase, Func<string, long, bool> onSellItem = null,
            Func<string, bool> onUseFood = null, Func<string> foodBuffSummary = null,
            Action<ItemDefinition, VisualElement> onItemHovered = null, Action onItemHoverEnded = null)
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
            itemHovered = onItemHovered;
            itemHoverEnded = onItemHoverEnded;
            selectedItemId = null;
            hoveredIndex = null;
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
                view.Root.RegisterCallback<PointerEnterEvent>(_ => HoverSlot(index));
                view.Root.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (hoveredIndex != index) return;
                    hoveredIndex = null;
                    itemHoverEnded?.Invoke();
                });
                grid.Add(view.Root);
                slotViews.Add(view);
            }
        }

        public void Unbind()
        {
            if (inventory != null) { inventory.Changed -= OnChanged; inventory.CapacityChanged -= OnCapacityChanged; }
            UnbindTabs();
            inventory = null;
            sellItem = null;
            useFood = null;
            getFoodBuffSummary = null;
            itemHovered = null;
            itemHoverEnded = null;
            hoveredIndex = null;
        }

        private void AddTab(string id, string title)
        {
            var button = new Button(() =>
            {
                activeTab = id;
                selectedItemId = sellArmedFor = lastChestFinds = lastChestId = null;
                hoveredIndex = null;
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
                if (item != null) totalValue += item.BaseValue * n;
                var skill = SkillOf(id, item);
                string key = tabsNow?.TabOf(id) is { } own ? KeyOf(own) : skill?.Id ?? "other";
                filled.Add(key);
                if (!everywhere && activeTab != null && activeTab != key) continue;
                entries.Add(new BankEntry(id, item != null ? item.DisplayName : id, n, item != null ? item.BaseValue : 0,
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
            if (hoveredIndex.HasValue) HoverSlot(hoveredIndex.Value);
        }


        // Lock and sell-automatically: the two marks, as small buttons under the item's details.
        private static Button MarkButton(VisualElement root, string text, string tooltip, Action onClick)
        {
            var actions = root.Q(className: "bank__item-actions");
            var button = new Button(onClick) { text = text, tooltip = tooltip };
            button.AddToClassList("button");
            button.AddToClassList("bank__mark-button");
            actions?.Add(button);
            return button;
        }

        // A small picture on a slot: a padlock drawn from two boxes, or a gold coin. Never takes clicks.
        private static VisualElement NewMark(string className, string name)
        {
            var mark = new VisualElement { pickingMode = PickingMode.Ignore, name = name };
            mark.AddToClassList(className);
            if (className == "bank-slot__lock")
            {
                var shackle = new VisualElement { pickingMode = PickingMode.Ignore };
                shackle.AddToClassList("bank-slot__lock-shackle");
                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("bank-slot__lock-body");
                mark.Add(shackle);
                mark.Add(body);
            }
            else
            {
                var coin = new Label("$") { pickingMode = PickingMode.Ignore };
                coin.AddToClassList("bank-slot__coin");
                mark.Add(coin);
            }
            return mark;
        }

        private void ToggleLock()
        {
            if (inventory == null || selectedItemId == null) return;
            inventory.Marks.SetLocked(selectedItemId, !inventory.IsLocked(selectedItemId));
            autoSellArmedFor = null;
            sellArmedFor = null;
            Refresh();
        }

        private void ToggleAutoSell()
        {
            if (inventory == null || selectedItemId == null || inventory.IsLocked(selectedItemId)) return;
            if (inventory.Marks.IsAutoSell(selectedItemId))
            {
                inventory.Marks.SetAutoSell(selectedItemId, false);
                autoSellArmedFor = null;
                Refresh();
                return;
            }
            // The first time, the player is asked once more: it is easy to switch on by accident.
            if (!Pachari.Game.GameSettings.AutoSellExplained && autoSellArmedFor != selectedItemId)
            {
                string id = selectedItemId;
                autoSellArmedFor = id;
                RefreshSelectedItem();
                root.schedule.Execute(() =>
                {
                    if (autoSellArmedFor != id) return;
                    autoSellArmedFor = null;
                    if (inventory != null) RefreshSelectedItem();
                }).StartingIn(8000);
                return;
            }
            Pachari.Game.GameSettings.AutoSellExplained = true;
            autoSellArmedFor = null;
            inventory.Marks.SetAutoSell(selectedItemId, true);
            Refresh();
        }

        /// <summary>The picture of an item as the bank shows it now; null when it isn't listed.</summary>
        public VisualElement IconOf(string itemId)
        {
            foreach (var view in slotViews) if (view.ItemId == itemId) return view.Icon;
            return null;
        }

        private void HoverSlot(int index)
        {
            if (inventory == null || index < 0 || index >= slotViews.Count || slotViews[index].ItemId == null)
            {
                hoveredIndex = null;
                itemHoverEnded?.Invoke();
                return;
            }
            hoveredIndex = index;
            var item = database?.FindItem(slotViews[index].ItemId);
            if (item != null) itemHovered?.Invoke(item, slotViews[index].Root);
            else itemHoverEnded?.Invoke();
        }

        private void RefreshSelectedItem()
        {
            RefreshFoodBuffStatus();
            RefreshTabTools();
            var raidBoss = RaidCatalog.ForShard(selectedItemId);
            var raids = raidBoss != null ? RaidsOf?.Invoke() : null;
            raidGearButton.style.display = raids != null ? DisplayStyle.Flex : DisplayStyle.None;
            raidGear.style.display = raids != null && raidGearOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (raids != null) raidGear.Refresh(raids, database, raidBoss);
            var dungeon = database?.DungeonForChest(selectedItemId);
            var chest = dungeon == null ? database?.FindItem(selectedItemId) : null;
            if (chest != null && !chest.IsChest) chest = null;
            openChestButton.style.display = dungeon == null && chest == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (dungeon != null || chest != null)
            {
                bool ready = dungeon != null ? dungeon.CanOpen(inventory) : chest.CanOpenChest(inventory);
                openChestButton.SetEnabled(ready);
                openChestButton.text = ready ? GearFinds.WorkFindOf(selectedItemId) != null ? "Open one" : "Open one chest" : inventory.Count(selectedItemId) < 1 ? "None left" : "Free a bank slot";
            }
            long unopened = selectedItemId != null ? inventory.Count(selectedItemId) : 0;
            openAllButton.style.display = openChestButton.style.display == DisplayStyle.Flex && unopened > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            openAllButton.SetEnabled(openChestButton.enabledSelf);
            openAllButton.text = $"Open all {Math.Min(unopened, MostOpenedAtOnce):N0}";
            if (lastChestId != null && selectedItemId != null && lastChestId != selectedItemId) lastChestFinds = lastChestId = null;
            if (selectedItemId == null)
            {
                SetIcon(itemIcon, null);
                GearLook.Mark(itemPanel, null);
                if (useFoodButton != null) useFoodButton.style.display = DisplayStyle.None;
                sellPanel.style.display = DisplayStyle.None;
                infoButton.style.display = lockButton.style.display = autoSellButton.style.display = pinButton.style.display = DisplayStyle.None;
                sellArmedFor = null;
                itemName.text = inventory.UsedSlots == 0 ? "Your bank is empty" : "Click an item to use or sell it";
                itemInfo.text = lastChestFinds ?? (inventory.UsedSlots == 0
                    ? "Items you gather are stored here. Each different item uses one slot." : "");
                itemInfo.style.display = itemInfo.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                return;
            }

            var found = GearFinds.WorkFindOf(selectedItemId);
            var source = database != null && found == null ? database.FindSourceAction(selectedItemId) : null;
            var item = database != null ? database.FindItem(selectedItemId) : null;
            long n = inventory.Count(selectedItemId);
            itemName.text = item != null ? item.DisplayName : selectedItemId;
            GearLook.Mark(itemPanel, item);
            SetIcon(itemIcon, item != null ? ImageFor(item) : null);
            string info = $"You have {n:N0}";
            if (item != null && dungeon == null)
                info += $"  ·  worth {item.BaseValue:N0} gold each, {SoldFor(n, item.BaseValue):N0} gold in all";
            if (source != null && source.Skill != null)
                info += $"\n{(source.Skill.Group == SkillGroup.Crafting ? "Made with" : "Gathered with")} {source.Skill.DisplayName} ({source.DisplayName}, level {source.RequiredLevel})";
            else if (item != null && item.IsEquipment && database.Get(item.EquipmentSkillId) is { } owner)
                info += $"\nGear for {owner.DisplayName}";
            if (found != null) info += $"\nTurns up in {database?.Get(found.SkillId)?.DisplayName} (level {found.FromLevel} to {found.ToLevel})";
            if (item != null && item.GearRarity != GearRarity.None) info += $"\n{item.Rarity}: {GearLook.Effects(item)}";
            if (item != null && item.HasSkillBuff)
            {
                string skillName = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                info += $"\nMeal effect: +{item.SkillBuffXpPercent}% {skillName} XP · {item.SkillBuffActionSpeedPercent}% faster · {TimeSpan.FromSeconds(item.SkillBuffDurationSeconds).TotalMinutes:0} min";
            }
            if (BrewCatalog.Of(selectedItemId) is { } bottle) info += $"\nWhen you drink it: {bottle.Line}";
            if (raids != null) info += $"\n{RaidCatalog.ShardsForGear} make a piece of {raidBoss.Name}'s gear of your choice.";
            if (dungeon != null) info += $"\n{dungeon.DisplayName} · one reward per chest. Hover for odds.";
            if (chest != null) info += $"\n{(chest.ChestRolls > 1 ? $"{chest.ChestRolls} finds" : "One find")} in each. Hover for odds.";
            if (lastChestFinds != null) info += $"\n{lastChestFinds}";
            if (inventory.IsLocked(selectedItemId)) info += "\nLocked: it is never used up. It cannot be sold, traded, given away, eaten or used for recipes and upgrades. Unlock it first.";
            else if (inventory.Marks.IsAutoSell(selectedItemId)) info += "\nSells automatically: new ones turn into gold when they arrive.";
            itemInfo.text = info;
            itemInfo.style.display = DisplayStyle.Flex;
            var brew = BrewCatalog.Of(selectedItemId);
            bool canUseFood = item != null && (item.HasSkillBuff || brew != null) && n > 0 && useFood != null;
            if (useFoodButton != null)
            {
                useFoodButton.style.display = canUseFood ? DisplayStyle.Flex : DisplayStyle.None;
                if (canUseFood)
                {
                    string skillName = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                    useFoodButton.text = brew != null ? "Drink" : $"Eat · {skillName} buff";
                    MainScreenController.Allow(useFoodButton, inventory.IsLocked(selectedItemId) ? "This item is locked. Unlock it first." : null);
                }
            }
            bool locked = inventory.IsLocked(selectedItemId);
            bool canSell = item != null && item.BaseValue > 0 && n > 0 && sellItem != null && !locked;
            RefreshMarkButtons(item, locked);
            sellPanel.style.display = canSell ? DisplayStyle.Flex : DisplayStyle.None;
            if (!canSell || sellArmedFor == null || !sellArmedFor.StartsWith(selectedItemId + ":")) sellArmedFor = null;
            if (canSell) BuildSellChoices(item, n);
        }

        /// <summary>One button per amount, each showing the gold it gives.</summary>
        private void BuildSellChoices(ItemDefinition item, long owned)
        {
            sellChoices.Clear();
            foreach (var choice in BankListing.SellChoices(owned))
            {
                long amount = choice.Amount;
                bool armed = sellArmedFor == $"{selectedItemId}:{amount}";
                string gold = SoldFor(amount, item.BaseValue).ToString("N0");
                // Half, All but 1 and All name the number they stand for.
                string label = !char.IsDigit(choice.Label[0]) ? $"{choice.Label} ({amount:N0})" : choice.Label;
                var button = new Button(() => Sell(amount))
                {
                    text = armed ? $"Click again: sell {amount:N0} for {gold} gold" : $"{label} · {gold} gold",
                };
                button.AddToClassList("button");
                button.AddToClassList("bank__sell-button");
                button.EnableInClassList("bank__sell-button--confirm", armed);
                sellChoices.Add(button);
            }
            RefreshTypedSell();
        }

        // The typed amount's button names the gold it gives, and is off while the box has no usable number.
        private void RefreshTypedSell()
        {
            if (inventory == null || selectedItemId == null) return;
            var item = database?.FindItem(selectedItemId);
            long amount = BankListing.ParseAmount(sellAmountField.value, inventory.Count(selectedItemId));
            MainScreenController.Allow(sellTypedButton, amount > 0 && item != null ? null : "Type how many to sell in the box first.");
            sellTypedButton.text = amount > 0 && item != null
                ? $"Sell {amount:N0} · {SoldFor(amount, item.BaseValue):N0} gold" : "Sell typed amount";
        }

        public void RefreshFoodBuffStatus()
        {
            if (foodBuffStatus == null) return;
            string summary = getFoodBuffSummary != null ? getFoodBuffSummary() : "No active meal buff";
            foodBuffStatus.text = summary;
            bool active = !string.IsNullOrEmpty(summary) && summary != "No active meal buff";
            foodBuffStatus.EnableInClassList("bank__food-buff--active", active);
            foodBuffStatus.style.display = active ? DisplayStyle.Flex : DisplayStyle.None; // no line to say there is nothing to say
        }

        private void UseSelectedFood()
        {
            if (selectedItemId == null || useFood == null || !useFood(selectedItemId)) return;
            Refresh();
        }

        // Selling can't be undone, so emptying a stack takes a second click within a few seconds.
        // Smaller amounts go straight through. Choosing another item, or waiting, puts it back.
        private string sellArmedFor;
        private const long SellConfirmMilliseconds = 4000;

        private void Sell(long amount)
        {
            if (inventory == null || selectedItemId == null || sellItem == null || amount < 1 || inventory.IsLocked(selectedItemId)) return;
            long owned = inventory.Count(selectedItemId);
            if (amount > owned) amount = owned;
            string key = $"{selectedItemId}:{amount}";
            if (amount == owned && sellArmedFor != key)
            {
                sellArmedFor = key;
                RefreshSelectedItem();
                root.schedule.Execute(() =>
                {
                    if (sellArmedFor != key) return;
                    sellArmedFor = null;
                    if (inventory != null) RefreshSelectedItem();
                }).StartingIn(SellConfirmMilliseconds);
                return;
            }
            sellArmedFor = null;
            if (sellItem(selectedItemId, amount))
            {
                if (inventory.Count(selectedItemId) == 0) selectedItemId = null;
                sellAmountField.SetValueWithoutNotify("");
                Refresh();
            }
            else RefreshSelectedItem();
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

        private static void SetShown(VisualElement element, bool shown)
        {
            if (element == null) return;
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display) element.style.display = display;
        }

        // The two mark buttons say what they do right now, and the second asks once more the first time.
        private void RefreshMarkButtons(ItemDefinition item, bool locked)
        {
            bool markable = item != null;
            infoButton.style.display = DisplayStyle.Flex;
            lockButton.style.display = autoSellButton.style.display = markable ? DisplayStyle.Flex : DisplayStyle.None;
            lockButton.text = locked ? "Unlock" : "Lock";
            pinButton.style.display = markable && TogglePin != null ? DisplayStyle.Flex : DisplayStyle.None;
            pinButton.text = IsPinned != null && IsPinned(selectedItemId) ? "Unpin goal" : "Pin goal";
            lockButton.EnableInClassList("bank__mark-button--on", locked);
            bool auto = inventory.Marks.IsAutoSell(selectedItemId);
            // Items worth nothing have nothing to turn into.
            MainScreenController.Allow(autoSellButton, locked ? "This item is locked. Unlock it first." : item == null || item.BaseValue <= 0 ? "This item is worth no gold." : null,
                "Sells every new one as soon as you get it.");
            lockButton.tooltip = locked ? "Lets you sell this item again." : "Keeps this item safe from being sold.";
            autoSellButton.EnableInClassList("bank__mark-button--on", auto);
            autoSellButton.EnableInClassList("bank__sell-button--confirm", autoSellArmedFor == selectedItemId);
            autoSellButton.text = auto ? "Stop selling automatically"
                : autoSellArmedFor == selectedItemId ? $"Click again: new {item.DisplayName} sell at once for {SoldFor(1, item.BaseValue):N0} gold each"
                : "Sell automatically";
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
            if (n >= 999_995_000) return $"{n / 1_000_000_000d:0.##}B";
            if (n >= 999_950) return $"{n / 1_000_000d:0.##}M";
            if (n >= 10_000) return $"{n / 1_000d:0.#}K";
            return n.ToString("N0");
        }
    }
}
