using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>"Sell spare work gear" in the bank: first the list and the gold, then one click. What the player wants to keep is unticked.</summary>
    public partial class MainScreenController
    {
        private void SetupSpareGear(VisualElement root)
        {
            var tools = root.Q("bank-view")?.Q(className: "bank__tools");
            if (tools == null || tools.Q("bank-spare-gear") != null) return;
            var button = new Button(ShowSpareGear) { text = "Sell spare work gear", name = "bank-spare-gear", tooltip = "Gathering and crafting gear you don't need anymore. You see the list first." };
            button.AddToClassList("button");
            button.AddToClassList("sold-lately-button");
            tools.Add(button);
        }

        private void ShowSpareGear()
        {
            if (currentSession == null) return;
            var spare = SpareGear.Find(currentSession, database);
            var panel = OpenFightWindow("spare-gear", "Spare work gear", "bank");
            panel.Add(Words(spare.Count == 0
                ? "You have no spare work gear. Gear for gathering and crafting that is worse than what you keep shows up here."
                : "You do not need these. Your best pieces stay, with everything worn, locked, legendary, in a saved gear set, or missing in a journal set.", "sold-panel__about"));
            if (spare.Count == 0) return;
            var chosen = new HashSet<SpareGear.Stack>(spare);
            var list = new ScrollView(ScrollViewMode.Vertical) { name = "spare-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("spare-list");
            panel.Add(list);
            var sell = new Button(() => SellSpare(chosen)) { name = "spare-sell" };
            sell.AddToClassList("button");
            sell.AddToClassList("button--primary");
            sell.AddToClassList("spare-sell");
            panel.Add(sell);
            new KeptRows().Show(list, spare.Select(stack => new KeptRows.Row(stack.Item.Id, "", () => (SpareRow(stack, chosen, Count), null))).ToList(), KeptRows.FirstScreen);
            Count();

            void Count()
            {
                long pieces = chosen.Sum(s => s.Count);
                sell.text = pieces == 0 ? "Nothing is checked" : $"Sell {pieces:N0} {(pieces == 1 ? "piece" : "pieces")} for {chosen.Sum(s => s.Gold):N0} gold";
                sell.SetEnabled(pieces > 0);
            }
        }

        private VisualElement SpareRow(SpareGear.Stack stack, HashSet<SpareGear.Stack> chosen, System.Action changed)
        {
            var row = Div("sold-row", "spare-row");
            var pick = new Toggle { value = true, tooltip = "Sell these" };
            pick.RegisterValueChangedCallback(e => { if (e.newValue) chosen.Add(stack); else chosen.Remove(stack); changed(); });
            row.Add(pick);
            var picture = new Image { image = ItemImage(stack.Item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            GearPicture.ShowSmall(picture, ItemImage(stack.Item));
            picture.AddToClassList("sold-row__picture");
            row.Add(picture);
            var body = Div("sold-row__body");
            var name = Words($"{stack.Count:N0} × {stack.Item.DisplayName}", "sold-row__name");
            GearLook.MarkName(name, stack.Item);
            body.Add(name);
            body.Add(Words($"{database.Get(stack.Item.EquipmentSkillId)?.DisplayName}, {PickerSlotName(stack.Item.EquipmentSlot)} · {BonusText(stack.Item)}", "sold-row__detail"));
            row.Add(body);
            row.Add(Words($"{stack.Gold:N0} gold", "spare-row__gold"));
            RegisterItemTooltip(row, stack.Item);
            return row;
        }

        private void SellSpare(IEnumerable<SpareGear.Stack> chosen)
        {
            var (pieces, gold) = SpareGear.Sell(currentSession, database, chosen);
            CloseFightWindow();
            HideEquipmentTooltip();
            ShowNotice(pieces == 0 ? "Nothing was sold" : $"Sold {pieces:N0} {(pieces == 1 ? "piece" : "pieces")} of work gear for {gold:N0} gold. \"Sold lately\" gives the last ones back");
        }
    }
}
