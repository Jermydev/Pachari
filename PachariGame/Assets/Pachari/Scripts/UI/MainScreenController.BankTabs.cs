using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The two windows of the player's own bank tabs: where to put an item, and changing a tab. The rest is in BankView.Tabs.</summary>
    public partial class MainScreenController
    {
        private VisualElement bankTabWindow;
        private bool IsBankTabWindowOpen => bankTabWindow != null;

        private void SetupBankTabs()
        {
            CloseBankTabWindow();
            bank.OwnTabs = () => currentSession?.BankTabs;
            bank.MoveItem = ShowMoveItem;
            bank.EditTab = tab => ShowEditTab(tab);
        }

        private void CloseBankTabWindow()
        {
            bankTabWindow?.RemoveFromHierarchy();
            bankTabWindow = null;
        }

        private VisualElement BankTabPanel(string title)
        {
            CloseBankTabWindow();
            HideEquipmentTooltip();
            var shade = bankTabWindow = RecordElement(uiRoot, new VisualElement { name = "bank-tab-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseBankTabWindow(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("bank-tab-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, title, "title");
            RecordButton(header, "Close", CloseBankTabWindow).name = "bank-tab-close";
            return panel;
        }

        private static Button PanelButton(string text, Action click, string name = null)
        {
            var button = new Button(click) { text = text, enableRichText = false };
            if (name != null) button.name = name;
            button.AddToClassList("button");
            button.AddToClassList("bank-tab-panel__button");
            return button;
        }

        /// <summary>The menu of a right click in the bank: the tabs to choose from, and the item's own window.</summary>
        private void ShowMoveItem(string itemId, IReadOnlyList<string> shown)
        {
            var tabs = currentSession?.BankTabs;
            var item = database.FindItem(itemId);
            if (tabs == null || item == null) return;
            var panel = BankTabPanel(item.DisplayName);
            var now = tabs.TabOf(itemId);
            bool whole = false;
            panel.Add(Words(now == null ? "Put it in a tab of your own. It also stays under All." : $"It is in your tab \"{now.name}\". It also stays under All.", "bank-tab-panel__about"));
            if (shown.Count > 1)
            {
                var all = new Toggle($"Move all {shown.Count:N0} items that are shown now") { name = "bank-move-all" };
                all.AddToClassList("settings-panel__toggle");
                all.RegisterValueChangedCallback(e => whole = e.newValue);
                panel.Add(all);
            }
            void Put(BankTab tab)
            {
                if (whole) tabs.MoveAll(shown, tab); else tabs.Move(itemId, tab);
                CloseBankTabWindow();
                string what = whole ? $"{shown.Count:N0} items" : item.DisplayName;
                ShowNotice(tab != null ? $"{what} moved to {tab.name}." : $"{what} moved back to the normal tab.", listed: false);
            }
            var row = Div("bank-tab-panel__row");
            foreach (var tab in tabs.All)
            {
                var button = PanelButton(tab.name, () => Put(tab), "bank-move-to-" + tab.id);
                button.EnableInClassList("bank-tab-panel__button--on", tab == now);
                row.Add(button);
            }
            if (!tabs.IsFull) row.Add(PanelButton("New tab", () => { var made = tabs.Add(null); Put(made); ShowEditTab(made); }, "bank-move-new"));
            panel.Add(row);
            var more = Div("bank-tab-panel__row", "bank-tab-panel__foot");
            more.Add(PanelButton("Back to the normal tab", () => Put(null), "bank-move-back"));
            more.Add(PanelButton("Where from, what for", () => { CloseBankTabWindow(); ShowItemInfo(item); }));
            panel.Add(more);
        }

        private void ShowEditTab(BankTab tab, bool sure = false)
        {
            var tabs = currentSession?.BankTabs;
            if (tabs == null || tab == null) return;
            var panel = BankTabPanel("Your tab");
            var name = new TextField("Name") { name = "bank-tab-name", value = tab.name, maxLength = BankTabs.LongestName };
            name.AddToClassList("bank-tab-panel__name");
            name.RegisterValueChangedCallback(e => tabs.Rename(tab, e.newValue));
            panel.Add(name);

            panel.Add(Words("Picture", "stop-panel__section"));
            if (tab.items.Count == 0) panel.Add(Words("First put an item in this tab: drag it onto the tab, or right click it in the bank.", "bank-tab-panel__about"));
            else
            {
                var pictures = new ScrollView(ScrollViewMode.Vertical);
                pictures.AddToClassList("bank-tab-panel__pictures");
                string shownNow = string.IsNullOrEmpty(tab.icon) ? tab.items[0] : tab.icon;
                foreach (string id in tab.items)
                    if (database.FindItem(id) is { } item && ItemImage(item) is { } art)
                    {
                        var choice = new Button(() => { tabs.SetIcon(tab, id); ShowEditTab(tab); }) { tooltip = item.DisplayName };
                        choice.AddToClassList("bank-tab-panel__picture");
                        choice.EnableInClassList("bank-tab-panel__picture--on", id == shownNow);
                        var image = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        image.AddToClassList("bank-tab-panel__art");
                        choice.Add(image);
                        pictures.Add(choice);
                    }
                panel.Add(pictures);
            }

            var keeps = new Toggle("Keep the place of items that run out") { value = !tab.forgets, name = "bank-tab-keeps", tooltip = "On: when you get more of them, they land here again. Off: they go back to the normal tab." };
            keeps.AddToClassList("settings-panel__toggle");
            keeps.RegisterValueChangedCallback(e => tabs.SetForgets(tab, !e.newValue));
            panel.Add(keeps);

            int at = tabs.All.ToList().IndexOf(tab);
            var row = Div("bank-tab-panel__row", "bank-tab-panel__foot");
            var left = PanelButton("Move left", () => { tabs.Shift(tab, -1); ShowEditTab(tab); }, "bank-tab-left");
            var right = PanelButton("Move right", () => { tabs.Shift(tab, 1); ShowEditTab(tab); }, "bank-tab-right");
            Allow(left, at > 0 ? null : "It is the first one.", "One place to the left");
            Allow(right, at < tabs.All.Count - 1 ? null : "It is the last one.", "One place to the right");
            row.Add(left);
            row.Add(right);
            row.Add(PanelButton(sure ? "Click again to delete" : "Delete tab", () =>
            {
                if (!sure && tab.items.Count > 0) { ShowEditTab(tab, true); return; }
                tabs.Remove(tab);
                CloseBankTabWindow();
                ShowNotice("The tab is gone. Its items are in the normal tabs again.", listed: false);
            }, "bank-tab-delete"));
            panel.Add(row);
            if (sure) panel.Add(Words("You lose nothing: the items go back to the normal tabs.", "bank-tab-panel__about"));
        }
    }
}
