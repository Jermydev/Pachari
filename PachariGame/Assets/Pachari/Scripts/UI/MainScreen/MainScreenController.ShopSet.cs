using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>"Buy all 6 and put them on": one button above the gear of a skill in the shop (see ShopSet).</summary>
    public partial class MainScreenController
    {
        /// <summary>The button, or null when nothing on the tab would help the player.</summary>
        private Button ShopSetButton(ShopTab tab)
        {
            var set = ShopSet.For(currentSession, database, tab);
            int missing = set.Missing.Count, payable = set.Payable.Count;
            if (missing + set.Lying.Count == 0) return null;
            int count = payable > 0 ? payable : missing;
            string what = count == 1 ? "Buy 1 piece and put it on" : count == tab.Gear.Count ? $"Buy all {count} and put them on"
                : count == missing ? $"Buy the {count} you need and put them on" : $"Buy {count} of {missing} and put them on";
            long gold = payable > 0 ? set.Gold : set.Missing.Sum(o => (long)currentSession.ShopPrice(o.GoldCost));
            var button = new Button(() => BuyShopSet(tab)) { name = "shop-set", text = missing == 0 ? $"Put on the {set.Lying.Count} you have" : $"{what}, {gold:N0} gold" };
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("shop-set");
            Allow(button, missing == 0 ? null : !inventory.HasSlotsFor(1) ? "Your bank is full. Sell something first." : payable == 0 ? GoldShort(currentSession.ShopPrice(set.Missing[0].GoldCost)) : null);
            return button;
        }

        private void BuyShopSet(ShopTab tab)
        {
            var set = ShopSet.For(currentSession, database, tab); // asked again: the gold may have changed since the button was drawn
            bool held = set.Lying.Concat(set.Payable).Any(o => currentSession.Combat.IsInTheFight(tab.Skill.Id, o.Item.EquipmentSlot));
            int worn = set.Buy(currentSession, database, tab.Skill);
            shopStatus.text = held ? $"{(worn == 0 ? "" : worn == 1 ? $"You wear 1 new piece for {tab.Name}. " : $"You wear {worn} new pieces for {tab.Name}. ")}{CombatManager.StopToChangeText}" : worn == 0 ? "Cannot buy that: check your gold and bank space."
                : worn < set.Lying.Count + set.Payable.Count ? $"You wear {worn} new {(worn == 1 ? "piece" : "pieces")} for {tab.Name}. Your bank has no room for more."
                : worn == 1 ? $"You wear 1 new piece for {tab.Name}." : $"You wear {worn} new pieces for {tab.Name}.";
            RefreshShopView();
            combatPanel?.Refresh();
        }
    }
}
