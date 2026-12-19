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
    /// The shop's Upgrades tab: a strip with every skill, and the chosen skill's upgrades in order of level. Bought ones
    /// are ticked, the next one stands out, and the later ones show the level they ask for.
    /// </summary>
    public partial class MainScreenController
    {
        private const string UpgradesCategory = "Upgrades";
        private string upgradeSkillId;

        private void AddToolUpgradeRows()
        {
            var groups = database.Skills.Where(s => s != null && ToolUpgrades.ForSkill(database, s.Id).Count > 0).Select(s => s.Id).ToList();
            groups.Add(SkillUpgradeCatalog.Everything);
            if (!groups.Contains(upgradeSkillId)) upgradeSkillId = groups[0];
            AddGoldUses();

            var strip = new VisualElement();
            strip.AddToClassList("upgrade-strip");
            foreach (string id in groups) strip.Add(UpgradeGroupButton(id));
            shopList.Add(strip);

            var upgrades = ToolUpgrades.ForSkill(database, upgradeSkillId);
            bool everything = upgradeSkillId == SkillUpgradeCatalog.Everything;
            int level = currentSession.UpgradeLevel(upgrades[0]);
            var heading = new Label(everything ? $"Everything  ·  your total level is {level:N0}"
                : $"{database.Get(upgradeSkillId).DisplayName}  ·  level {level}");
            heading.AddToClassList("upgrade-heading");
            shopList.Add(heading);
            if (upgradeSkillId == "defence" && currentSession.Tools.PotionLimitMost > 0) shopList.Add(PotionLimitRow());

            var list = new VisualElement();
            list.AddToClassList("upgrade-list");
            shopList.Add(list);
            bool nextShown = false;
            foreach (var upgrade in upgrades)
            {
                bool next = !nextShown && !currentSession.Tools.Owns(upgrade.Id);
                nextShown |= next;
                list.Add(UpgradeRow(upgrade, next));
            }
        }

        private Button UpgradeGroupButton(string id)
        {
            var upgrades = ToolUpgrades.ForSkill(database, id);
            var skill = database.Get(id);
            string name = skill != null ? skill.DisplayName : "Everything";
            int bought = upgrades.Count(u => currentSession.Tools.Owns(u.Id));
            bool canBuy = upgrades.Any(u => currentSession.MissingFor(u).Count == 0);
            var button = new Button(() => { upgradeSkillId = id; RefreshShopView(); }) { tooltip = canBuy ? $"{name}: you can buy something here" : name };
            button.AddToClassList("upgrade-group");
            button.EnableInClassList("upgrade-group--selected", id == upgradeSkillId);
            button.EnableInClassList("upgrade-group--ready", canBuy);
            if ((skill != null ? skill.Icon : shopIcon) is { } picture)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("upgrade-group__icon");
                button.Add(icon);
            }
            var label = new Label(name) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("upgrade-group__name");
            button.Add(label);
            var count = new Label($"{bought} / {upgrades.Count}") { pickingMode = PickingMode.Ignore };
            count.AddToClassList("upgrade-group__count");
            button.Add(count);
            return button;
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
            if (owned) mark.Add(Tick());
            else mark.Add(new Label(upgrade.RequiredLevel.ToString("N0")));
            row.Add(mark);

            var body = new VisualElement();
            body.AddToClassList("upgrade-row__body");
            var name = new Label(upgrade.DisplayName);
            name.AddToClassList("upgrade-row__name");
            body.Add(name);
            var effect = new Label(upgrade.EffectSummary);
            effect.AddToClassList("upgrade-row__effect");
            body.Add(effect);
            if (!owned && upgrade.Materials.Count > 0)
            {
                var needs = new VisualElement();
                needs.AddToClassList("upgrade-row__needs");
                foreach (var cost in upgrade.Materials)
                {
                    long have = inventory.Count(cost.ItemId);
                    var line = new Label($"{database.FindItem(cost.ItemId)?.DisplayName ?? cost.ItemId}: {have:N0} of {cost.Count:N0}");
                    line.AddToClassList("shop-offer__need");
                    line.AddToClassList(have >= cost.Count ? "shop-offer__need--met" : "shop-offer__need--missing");
                    needs.Add(line);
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
            var button = new Button(() => BuyToolUpgrade(upgrade)) { text = $"{upgrade.GoldCost:N0} gold" };
            button.AddToClassList("button");
            if (next) button.AddToClassList("button--primary");
            button.AddToClassList("upgrade-row__buy");
            button.SetEnabled(missing.Count == 0);
            if (missing.Count == 0) button.text = "Buy · " + button.text;
            var side = new VisualElement();
            side.AddToClassList("upgrade-row__side");
            side.Add(button);
            // One short reason under the price: the level first, then the step before, then the gold.
            string why = missing.Count == 0 ? null
                : locked ? $"Needs {upgrade.SkillName.ToLowerInvariant()} level {upgrade.RequiredLevel:N0}"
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
            var text = new Label($"Potions are drunk at {currentSession.Combat.AutoPotionPercent}% health or below");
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
            bool bought = currentSession.BuyToolUpgrade(upgrade.Id);
            shopStatus.text = bought ? $"Bought {upgrade.DisplayName}: {upgrade.EffectSummary}." : "Cannot buy that upgrade yet: see what it is missing.";
            RefreshShopView();
        }
    }
}
