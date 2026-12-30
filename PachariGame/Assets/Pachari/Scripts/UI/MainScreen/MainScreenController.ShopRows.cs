using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The upgrades and the bank space of a skill in the shop are rows that open and close. A row says what waits in it. It is open while
    /// something in it can be bought, until the player opens or closes it by hand: that stays, on this computer.
    /// </summary>
    public partial class MainScreenController
    {
        internal const string ShopRowKey = "Pachari.Shop.Open.";
        // As it was at the first look on this visit, so nothing closes under the mouse after a purchase.
        private readonly Dictionary<string, bool> shopOpen = new();

        /// <param name="kind">What is in it: "upgrades" or "space".</param>
        /// <param name="fill">Puts the contents in. Only called once it is open.</param>
        private void AddShopRow(ShopTab tab, string kind, string title, IReadOnlyList<ToolUpgrade> upgrades, Action<VisualElement> fill)
        {
            string key = tab.Key + "." + kind;
            int buyable = upgrades.Count(u => currentSession.MissingFor(u).Count == 0 && !currentSession.Tools.Owns(u.Id));
            if (!shopOpen.TryGetValue(key, out bool open))
                shopOpen[key] = open = PlayerPrefs.HasKey(ShopRowKey + key) ? PlayerPrefs.GetInt(ShopRowKey + key) == 1
                    : buyable > 0 || ShowAllGroups || ShopOrder.Parts(currentSession, database, tab).Count == 1; // the only thing on the page

            var part = Div("shop-part", "shop-fold", "shop-part--" + kind);
            var body = Div("shop-fold__body");
            var head = new Button { name = "shop-row-" + kind };
            head.AddToClassList("shop-fold__head");
            head.Add(Seen(title, "shop-fold__title"));
            var note = Seen(buyable > 0 ? $"{buyable} you can buy" : ShopRowNote(upgrades), "shop-fold__note");
            note.EnableInClassList("shop-fold__note--buy", buyable > 0);
            head.Add(note);
            var arrow = Seen("", "shop-fold__arrow");
            head.Add(arrow);
            part.Add(head);
            part.Add(body);
            shopList.Add(part);
            head.clicked += () =>
            {
                Show(!shopOpen[key]);
                PlayerPrefs.SetInt(ShopRowKey + key, shopOpen[key] ? 1 : 0);
            };
            Show(open);

            void Show(bool on)
            {
                shopOpen[key] = on;
                if (on && body.childCount == 0) fill(body);
                SetDisplay(body, on);
                part.EnableInClassList("shop-fold--open", on);
                arrow.text = on ? "\u2013" : "+";
                head.tooltip = on ? "Fold this away" : "Show this";
            }

            static Label Seen(string text, string style)
            {
                var label = Words(text, style);
                label.pickingMode = PickingMode.Ignore;
                return label;
            }
        }

        // Nothing in it can be bought now: what it waits for, or how far the player is.
        private string ShopRowNote(IReadOnlyList<ToolUpgrade> upgrades)
        {
            var left = upgrades.Where(u => !currentSession.Tools.Owns(u.Id)).ToList();
            if (left.Count == 0) return "All bought";
            var next = left.OrderBy(u => u.RequiredLevel).First();
            return currentSession.UpgradeLevel(next) < next.RequiredLevel ? $"{(phoneLayout ? "from" : "requires")} {(next.IsForEverything ? "total" : next.SkillName)} level {next.RequiredLevel:N0}" : BoughtOf(upgrades);
        }

        private string BoughtOf(IReadOnlyList<ToolUpgrade> upgrades) => $"{upgrades.Count(u => currentSession.Tools.Owns(u.Id))} of {upgrades.Count} bought";

        /// <summary>A link leads to this upgrade: its row is open on this visit, whatever the player chose for it.</summary>
        private void OpenShopRowOf(ToolUpgrade upgrade) => shopOpen[ShopTabs.KeyFor(upgrade) + (upgrade.IsBankSpace ? ".space" : ".upgrades")] = true;

        /// <summary>A price that cannot be paid now is only a price. Its hover box says what is missing.</summary>
        private static Label PlainPrice(long gold, string why) => QuietWord($"{gold:N0} gold", why);

        private static Label QuietWord(string text, string why)
        {
            var label = Words(text, "shop-price");
            label.tooltip = why ?? "";
            return label;
        }
    }
}
