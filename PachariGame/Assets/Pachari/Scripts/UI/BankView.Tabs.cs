using System;
using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The player's own tabs in the bank: they stand after "All". An item is put in one by dragging it there, or with a right
    /// click or the "Move to a tab" button (MainScreenController.BankTabs has the windows).
    /// </summary>
    public sealed partial class BankView
    {
        private const string OwnKey = "own:";
        private const float DragStart = 10f;

        public Func<BankTabs> OwnTabs;
        /// <summary>Asks where to put this item; the second part is everything shown in the grid now.</summary>
        public Action<string, IReadOnlyList<string>> MoveItem;
        public Action<BankTab> EditTab;
        private BankTabs tabsNow;
        private Button newTabButton, editTabButton, moveButton;

        private static string KeyOf(BankTab tab) => OwnKey + tab.id;
        private static bool IsOwn(string key) => key != null && key.StartsWith(OwnKey, StringComparison.Ordinal);
        private BankTab OwnTab(string key) => IsOwn(key) && int.TryParse(key.Substring(OwnKey.Length), out int id) ? tabsNow?.Find(id) : null;
        private BankTab OpenTab => OwnTab(activeTab);

        private void SetUpTabs()
        {
            // A new view on the same root must not leave the old buttons behind.
            foreach (var old in root.Query<Button>(className: "bank-tab-tool").ToList()) old.RemoveFromHierarchy();
            var tools = root.Q(className: "bank__tools");
            newTabButton = Tool("New tab", "bank-new-tab", "Make a tab of your own, with your own name and picture", () => NewTab(null));
            editTabButton = Tool("Change this tab", "bank-edit-tab", "Name, picture, place, or delete it", () => { if (OpenTab is { } open) EditTab?.Invoke(open); });
            moveButton = MarkButton(root, "Move to a tab", "Put this item in a tab of your own. You can also drag it there.", () => { if (selectedItemId != null) AskMove(selectedItemId); });
            moveButton.name = "bank-move";
            grid.RegisterCallback<PointerDownEvent>(OnSlotDown);
            grid.RegisterCallback<PointerMoveEvent>(OnSlotMove);
            grid.RegisterCallback<PointerUpEvent>(OnSlotUp);
            grid.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());

            Button Tool(string text, string name, string tooltip, Action click)
            {
                var button = new Button(click) { text = text, name = name, tooltip = tooltip };
                button.AddToClassList("button");
                button.AddToClassList("bank-tab-tool");
                tools?.Add(button);
                return button;
            }
        }

        private void NewTab(string withItem)
        {
            if (tabsNow?.Add(null) is not { } made) return;
            if (withItem != null) tabsNow.Move(withItem, made);
            activeTab = KeyOf(made);
            selectedItemId = null;
            searchField.value = "";
            OnTabsChanged();
            EditTab?.Invoke(made);
        }

        /// <summary>The choice of tabs for an item: the menu of a right click.</summary>
        public void AskMove(string itemId)
        {
            var ids = new List<string>(shown.Count);
            foreach (var entry in shown) ids.Add(entry.Id);
            // "All" without a search is the whole bank: nobody wants to move that.
            MoveItem?.Invoke(itemId, activeTab == null && string.IsNullOrWhiteSpace(searchText) ? new List<string> { itemId } : ids);
        }

        private void BindTabs()
        {
            UnbindTabs();
            tabsNow = OwnTabs?.Invoke();
            if (tabsNow != null) tabsNow.Changed += OnTabsChanged;
            BuildTabs();
        }

        private void UnbindTabs()
        {
            EndDrag();
            if (tabsNow != null) tabsNow.Changed -= OnTabsChanged;
            tabsNow = null;
        }

        private void OnTabsChanged()
        {
            if (inventory == null) return;
            if (IsOwn(activeTab) && OpenTab == null) activeTab = null; // it was deleted
            BuildTabs();
            if (Visible) Refresh();
        }

        private void BuildTabs()
        {
            if (tabs == null) return;
            tabs.Clear();
            AddTab(null, "All");
            if (tabsNow != null) foreach (var tab in tabsNow.All) AddOwnTab(tab);
            if (database != null)
                foreach (var skill in database.Skills)
                    if (skill != null) AddTab(skill.Id, skill.DisplayName);
            AddTab("other", "Other");
            foreach (var tab in tabs.Children()) tab.EnableInClassList("bank__tab--active", Equals(tab.userData, activeTab));
        }

        private void AddOwnTab(BankTab tab)
        {
            AddTab(KeyOf(tab), "");
            var button = (Button)tabs[tabs.childCount - 1];
            button.AddToClassList("bank-own-tab");
            button.tooltip = tab.items.Count == 0 ? "Drag items here" : tab.items.Count == 1 ? "1 kind of item" : $"{tab.items.Count:N0} kinds of items";
            var face = database?.FindItem(!string.IsNullOrEmpty(tab.icon) ? tab.icon : tab.items.Count > 0 ? tab.items[0] : null);
            if (face != null && ImageFor(face) is { } art)
            {
                var picture = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                picture.AddToClassList("bank-own-tab__picture");
                button.Add(picture);
            }
            var name = new Label(tab.name) { pickingMode = PickingMode.Ignore, enableRichText = false };
            name.AddToClassList("bank-own-tab__name");
            button.Add(name);
        }

        private void RefreshTabTools()
        {
            SetDisplay(editTabButton, OpenTab != null);
            MainScreenController.Allow(newTabButton, tabsNow != null && tabsNow.IsFull ? $"You have {BankTabs.Most} tabs already. Delete one first." : null,
                "Make a tab of your own, with your own name and picture");
            SetDisplay(moveButton, selectedItemId != null && tabsNow != null);
        }

        // ---- Dragging an item onto a tab ----

        private string dragId;
        private int dragPointer;
        private Vector2 dragFrom;
        private VisualElement dragGhost, dragOver;

        /// <summary>The item whose slot this part belongs to, or null.</summary>
        public string ItemAt(VisualElement part)
        {
            while (part != null && part.parent != grid) part = part.parent;
            int at = part == null ? -1 : grid.IndexOf(part);
            return at >= 0 && at < slotViews.Count ? slotViews[at].ItemId : null;
        }

        private void OnSlotDown(PointerDownEvent e)
        {
            EndDrag();
            if (e.pointerType == UnityEngine.UIElements.PointerType.touch) return; // a finger that moves scrolls the bank; "Move to a tab" does the rest
            if (e.button != 0 || inventory == null || tabsNow == null || ItemAt(e.target as VisualElement) is not { } id) return;
            dragId = id;
            dragPointer = e.pointerId;
            dragFrom = e.position;
        }

        private void OnSlotMove(PointerMoveEvent e)
        {
            if (dragId == null || e.pointerId != dragPointer) return;
            if (dragGhost == null)
            {
                if (((Vector2)e.position - dragFrom).sqrMagnitude < DragStart * DragStart) return;
                if ((e.pressedButtons & 1) == 0) { EndDrag(); return; } // let go somewhere else
                StartDrag();
            }
            var at = root.WorldToLocal(e.position);
            dragGhost.style.left = at.x - 28;
            dragGhost.style.top = at.y - 28;
            HoverTab(TabAt(e.position));
        }

        private void StartDrag()
        {
            itemHoverEnded?.Invoke();
            dragGhost = new VisualElement { pickingMode = PickingMode.Ignore, name = "bank-drag" };
            dragGhost.AddToClassList("bank-drag");
            var picture = new Image { image = ImageFor(database?.FindItem(dragId)), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("bank-drag__picture");
            dragGhost.Add(picture);
            root.Add(dragGhost);
            root.AddToClassList("bank--dragging"); // the tabs light up
            grid.CapturePointer(dragPointer);
        }

        private void OnSlotUp(PointerUpEvent e)
        {
            if (dragId == null || e.pointerId != dragPointer) return;
            string id = dragId;
            bool dragged = dragGhost != null;
            var over = dragged ? TabAt(e.position) : null;
            EndDrag();
            if (dragged) e.StopPropagation();
            if (over == null || tabsNow == null) return;
            if (over == newTabButton) NewTab(id);
            else tabsNow.Move(id, OwnTab(over.userData as string)); // any other tab: back to where it belongs
        }

        private VisualElement TabAt(Vector2 position)
        {
            foreach (var tab in tabs.Children()) if (tab.resolvedStyle.display != DisplayStyle.None && tab.worldBound.Contains(position)) return tab;
            return !tabsNow.IsFull && newTabButton.worldBound.Contains(position) ? newTabButton : null;
        }

        private void HoverTab(VisualElement tab)
        {
            if (tab == dragOver) return;
            dragOver?.RemoveFromClassList("bank__tab--drop");
            dragOver = tab;
            dragOver?.AddToClassList("bank__tab--drop");
        }

        private void EndDrag()
        {
            HoverTab(null);
            dragId = null;
            if (dragGhost == null) return;
            dragGhost.RemoveFromHierarchy();
            dragGhost = null;
            root.RemoveFromClassList("bank--dragging");
            if (grid.HasPointerCapture(dragPointer)) grid.ReleasePointer(dragPointer);
        }
    }
}
