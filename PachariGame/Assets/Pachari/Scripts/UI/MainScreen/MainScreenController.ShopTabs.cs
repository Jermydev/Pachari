using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands on a tab of the shop: gear, seeds and potions as cards, upgrades and bank space as rows that open and close.
    /// ShopTabs decides what is on each tab; this draws them. The head and the tabs themselves are in ShopHead.
    /// </summary>
    public partial class MainScreenController
    {
        private ShopTab SelectedShopTab => ShopTabs.Find(database, shopSelectedCategory);

        /// <summary>A skill's page (or the Everything page): gear, seeds and upgrades, each part with its own heading. What can be
        /// bought now comes first (see ShopOrder).</summary>
        private void AddSkillShopPage(ShopTab tab)
        {
            if (tab.Kind == ShopTabKind.Everything) AddGoldUses();
            foreach (var part in shopShelf.Keep(tab.Key + ".parts", ShopOrder.Parts(currentSession, database, tab), p => p.ToString()))
                switch (part)
                {
                    case ShopPartKind.Gear:
                        var gear = AddShopPart("gear", tab.Gear.All(IsTooEarly) ? $"{tab.Name} gear for later" : $"Gear for {ShopNameOf(tab)}", InOrder(tab.Key + ".gear", tab.Gear).Select(OfferCard));
                        if (gear != null && ShopSetButton(tab) is { } all) { gear.Insert(1, all); gear.AddToClassList("shop-part--set"); } // under the heading
                        break;
                    case ShopPartKind.Ammo: AddShopPart("ammo", tab.Ammo[0].Category, InOrder(tab.Key + ".ammo", tab.Ammo).Select(PotionCard)); break;
                    case ShopPartKind.Seeds: AddShopPart("seeds", "Seeds", InOrder(tab.Key + ".seeds", tab.Seeds).Select(OfferCard)); break;
                    case ShopPartKind.Upgrades: AddToolUpgradeRows(tab); break;
                    case ShopPartKind.BankSpace: AddBankSpacePart(tab); break;
                }
        }

        private readonly ShopShelf shopShelf = new();

        private IEnumerable<ShopOffer> InOrder(string list, IEnumerable<ShopOffer> offers) => shopShelf.Keep(list, ShopOrder.Offers(currentSession, database, offers), o => o.Item.Id);

        private VisualElement AddShopPart(string kind, string title, IEnumerable<VisualElement> cards)
        {
            var part = Div("shop-part", "shop-part--" + kind);
            part.Add(Words(title, "shop-part__heading"));
            var holder = Div("shop-cards");
            foreach (var card in cards) holder.Add(card);
            holder.RegisterCallback<GeometryChangedEvent>(_ => FitCards(holder));
            part.Add(holder);
            shopList.Add(part);
            return part;
        }

        private const int MostOnAShopShelf = 6;

        /// <summary>On a computer all rows of a shelf have the same steps from the left, and nothing stands alone in a last row when the rows can share.</summary>
        private void FitCards(VisualElement shelf)
        {
            float room = shelf.contentRect.width;
            if (phoneLayout || shelf.childCount == 0 || float.IsNaN(room) || room <= 0f) return;
            float least = (shelf[0].ClassListContains("shop-card--packs") ? 236f : 190f) * (1f + LettersLarger * .9f); // "50 packs for 11,250 gold" is the longest
            int fit = Mathf.Clamp(Mathf.FloorToInt(room / least), 1, MostOnAShopShelf), rows = Mathf.CeilToInt(shelf.childCount / (float)fit);
            int inARow = Mathf.Max(Mathf.CeilToInt(shelf.childCount / (float)rows), Mathf.Min(fit, 3));
            var step = Length.Percent(Mathf.Floor(10000f / inARow) / 100f); // never rounded up, or the last one falls into the next row
            foreach (var card in shelf.Children()) if (card.style.width != step) card.style.width = step;
        }

        private char OfferState(ShopOffer offer) => ShopOrder.StateOf(currentSession, offer);
        private bool IsTooEarly(ShopOffer offer) => ShopOrder.IsTooEarly(currentSession, database, offer);

        // Fitting pictures the game already has; the tabs without one show none.
        private UnityEngine.Texture2D ShopTabPicture(ShopTab tab) => tab.Kind switch
        {
            ShopTabKind.Skill => tab.Skill.Icon,
            ShopTabKind.Potions => database.FindItem("small_health_potion")?.Icon,
            ShopTabKind.BankSpace => bankIcon,
            _ => null,
        };

        // A class is somebody, a skill is not: "for the Knight", but "for Mining".
        private static string ShopNameOf(ShopTab tab) => tab.Key is "melee" or "ranged" or "magic" ? $"the {tab.Name}" : tab.Name;

        /// <summary>A calm card: picture, name and what it does. At its end a golden button if it can be bought, else only its price.</summary>
        private VisualElement OfferCard(ShopOffer offer)
        {
            var card = Div("shop-card");
            var body = OfferTop(card, offer, offer.Item.IsEquipment ? BonusText(offer.Item).Replace(" · ", ", ") : offer.Detail);
            bool early = IsTooEarly(offer);
            if (early) body.Add(Words($"{(phoneLayout ? "From" : "Requires")} {database.Get(offer.SkillId)?.DisplayName} level {ShopOrder.LevelOf(database, offer)}", "shop-card__detail", "shop-card__early"));
            char state = OfferState(offer);
            long price = currentSession.ShopPrice(offer.GoldCost);
            card.EnableInClassList("shop-card--owned", state == 'o');
            if (state != 'y') { card.Add(NotNow(state, price)); return card; }
            var button = new Button(() => BuyShopOffer(offer)) { text = $"Buy for {price:N0} gold" };
            button.AddToClassList("button");
            button.AddToClassList("shop-card__button");
            card.Add(button);
            return card;
        }

        // What stands where the button would be.
        private Label NotNow(char state, long price) => state == 'o' ? QuietWord("Owned", "You already have this.")
            : state == 'f' ? QuietWord("Bank full", "Your bank is full. Sell something first.") : PlainPrice(price, GoldShort(price));

        /// <summary>Picture, name and one line of a card. A click opens the item's page, the mouse on it shows its card.</summary>
        private VisualElement OfferTop(VisualElement card, ShopOffer offer, string detail)
        {
            var top = Div("shop-card__top");
            if (offer.Item.Icon != null)
            {
                var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                GearPicture.ShowSmall(icon, offer.Item.Icon);
                icon.AddToClassList("shop-card__icon");
                top.Add(icon);
            }
            var body = Div("shop-card__body");
            body.Add(Words(offer.Item.DisplayName, "shop-card__name"));
            body.Add(Words(detail, "shop-card__detail"));
            top.Add(body);
            card.Add(top);
            MakeItemLink(top, offer.Item);
            RegisterItemTooltip(card, offer.Item);
            return body;
        }

        /// <summary>Health potions and arrows come in packs, several at once. Each number of packs that can be paid has its button, the next one its price.</summary>
        private VisualElement PotionCard(ShopOffer offer)
        {
            var card = Div("shop-card", "shop-card--packs");
            var body = OfferTop(card, offer, offer.Detail);
            string locked = currentSession.WhyNotSold(offer.Item);
            if (locked.Length > 0) body.Add(Words(locked, "shop-card__detail", "shop-card__early"));
            var packs = Div("shop-card__packs");
            card.Add(packs);
            long price = currentSession.ShopPrice(offer.GoldCost);
            char state = OfferState(offer);
            if (state == 'f') { packs.Add(NotNow(state, price)); return card; }
            foreach (int count in PackChoices)
            {
                string text = $"{count} {(count == 1 ? "pack" : "packs")} for {price * count:N0} gold";
                if (locked.Length > 0 || currentSession.Gold < price * count)
                {
                    packs.Add(QuietWord(text, locked.Length > 0 ? locked : GoldShort(price * count)));
                    break;
                }
                var pack = new Button(() => BuyShopOffer(offer, count)) { text = text };
                pack.AddToClassList("button");
                pack.AddToClassList("shop-card__button");
                packs.Add(pack);
            }
            return card;
        }
    }
}
