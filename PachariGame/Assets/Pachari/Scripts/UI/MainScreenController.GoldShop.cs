using System;
using System.Linq;
using System.Text;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The shop pages that gold is for: which tabs there are, when they are redrawn, and the bank space page.</summary>
    public partial class MainScreenController
    {
        private const string BankSpaceCategory = ShopTabs.BankSpaceKey;
        private static readonly int[] SlotPacks = { 1, 5, 10 };
        private Button bankMoreButton;
        private string goldShopKey;
        private string slotsAskedOn; // the button that waits for its second click
        private IVisualElementScheduledItem slotsAskEnds;

        private bool IsGoldShopPage => shopSelectedCategory != ShopTabs.PotionsKey; // the potion tab alone is an ordinary list

        /// <summary>Fills the list for one of these pages; false for an ordinary shop tab.</summary>
        private bool AddGoldShopPage()
        {
            if (!IsGoldShopPage) return false;
            if (shopSelectedCategory == BankSpaceCategory) AddBankSpaceRows();
            else if (shopSelectedCategory == OutfitsCategory) AddOutfitRows();
            else if (SelectedShopTab is { } tab) AddSkillShopPage(tab);
            goldShopKey = GoldShopKey();
            return true;
        }

        /// <summary>
        /// True while one of these pages is open and nothing on it would look different. Gold and items change all the time
        /// while the player works, and redrawing then would swallow clicks.
        /// </summary>
        private bool GoldShopUnchanged() => IsGoldShopPage && goldShopKey == GoldShopKey();

        private string GoldShopKey()
        {
            var key = new StringBuilder(shopSelectedCategory).Append('/').Append(currentSession.ExtraBankSlots);
            foreach (var goal in currentSession.Pins.Goals) key.Append(goal.Key);
            if (shopSelectedCategory == OutfitsCategory)
            {
                var tried = Wardrobe.Find(triedLookId);
                return key.Append(triedLookId).Append(currentSession.Wardrobe.Look).Append(tried != null && currentSession.Gold >= tried.GoldCost ? 'y' : 'n')
                    .Append(CampView.CharacterFor(LocalCampStyle, LocalCampLevel(LocalCampStyle))).ToString();
            }
            if (shopSelectedCategory == BankSpaceCategory)
            {
                foreach (int pack in SlotPacks) key.Append(currentSession.Gold >= currentSession.BankSlotPrice(pack) ? 'y' : 'n');
                return key.Append(slotsAskedOn).ToString();
            }
            key.Append('/').Append(currentSession.Tools.OwnedCount).Append('/').Append(currentSession.Tools.PotionLimitLess);
            key.Append(GoldUsesKey(GoldUses.For(currentSession, database)));
            foreach (var upgrade in ToolUpgrades.All(database))
            {
                if (currentSession.Tools.Owns(upgrade.Id)) continue;
                bool shown = ShopTabs.KeyFor(upgrade) == shopSelectedCategory;
                key.Append(currentSession.Gold >= upgrade.GoldCost && currentSession.UpgradeLevel(upgrade) >= upgrade.RequiredLevel ? 'y' : 'n');
                if (shown) key.Append(currentSession.UpgradeLevel(upgrade));
                foreach (var cost in upgrade.Materials) key.Append(shown ? inventory.Count(cost.ItemId) : inventory.Count(cost.ItemId) >= cost.Count ? 1 : 0).Append(',');
            }
            // Gear and seeds: whether each can be bought, is owned, or the bank is full.
            foreach (var tab in ShopTabs.All(database).Where(t => t.IsSkill))
                foreach (var offer in tab.Gear.Concat(tab.Seeds)) key.Append(OfferState(offer));
            return key.ToString();
        }

        /// <summary>Gold moved: a page that shows what can be bought follows it.</summary>
        private void RefreshGoldShopIfNeeded()
        {
            RefreshBankMoreButton();
            if (shopView == null || currentSession == null || shopView.style.display != DisplayStyle.Flex) return;
            if (IsGoldShopPage && !GoldShopUnchanged()) RefreshShopView();
        }

        // ---- Bank space ----

        private void AddBankSpaceRows()
        {
            int extra = currentSession.ExtraBankSlots;
            var row = new VisualElement();
            row.AddToClassList("shop-offer");
            var body = new VisualElement();
            body.AddToClassList("shop-offer__body");
            row.Add(body);
            void Line(string text, string style)
            {
                var label = new Label(text);
                label.AddToClassList(style);
                body.Add(label);
            }
            Line($"Bank space: {inventory.Capacity} slots", "shop-offer__name");
            Line($"{inventory.UsedSlots} in use. The bank can grow to {BankSpace.MostSlots} slots.", "shop-offer__category");
            if (extra >= BankSpace.MostExtra) Line("Your bank is as big as it gets.", "shop-offer__detail");
            else
            {
                Line("Every kind of item takes one slot. Each new slot costs a little more than the last.", "shop-offer__detail");
                int cheaper = currentSession.Tools.SharedSum(UpgradeKind.BankPrice);
                if (cheaper > 0) Line($"Your Bank Clerk makes slots {cheaper}% cheaper.", "shop-offer__detail");
                var packs = new VisualElement();
                packs.AddToClassList("shop-offer__packs");
                foreach (int pack in SlotPacks.Where(n => extra + n <= BankSpace.MostExtra))
                {
                    long price = currentSession.BankSlotPrice(pack);
                    string asksOn = "shop" + pack;
                    var button = new Button(() => ClickBankSlots(pack, asksOn))
                        { text = slotsAskedOn == asksOn ? $"Click again: {price:N0} gold" : $"{pack} {(pack == 1 ? "slot" : "slots")} · {price:N0} gold" };
                    button.EnableInClassList("bank__sell-button--confirm", slotsAskedOn == asksOn);
                    button.AddToClassList("button");
                    button.AddToClassList("button--primary");
                    button.AddToClassList("shop-offer__pack-button");
                    Allow(button, GoldShort(price));
                    // Not enough gold yet: the pack can be a goal.
                    var column = new VisualElement();
                    column.AddToClassList("shop-offer__pack");
                    column.Add(button);
                    if (currentSession.Gold < price) column.Add(GoalPinButton(GoalKind.BankSlots, "bank", extra + pack));
                    packs.Add(column);
                }
                row.Add(packs);
            }
            shopList.Add(row);
        }

        // Gold spent here does not come back, so a big sum takes a second click within a few seconds, like selling a whole stack.
        private void ClickBankSlots(int slots, string button)
        {
            if (currentSession == null) return;
            long price = currentSession.BankSlotPrice(slots);
            bool asks = currentSession.Gold >= price && BankSpace.AsksFirst(price, button, slotsAskedOn);
            AskBankSlots(asks ? button : null);
            if (!asks) BuyBankSlots(slots);
        }

        private void AskBankSlots(string button)
        {
            slotsAskEnds?.Pause();
            slotsAskedOn = button;
            if (button != null) slotsAskEnds = (shopView ?? bankMoreButton)?.schedule.Execute(() => AskBankSlots(null)).StartingIn(4000);
            RefreshGoldShopIfNeeded();
        }

        private void BuyBankSlots(int slots)
        {
            if (currentSession == null) return;
            bool bought = currentSession.BuyBankSlots(slots);
            shopStatus.text = bought ? $"Your bank now has {inventory.Capacity} slots." : "Not enough gold for more bank space.";
            RefreshBankRow();
            RefreshBankMoreButton();
            if (shopView != null && shopView.style.display == DisplayStyle.Flex) RefreshShopView();
        }

        // The same purchase, one slot at a time, beside the bank's own slot counter.
        private void SetUpBankSpace(VisualElement root)
        {
            var stats = root.Q("bank-slots")?.parent;
            if (stats == null) return;
            bankMoreButton = new Button(() => ClickBankSlots(1, "bank")) { name = "bank-more", tooltip = "Buy one more bank slot. The shop sells them in fives and tens too." };
            bankMoreButton.AddToClassList("button");
            bankMoreButton.AddToClassList("bank__more");
            stats.Insert(0, bankMoreButton);
        }

        private void RefreshBankMoreButton()
        {
            if (bankMoreButton == null || currentSession == null) return;
            bool full = currentSession.ExtraBankSlots >= BankSpace.MostExtra;
            SetDisplay(bankMoreButton, !full);
            if (full) return;
            long price = currentSession.BankSlotPrice(1);
            bankMoreButton.text = slotsAskedOn == "bank" ? $"Click again: {price:N0} gold" : $"+1 slot · {price:N0} gold";
            bankMoreButton.EnableInClassList("bank__sell-button--confirm", slotsAskedOn == "bank");
            Allow(bankMoreButton, GoldShort(price), "Buy one more bank slot. The shop sells them in fives and tens too.");
        }
    }
}
