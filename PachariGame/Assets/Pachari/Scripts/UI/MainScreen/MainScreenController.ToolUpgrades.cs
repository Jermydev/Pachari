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
    /// The upgrades part of a shop tab: the ones that can be bought now, the ones that only gold or a material is missing for,
    /// then the later ones with the level they ask for. Bought ones are ticked and stand last.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>The upgrades of a tab: what can be bought now, then the rest in order of level, the first one standing out.</summary>
        private void AddToolUpgradeRows(ShopTab tab)
        {
            var upgrades = tab.Upgrades.Where(u => !u.IsBankSpace).ToList(); // those have a part of their own
            if (upgrades.Count == 0) return;
            bool everything = tab.Kind == ShopTabKind.Everything;
            AddShopRow(tab, "upgrades", everything ? "Upgrades for everything" : $"Upgrades for {ShopNameOf(tab)}", upgrades, part => FillUpgrades(part, tab, upgrades));
        }

        private void FillUpgrades(VisualElement part, ShopTab tab, List<ToolUpgrade> upgrades)
        {
            int level = currentSession.UpgradeLevel(upgrades[0]);
            part.Add(Words((tab.Kind == ShopTabKind.Everything ? $"They ask for your total level, which is {level:N0}" : $"Your {tab.Name} level is {level}") + $" · {BoughtOf(upgrades)}", "upgrade-heading"));
            if (tab.Key == "defence" && currentSession.Tools.PotionLimitMost > 0) part.Add(PotionLimitRow());

            var list = new VisualElement();
            list.AddToClassList("upgrade-list");
            part.Add(list);
            bool nextShown = false;
            foreach (var upgrade in shopShelf.Keep(tab.Key + ".upgrades", ShopOrder.Upgrades(currentSession, upgrades), u => u.Id))
            {
                bool next = !nextShown && !currentSession.Tools.Owns(upgrade.Id);
                nextShown |= next;
                list.Add(UpgradeRow(upgrade, next));
            }
        }

        private VisualElement UpgradeRow(ToolUpgrade upgrade, bool next)
        {
            bool owned = currentSession.Tools.Owns(upgrade.Id);
            int level = currentSession.UpgradeLevel(upgrade);
            bool locked = !owned && level < upgrade.RequiredLevel;
            var missing = currentSession.MissingFor(upgrade);
            var row = new VisualElement();
            row.AddToClassList("upgrade-row");
            row.EnableInClassList("upgrade-row--owned", owned);
            row.EnableInClassList("upgrade-row--next", next);
            row.EnableInClassList("upgrade-row--locked", locked);

            var mark = new VisualElement();
            mark.AddToClassList("upgrade-row__mark");
            // A number alone said nothing: on a computer the picture of the skill stands here, and the level is asked for in words.
            if (!phoneLayout) mark.Add(SkillSign(upgrade));
            else if (owned) mark.Add(Tick());
            else mark.Add(new Label(upgrade.RequiredLevel.ToString("N0")));
            row.Add(mark);
            if (Signs.Of(upgrade, database) is { } sign) row.Add(Signs.Picture(sign, "upgrade-row__sign"));

            var body = new VisualElement();
            body.AddToClassList("upgrade-row__body");
            var name = new Label(upgrade.DisplayName);
            name.AddToClassList("upgrade-row__name");
            body.Add(name);
            if (!phoneLayout && !owned) body.Add(Words(RequiresLevel(upgrade), "upgrade-row__level"));
            var effect = new Label(upgrade.EffectSummary);
            effect.AddToClassList("upgrade-row__effect");
            body.Add(effect);
            if (!owned && upgrade.Materials.Count > 0)
            {
                var needs = new VisualElement();
                needs.AddToClassList("upgrade-row__needs");
                foreach (var cost in upgrade.Materials)
                {
                    long have = currentSession.CountToGive(cost.ItemId);
                    var item = database.FindItem(cost.ItemId);
                    needs.Add(ItemChip.Of(item, $"{item?.DisplayName ?? cost.ItemId}: {have:N0} of {cost.Count:N0}", "shop-offer__need shop-offer__need--" + (have >= cost.Count ? "met" : "missing")));
                    // The next one to buy says where its missing loot is found.
                    if (next && !locked && have < cost.Count && PlaceButton(cost.ItemId) is { } place) needs.Add(place);
                }
                body.Add(needs);
            }
            row.Add(body);

            if (owned)
            {
                var done = new Label("Owned");
                done.AddToClassList("upgrade-row__owned");
                row.Add(done);
                return row;
            }
            var side = new VisualElement();
            side.AddToClassList("upgrade-row__side");
            if (missing.Count > 0) side.Add(PlainPrice(upgrade.GoldCost, GoldShort(upgrade.GoldCost)));
            else
            {
                var button = new Button(() => BuyToolUpgrade(upgrade)) { text = IsBigBuyAsked(upgrade.Id) ? "Click again to buy" : $"Buy for {upgrade.GoldCost:N0} gold" };
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("upgrade-row__buy");
                side.Add(button);
            }
            // One short reason under the price: the level first, then the step before, then the gold.
            string why = missing.Count == 0 || locked && !phoneLayout ? null
                : locked ? $"Needs {upgrade.SkillName} level {upgrade.RequiredLevel:N0}"
                : missing[0].EndsWith(" first", StringComparison.Ordinal) ? missing[0]
                : currentSession.Gold < upgrade.GoldCost ? "Not enough gold yet" : "Materials missing";
            if (why != null)
            {
                var reason = new Label(why);
                reason.AddToClassList("upgrade-row__why");
                side.Add(reason);
            }
            if (missing.Count > 0) side.Add(GoalPinButton(GoalKind.Upgrade, upgrade.Id, 0));
            row.Add(side);
            return row;
        }

        private static string RequiresLevel(ToolUpgrade upgrade) => $"Requires {(upgrade.IsForEverything ? "total" : upgrade.SkillName)} level {upgrade.RequiredLevel:N0}";

        /// <summary>The picture the skill has in the list, and the sign of the total level for what helps every skill.</summary>
        private Image SkillSign(ToolUpgrade upgrade)
        {
            var sign = new Image { image = upgrade.IsForEverything ? null : database.Get(upgrade.SkillId)?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            sign.AddToClassList("upgrade-row__sign");
            sign.EnableInClassList("upgrade-row__sign--total", upgrade.IsForEverything);
            return sign;
        }

        // Two bars make a tick: the pixel font has no such letter.
        private static VisualElement Tick()
        {
            var tick = new VisualElement { pickingMode = PickingMode.Ignore };
            tick.AddToClassList("upgrade-tick");
            return tick;
        }

        // The potion belt raises the health at which potions are drunk; this sets it lower again for those who want to save them.
        private VisualElement PotionLimitRow()
        {
            var tools = currentSession.Tools;
            var row = new VisualElement();
            row.AddToClassList("upgrade-row");
            row.AddToClassList("upgrade-potions");
            var text = new Label($"You drink a potion at {currentSession.Combat.AutoPotionPercent}% health or below");
            text.AddToClassList("upgrade-row__effect");
            row.Add(text);
            void Step(string sign, string tip, int change, bool possible)
            {
                var button = new Button(() => { tools.PotionLimitLess += change; RefreshShopView(); }) { text = sign, tooltip = tip };
                button.AddToClassList("button");
                button.AddToClassList("upgrade-potions__step");
                button.SetEnabled(possible);
                row.Add(button);
            }
            Step("Less", "Drink later and save potions", 2, tools.PotionLimit > 0);
            Step("More", "Drink sooner and stay safer", -2, tools.PotionLimitLess > 0);
            return row;
        }

        private void BuyToolUpgrade(ToolUpgrade upgrade)
        {
            if (upgrade == null || currentSession == null) return;
            if (currentSession.MissingFor(upgrade).Count == 0 && AsksBigBuy(upgrade.Id, upgrade.FullName, upgrade.GoldCost)) return;
            if (currentSession.MissingFor(upgrade).Count == 0 && upgrade.Materials.Where(c => currentSession.IsInUse(c.ItemId)).ToList() is { Count: > 0 } used) AskForInUse(upgrade, used, 0);
            else FinishToolUpgrade(upgrade, false);
        }

        // One question for each kind: the potions in their slot, then the arrows.
        private void AskForInUse(ToolUpgrade upgrade, List<ToolUpgradeCost> used, int asked) =>
            AskToGiveInUse(used[asked].ItemId, used[asked].Count, () =>
            {
                if (asked + 1 < used.Count) AskForInUse(upgrade, used, asked + 1); else FinishToolUpgrade(upgrade, true);
            });

        private void FinishToolUpgrade(ToolUpgrade upgrade, bool alsoInUse)
        {
            bool bought = currentSession.BuyToolUpgrade(upgrade.Id, alsoInUse);
            if (bought && upgrade.IsBankSpace) { RefreshBankRow(); RefreshBankMoreButton(); }
            shopStatus.text = bought && upgrade.IsBankSpace ? $"Bought. Your bank has {inventory.Capacity:N0} slots now."
                : bought ? $"Bought {upgrade.DisplayName}: {upgrade.EffectSummary}." : "Cannot buy that upgrade yet: see what it is missing.";
            RefreshShopView();
        }
    }
}
