using System;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>"Sold lately": the last sales, and buying them back. A window, opened from the bank and from the shop.</summary>
    public partial class MainScreenController
    {
        private static readonly (string name, long amount)[] BuyBackAmounts = { ("All", long.MaxValue), ("1", 1), ("10", 10), ("100", 100) };

        private VisualElement soldWindow, soldList;
        private SoldLately boundSales;
        private long buyBackAmount = long.MaxValue;
        private bool IsSoldLatelyOpen => soldWindow != null;

        private Button SoldLatelyButton(string name)
        {
            var button = new Button(ShowSoldLately) { text = "Sold lately", name = name, tooltip = "Sold something by mistake? Get it back for the same gold." };
            button.AddToClassList("button");
            button.AddToClassList("sold-lately-button");
            Signs.PutOn(button, Signs.Of("sold_lately"));
            return button;
        }

        private void SetupSoldLately(VisualElement root)
        {
            CloseSoldLately();
            var tools = root.Q("bank-view")?.Q(className: "bank__tools");
            if (tools != null && tools.Q("bank-sold-lately") == null) tools.Add(SoldLatelyButton("bank-sold-lately"));
        }

        private void CloseSoldLately()
        {
            if (boundSales != null) boundSales.Changed -= DrawSales;
            boundSales = null;
            soldWindow?.RemoveFromHierarchy();
            soldWindow = soldList = null;
        }

        private void ShowSoldLately()
        {
            CloseSoldLately();
            if (uiRoot == null || currentSession == null) return;
            HideEquipmentTooltip();
            buyBackAmount = long.MaxValue;
            boundSales = currentSession.SoldLately;
            boundSales.Changed += DrawSales;
            var shade = soldWindow = RecordElement(uiRoot, new VisualElement { name = "sold-lately-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseSoldLately(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("sold-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Sold lately", "title");
            RecordButton(header, "Close", CloseSoldLately).name = "sold-lately-close";
            panel.Add(Words($"Your last {SoldLately.Most} sales. Get things back for the gold you got for them.", "sold-panel__about"));

            var amounts = Div("sold-panel__amounts");
            amounts.Add(Words("How many", "sold-panel__caption"));
            var typed = new TextField { name = "sold-lately-amount", maxLength = 12 };
            typed.textEdition.placeholder = "Other amount";
            typed.AddToClassList("stop-panel__field");
            foreach (var (name, amount) in BuyBackAmounts)
            {
                var choice = new Button { text = name, name = "sold-lately-" + name.ToLowerInvariant(), userData = amount };
                choice.clicked += () => { typed.SetValueWithoutNotify(""); typed.RemoveFromClassList("stop-panel__field--wrong"); Pick(amount); };
                choice.AddToClassList("button");
                choice.AddToClassList("stop-panel__choice");
                amounts.Add(choice);
            }
            typed.RegisterValueChangedCallback(e =>
            {
                long read = TypedAmount.Read(e.newValue);
                typed.EnableInClassList("stop-panel__field--wrong", e.newValue.Length > 0 && read <= 0);
                Pick(read > 0 ? read : long.MaxValue);
            });
            amounts.Add(typed);
            panel.Add(amounts);
            void Pick(long amount)
            {
                buyBackAmount = amount;
                foreach (var child in amounts.Children()) if (child.userData is long own) child.EnableInClassList("stop-panel__choice--on", own == amount);
                DrawSales();
            }

            soldList = new ScrollView(ScrollViewMode.Vertical) { name = "sold-lately-list" };
            soldList.AddToClassList("sold-panel__list");
            panel.Add(soldList);
            Pick(long.MaxValue);
        }

        private void DrawSales()
        {
            if (soldList == null || currentSession == null) return;
            // A redraw must not take the place of a keyboard or controller player away: it comes with every sale.
            var held = soldList.panel?.focusController.focusedElement as Button;
            int heldRow = held?.parent?.parent == soldList ? soldList.IndexOf(held.parent) : -1;
            object heldSale = heldRow >= 0 ? held.userData : null;
            soldList.Clear();
            if (boundSales.All.Count == 0) soldList.Add(Words("You have not sold anything yet. What you sell shows up here.", "sold-panel__empty"));
            foreach (var sale in boundSales.All)
            {
                if (database.FindItem(sale.itemId) is not { } item) continue;
                var row = Div("sold-row");
                var picture = new Image { image = ItemImage(item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                GearPicture.ShowSmall(picture, ItemImage(item));
                picture.AddToClassList("sold-row__picture");
                row.Add(picture);
                var body = Div("sold-row__body");
                body.Add(Words($"{sale.amount:N0} × {item.DisplayName}", "sold-row__name"));
                body.Add(Words($"{(sale.auto ? "Sold automatically" : "Sold")} for {sale.gold:N0} gold, {TimeAgo(sale.when)}", "sold-row__detail"));
                row.Add(body);
                long amount = Math.Min(buyBackAmount, sale.amount), price = SoldLately.PriceOf(sale, amount);
                var button = new Button(() => BuyBack(sale, amount)) { text = $"Buy back {(amount == sale.amount ? "all" : amount.ToString("N0"))} · {price:N0} gold", userData = sale };
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("sold-row__button");
                Allow(button, currentSession.HasRoomFor(sale.itemId) ? GoldShort(price) : "Your bank is full. Make room first.");
                row.Add(button);
                RegisterItemTooltip(row, item);
                soldList.Add(row);
            }
            if (heldRow < 0) return;
            var buttons = soldList.Query<Button>(className: "sold-row__button").ToList();
            (buttons.Find(b => b.userData == heldSale) ?? (buttons.Count > 0 ? buttons[Math.Min(heldRow, buttons.Count - 1)] : null))?.Focus();
        }

        private void BuyBack(Sale sale, long amount)
        {
            string name = database.FindItem(sale.itemId)?.DisplayName;
            if (!currentSession.BuyBack(sale, amount)) return;
            ShowNotice($"You have {amount:N0} × {name} again.", listed: false);
        }

        private static string TimeAgo(long when)
        {
            long minutes = Math.Max(0, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - when) / 60);
            return minutes < 1 ? "just now" : minutes < 60 ? $"{minutes} min ago" : minutes < 120 ? "1 hour ago" : minutes < 2880 ? $"{minutes / 60} hours ago" : $"{minutes / 1440} days ago";
        }
    }
}
