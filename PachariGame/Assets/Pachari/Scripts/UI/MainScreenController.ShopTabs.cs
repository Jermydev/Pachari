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
    /// The shop's tabs: one per skill (its gear, seeds and upgrades in separate parts), then the ones that belong to no skill.
    /// ShopTabs decides what is on each tab; this draws them.
    /// </summary>
    public partial class MainScreenController
    {
        private ShopTab SelectedShopTab => ShopTabs.Find(database, shopSelectedCategory);

        private void DrawShopTabs(IReadOnlyList<ShopTab> tabs)
        {
            shopCategories.Clear();
            shopCategories.UnregisterCallback<GeometryChangedEvent>(OnShopTabsSized);
            shopCategories.RegisterCallback<GeometryChangedEvent>(OnShopTabsSized);
            // The group names say what the tabs are; the old question above them only took room.
            if (shopCategories.parent?.Q<Label>(className: "shop-categories__heading") is { } question) SetDisplay(question, false);
            var rows = new (string name, Func<ShopTab, bool> has)[]
            {
                ("GATHERING", t => t.Skill is { Group: SkillGroup.Gathering }),
                ("CRAFTING", t => t.Skill is { Group: SkillGroup.Crafting }),
                ("COMBAT", t => t.Skill is { Group: SkillGroup.Combat }),
                ("FOR ALL", t => !t.IsSkill),
            };
            foreach (var (name, has) in rows)
            {
                var mine = tabs.Where(has).ToList();
                if (mine.Count == 0) continue;
                var group = new VisualElement();
                group.AddToClassList("shop-tabgroup");
                group.EnableInClassList("shop-tabgroup--apart", name == "FOR ALL");
                group.EnableInClassList("shop-tabgroup--line", name is "GATHERING" or "CRAFTING"); // a row of its own, however wide the screen
                var label = new Label(name);
                label.AddToClassList("shop-tabgroup__label");
                group.Add(label);
                var buttons = new VisualElement();
                buttons.AddToClassList("shop-tabgroup__tabs");
                foreach (var tab in mine) buttons.Add(ShopTabButton(tab));
                if (name == "FOR ALL") buttons.Add(SoldLatelyButton("shop-sold-lately"));
                group.Add(buttons);
                shopCategories.Add(group);
            }
        }

        /// <summary>Below this width the combat tabs and the ones for all do not fit beside each other, so every group gets a row of its own.</summary>
        internal const float ShopTabsRoomy = 1800f;

        private static void OnShopTabsSized(GeometryChangedEvent e) =>
            ((VisualElement)e.currentTarget).EnableInClassList("shop-categories--narrow", e.newRect.width < ShopTabsRoomy);

        private Button ShopTabButton(ShopTab tab)
        {
            // The bank space page shows the steps that stand on the skills' tabs.
            var upgrades = tab.Kind == ShopTabKind.BankSpace ? ToolUpgrades.All(database).Where(u => u.IsBankSpace).ToList() : tab.Upgrades;
            int bought = upgrades.Count(u => currentSession.Tools.Owns(u.Id));
            bool canBuy = tab.Kind == ShopTabKind.BankSpace ? upgrades.Any(u => ShopOrder.RankOf(currentSession, u) == ShopRank.Now) : ShopOrder.HasSomethingNow(currentSession, database, tab);
            var button = new Button(() => { shopSelectedCategory = tab.Key; (shopList as ScrollView).scrollOffset = Vector2.zero; RefreshShopView(); }) { name = "shop-tab-" + tab.Key, tooltip = canBuy ? $"{tab.Name}: you can buy something here" : tab.Name };
            button.AddToClassList("upgrade-group");
            button.EnableInClassList("upgrade-group--selected", tab.Key == shopSelectedCategory);
            button.EnableInClassList("upgrade-group--ready", canBuy);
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
            string note = canBuy ? "You can buy" : upgrades.Count > 0 ? $"{bought} of {upgrades.Count} bought" : "";
            if (note.Length > 0)
            {
                var count = new Label(note) { pickingMode = PickingMode.Ignore };
                count.AddToClassList("upgrade-group__count");
                text.Add(count);
            }
            return button;
        }

        /// <summary>A skill's page (or the Everything page): gear, seeds and upgrades, each part with its own heading. What can be
        /// bought now comes first (see ShopOrder).</summary>
        private void AddSkillShopPage(ShopTab tab)
        {
            if (tab.Kind == ShopTabKind.Everything) AddGoldUses();
            foreach (var part in shopShelf.Keep(tab.Key + ".parts", ShopOrder.Parts(currentSession, database, tab), p => p.ToString()))
                switch (part)
                {
                    case ShopPartKind.Gear:
                        var gear = AddShopPart(tab.Gear.All(IsTooEarly) ? "GEAR FOR LATER" : "GEAR", InOrder(tab.Key + ".gear", tab.Gear).Select(OfferCard), true);
                        if (gear != null && ShopSetButton(tab) is { } all) gear.Insert(1, all); // under the heading
                        break;
                    case ShopPartKind.Seeds: AddShopPart("SEEDS", InOrder(tab.Key + ".seeds", tab.Seeds).Select(OfferCard), true); break;
                    case ShopPartKind.Upgrades: AddToolUpgradeRows(tab); break;
                    case ShopPartKind.BankSpace: AddBankSpacePart(tab); break;
                }
        }

        private readonly ShopShelf shopShelf = new();

        private IEnumerable<ShopOffer> InOrder(string list, IEnumerable<ShopOffer> offers) => shopShelf.Keep(list, ShopOrder.Offers(currentSession, database, offers), o => o.Item.Id);

        private VisualElement AddShopPart(string title, IEnumerable<VisualElement> rows, bool grid = false)
        {
            var list = rows.ToList();
            if (list.Count == 0) return null;
            var part = Div("shop-part");
            part.AddToClassList("shop-part--" + title.ToLowerInvariant().Split(' ')[0]);
            part.Add(Words(title, "shop-part__heading"));
            var holder = part;
            if (grid)
            {
                holder = Div("shop-cards");
                part.Add(holder);
            }
            foreach (var row in list) holder.Add(row);
            shopList.Add(part);
            return part;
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

        /// <summary>A compact card for gear and seeds: picture, name, what it gives, and the price button.</summary>
        private VisualElement OfferCard(ShopOffer offer)
        {
            var card = new VisualElement();
            card.AddToClassList("shop-card");
            var top = new VisualElement();
            top.AddToClassList("shop-card__top");
            if (offer.Item.Icon != null)
            {
                var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("shop-card__icon");
                top.Add(icon);
            }
            var body = new VisualElement();
            body.AddToClassList("shop-card__body");
            body.Add(Words(offer.Item.DisplayName, "shop-card__name"));
            bool early = IsTooEarly(offer);
            if (offer.Item.IsEquipment)
            {
                // Which slot it goes in, then what it does; the level only while it still stands in the way.
                body.Add(Words($"{PickerSlotName(offer.Item.EquipmentSlot)} · {BonusText(offer.Item)}", "shop-card__detail"));
            }
            else body.Add(Words(offer.Detail, "shop-card__detail"));
            if (early) body.Add(Words($"To {(offer.IsSeed ? "plant" : "wear")} at {database.Get(offer.SkillId)?.DisplayName} level {ShopOrder.LevelOf(database, offer)} (you are {playerSkills.GetLevel(offer.SkillId)})", "shop-card__detail", "shop-card__early"));
            top.Add(body);
            card.Add(top);
            MakeItemLink(top, offer.Item);

            char state = OfferState(offer);
            var button = new Button(() => BuyShopOffer(offer));
            button.AddToClassList("button");
            button.EnableInClassList("button--primary", !early);
            button.AddToClassList("shop-card__button");
            button.text = state == 'o' ? "Owned" : state == 'f' ? "Bank full" : $"Buy · {currentSession.ShopPrice(offer.GoldCost):N0} gold";
            Allow(button, state == 'y' ? null : state == 'o' ? "You already have this." : state == 'f' ? "Your bank is full. Sell something first." : GoldShort(currentSession.ShopPrice(offer.GoldCost)));
            card.Add(button);
            RegisterItemTooltip(card, offer.Item);
            return card;
        }

        private VisualElement OfferRow(ShopOffer offer)
        {
            var row = new VisualElement();
            row.AddToClassList("shop-offer");
            if (offer.Item.Icon != null)
            {
                var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("shop-offer__icon");
                row.Add(icon);
            }
            else
            {
                var icon = new Label(offer.Item.IsEquipment ? "✦" : "•");
                icon.AddToClassList("shop-offer__placeholder");
                row.Add(icon);
            }
            var body = new VisualElement();
            body.AddToClassList("shop-offer__body");
            var name = new Label(offer.Item.DisplayName);
            name.AddToClassList("shop-offer__name");
            string locked = currentSession.WhyNotSold(offer.Item);
            var detail = new Label(locked.Length > 0 ? $"{offer.Detail}\n{locked}" : offer.Detail);
            detail.AddToClassList("shop-offer__detail");
            body.Add(name);
            body.Add(detail);
            row.Add(body);

            char state = OfferState(offer);
            bool alreadyOwned = state == 'o';
            bool canBuy = state == 'y';
            bool isPotionPack = string.Equals(offer.Category, ShopCatalog.PotionsCategory, StringComparison.Ordinal);
            var button = new Button(() => BuyShopOffer(offer));
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("shop-offer__button");
            button.text = alreadyOwned ? "Owned" : inventory.CanAdd(offer.Item.Id) ? $"Buy · {currentSession.ShopPrice(offer.GoldCost):N0} gold" : "Bank full";
            Allow(button, canBuy ? null : alreadyOwned ? "You already have this." : !inventory.CanAdd(offer.Item.Id) ? "Your bank is full. Sell something first." : GoldShort(currentSession.ShopPrice(offer.GoldCost)));
            if (isPotionPack && !alreadyOwned)
            {
                // Packs of 1, 5 or 20 at once; a size you cannot afford is greyed out.
                var packs = new VisualElement();
                packs.AddToClassList("shop-offer__packs");
                foreach (int count in PackChoices)
                {
                    int packCount = count;
                    var pack = new Button(() => BuyShopOffer(offer, packCount)) { text = $"{packCount} {(packCount == 1 ? "pack" : "packs")} · {(long)currentSession.ShopPrice(offer.GoldCost) * packCount:N0} gold" };
                    pack.AddToClassList("button");
                    pack.AddToClassList("button--primary");
                    pack.AddToClassList("shop-offer__pack-button");
                    Allow(pack, locked.Length > 0 ? locked : inventory.CanAdd(offer.Item.Id) ? GoldShort((long)currentSession.ShopPrice(offer.GoldCost) * packCount) : "Your bank is full. Sell something first.");
                    packs.Add(pack);
                }
                row.Add(packs);
            }
            else row.Add(button);
            RegisterItemTooltip(row, offer.Item);
            return row;
        }
    }
}
