using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The upper part of the shop: one line about the player's gold, the four groups as tabs, and below them the skills of the open
    /// group as one row. A golden dot leads to what can be bought and was not looked at yet. ShopGroups decides, this draws.
    /// </summary>
    public partial class MainScreenController
    {
        // For players who want to see everything: the skills of all groups at once, and every row open.
        private static bool ShowAllGroups => GameSettings.ShowEverything;

        // A phone keeps all groups under each other: its buttons are small enough, and every tap counts there.
        private bool AreAllShopGroupsShown => ShowAllGroups || phoneLayout;

        private readonly Dictionary<ShopGroup, string> shopTabOfGroup = new(); // where the player was in each group
        private HashSet<string> shopLooked; // what can be bought and was looked at: no news any more
        private Label shopLine;

        private void SetUpShopHead(VisualElement root) => shopLine = root.Q<Label>("shop-line");

        /// <summary>The next profile, or the next visit after a change of the setting, begins anew.</summary>
        private void ForgetShopVisit()
        {
            shopShelf.Clear();
            shopOpen.Clear();
        }

        private void ForgetShop()
        {
            ForgetShopVisit();
            shopSelectedCategory = null;
            shopTabOfGroup.Clear();
            shopLooked = null;
        }

        // Upgrades the player saw in the shop on another day are no news either: the save knows them.
        private HashSet<string> ShopLooked => shopLooked ??= new HashSet<string>(ToolUpgrades.All(database).Select(u => u.Id).Where(currentSession.SawInShop));

        private bool HasShopNews(ShopTab tab) => ShopGroups.ReadyOn(currentSession, database, tab).Any(id => !ShopLooked.Contains(id));

        private void DrawShopHead(IReadOnlyList<ShopTab> tabs)
        {
            var open = SelectedShopTab;
            var group = ShopGroups.Of(open);
            shopTabOfGroup[group] = open.Key;
            ShopLooked.UnionWith(ShopGroups.ReadyOn(currentSession, database, open));
            RefreshShopLine();

            bool all = AreAllShopGroupsShown;
            shopCategories.Clear();
            shopCategories.EnableInClassList("shop-categories--grouped", !all);
            shopCategories.UnregisterCallback<GeometryChangedEvent>(OnShopTabsSized);
            if (all)
            {
                shopCategories.RegisterCallback<GeometryChangedEvent>(OnShopTabsSized);
                foreach (var each in ShopGroups.All) AddShopSkills(tabs, each, true);
                return;
            }
            var groups = Div("shop-groups");
            shopCategories.Add(groups);
            foreach (var each in ShopGroups.All) groups.Add(ShopGroupButton(tabs, each, each == group));
            AddShopSkills(tabs, group, false);
        }

        private Button ShopGroupButton(IReadOnlyList<ShopTab> tabs, ShopGroup group, bool isOpen)
        {
            var mine = tabs.Where(t => ShopGroups.Of(t) == group).ToList();
            var button = new Button(() => OpenShopTab(shopTabOfGroup.TryGetValue(group, out string last) ? last : mine[0].Key)) { name = "shop-group-" + group.ToString().ToLowerInvariant(), text = ShopGroups.NameOf(group) };
            button.AddToClassList("shop-category");
            button.AddToClassList("shop-group");
            button.EnableInClassList("shop-category--selected", isOpen);
            if (mine.Any(HasShopNews)) AddShopDot(button, ShopGroups.NameOf(group));
            return button;
        }

        // The skills of one group. When all groups are shown each row has its name in front.
        private void AddShopSkills(IReadOnlyList<ShopTab> tabs, ShopGroup group, bool named)
        {
            var row = Div("shop-tabgroup");
            row.EnableInClassList("shop-skills", !named);
            if (named)
            {
                row.EnableInClassList("shop-tabgroup--apart", group == ShopGroup.ForAll);
                row.EnableInClassList("shop-tabgroup--line", group is ShopGroup.Gathering or ShopGroup.Crafting); // a row of its own, however wide the screen
                row.Add(Words(ShopGroups.NameOf(group).ToUpperInvariant(), "shop-tabgroup__label"));
            }
            var buttons = Div("shop-tabgroup__tabs");
            foreach (var tab in tabs.Where(t => ShopGroups.Of(t) == group)) buttons.Add(ShopTabButton(tab));
            row.Add(buttons);
            if (!named) row.Add(SoldLatelyButton("shop-sold-lately"));
            else if (group == ShopGroup.ForAll) buttons.Add(SoldLatelyButton("shop-sold-lately"));
            shopCategories.Add(row);
        }

        /// <summary>Below this width the combat tabs and the ones for all do not fit beside each other, so every group gets a row of its own.</summary>
        internal const float ShopTabsRoomy = 1800f;

        private static void OnShopTabsSized(GeometryChangedEvent e) =>
            ((VisualElement)e.currentTarget).EnableInClassList("shop-categories--narrow", e.newRect.width < ShopTabsRoomy);

        private Button ShopTabButton(ShopTab tab)
        {
            var button = new Button(() => OpenShopTab(tab.Key)) { name = "shop-tab-" + tab.Key, tooltip = tab.Name };
            button.AddToClassList("upgrade-group");
            button.EnableInClassList("upgrade-group--selected", tab.Key == shopSelectedCategory);
            if (ShopTabPicture(tab) is { } picture)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("upgrade-group__icon");
                button.Add(icon);
            }
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("upgrade-group__text");
            button.Add(text);
            var name = new Label(tab.Name) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("upgrade-group__name");
            text.Add(name);
            if (HasShopNews(tab)) AddShopDot(button, tab.Name);
            return button;
        }

        private static void AddShopDot(Button button, string name)
        {
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("shop-dot");
            button.Add(dot);
            button.tooltip = $"{name}: something new you can buy";
        }

        private void OpenShopTab(string key)
        {
            shopSelectedCategory = key;
            shopStatus.text = ""; // it spoke of the page before
            ((ScrollView)shopList).scrollOffset = Vector2.zero;
            RefreshShopView();
        }

        /// <summary>The line follows the gold without drawing the page anew. What the last click did stands in its place.</summary>
        private void RefreshShopLine()
        {
            if (shopLine == null || SelectedShopTab is not { } tab) return;
            bool told = !string.IsNullOrEmpty(shopStatus.text);
            SetDisplay(shopStatus, told);
            SetDisplay(shopLine, !told);
            string line = ShopGroups.GoldLine(currentSession, database, tab);
            if (shopLine.text != line) shopLine.text = line;
        }
    }
}
