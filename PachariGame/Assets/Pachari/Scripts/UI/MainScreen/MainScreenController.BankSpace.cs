using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Bank space in the shop: the four steps on each skill's tab, the page with all skills side by side, and the button in the
    /// bank that opens it.
    /// </summary>
    public partial class MainScreenController
    {
        private Button bankMoreButton;

        // ---- On a skill's tab ----

        private void AddBankSpacePart(ShopTab tab)
        {
            var steps = tab.Upgrades.Where(u => u.IsBankSpace).ToList();
            if (steps.Count == 0) return;
            AddShopRow(tab, "space", "Bank space", steps, part => FillBankSpace(part, steps));
        }

        private void FillBankSpace(VisualElement part, List<ToolUpgrade> steps)
        {
            part.Add(Words($"Your bank has {inventory.Capacity:N0} of {BankSpace.MostSlots:N0} slots now. The other gathering and crafting skills sell more, too.", "upgrade-heading"));
            var row = Div("space-cards");
            row.Add(Signs.Picture(Signs.Of("up_bank"), "space-cards__sign"));
            foreach (var step in steps)
            {
                var card = Div("space-card");
                card.EnableInClassList("space-card--owned", currentSession.Tools.Owns(step.Id));
                card.Add(Words(step.DisplayName, "space-card__name"));
                card.Add(Words(currentSession.Tools.Owns(step.Id) || IsSpaceOpen(step) ? step.EffectSummary : $"{step.EffectSummary} · {step.GoldCost:N0} gold", "space-card__effect"));
                card.Add(SpaceState(step, true));
                row.Add(card);
            }
            part.Add(row);
        }

        // Only gold can still be missing for it. Then its price stands where the button would be.
        private bool IsSpaceOpen(ToolUpgrade step) => currentSession.UpgradeLevel(step) >= step.RequiredLevel && (step.PreviousId == null || currentSession.Tools.Owns(step.PreviousId));

        /// <summary>What can be done with a step now: a tick, a buy button, its price, or the one thing that is missing.</summary>
        private VisualElement SpaceState(ToolUpgrade step, bool onTab)
        {
            var holder = Div("space-state");
            if (currentSession.Tools.Owns(step.Id))
            {
                holder.Add(Tick());
                holder.Add(Words("Owned", "space-state__owned"));
                return holder;
            }
            if (IsSpaceOpen(step) && GoldShort(step.GoldCost) is { } why) holder.Add(PlainPrice(step.GoldCost, why));
            else if (IsSpaceOpen(step))
            {
                var button = new Button(() => BuyToolUpgrade(step)) { text = $"Buy for {step.GoldCost:N0} gold" };
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("space-state__buy");
                button.tooltip = $"{step.EffectSummary} for {step.GoldCost:N0} gold";
                holder.Add(button);
            }
            else
            {
                string skill = onTab ? (phoneLayout ? "" : "Requires ") + step.SkillName + " level" : phoneLayout ? "Needs level" : "Requires level", before = onTab ? ToolUpgrades.Find(database, step.PreviousId)?.DisplayName : ToolUpgrade.Roman(step.Rank - 1);
                holder.Add(Words(currentSession.UpgradeLevel(step) < step.RequiredLevel ? $"{skill} {step.RequiredLevel}" : $"Buy {before} first", "space-state__why"));
            }
            if (onTab && currentSession.MissingFor(step).Count > 0) holder.Add(GoalPinButton(GoalKind.Upgrade, step.Id, 0));
            return holder;
        }

        // ---- The page with every skill ----

        private void AddBankSpaceRows()
        {
            var steps = ToolUpgrades.All(database).Where(u => u.IsBankSpace).ToList();
            int used = inventory.UsedSlots, slots = inventory.Capacity;
            var top = Div("space-top");
            var line = Div("space-top__line");
            line.Add(Signs.Picture(Signs.Of("up_bank"), "space-top__sign"));
            line.Add(Words($"{used:N0} of {slots:N0} slots in use", "space-top__now"));
            line.Add(Words(slots >= BankSpace.MostSlots ? "Your bank is as big as it gets." : $"Your bank can grow to {BankSpace.MostSlots:N0} slots", "space-top__most"));
            var bar = Div("space-bar");
            var fill = Div("space-bar__fill");
            fill.EnableInClassList("space-bar__fill--full", BankSpace.IsNearlyFull(inventory));
            fill.style.width = Length.Percent(Mathf.Clamp01(used / (float)slots) * 100f);
            bar.Add(fill);
            line.Insert(2, bar);
            top.Add(line);
            shopList.Add(top);

            // One column per step: its level and price stand on top once, so the rows only say what can be done.
            var table = Div("space-table");
            var head = Div("space-row", "space-row--head");
            head.Add(Words("SKILL", "space-row__skill", "space-row__heading"));
            foreach (var step in steps.GroupBy(s => s.Rank).OrderBy(g => g.Key).Select(g => g.First()))
            {
                var cell = Div("space-row__cell", "space-row__cell--head");
                cell.Add(Words(step.DisplayName, "space-row__heading"));
                cell.Add(Words($"+{BankSpace.SlotsPerStep} slots · level {step.RequiredLevel} · {step.GoldCost:N0} gold", "space-row__price"));
                head.Add(cell);
            }
            table.Add(head);
            foreach (var group in shopShelf.Keep("bankspace", steps.GroupBy(s => s.SkillId).OrderBy(g => g.Min(step => ShopOrder.RankOf(currentSession, step))), g => g.Key)) // what can be bought now on top
            {
                var skill = database.Get(group.Key);
                var row = Div("space-row");
                var who = Div("space-row__skill");
                if (skill?.Icon != null)
                {
                    var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("space-row__icon");
                    who.Add(icon);
                }
                who.Add(Words(skill?.DisplayName ?? group.Key, "space-row__name"));
                who.Add(Words($"Level {playerSkills.GetLevel(group.Key)}", "space-row__level"));
                row.Add(who);
                foreach (var step in group.OrderBy(s => s.Rank))
                {
                    var cell = Div("space-row__cell");
                    cell.Add(SpaceState(step, false));
                    row.Add(cell);
                }
                table.Add(row);
            }
            shopList.Add(table);
        }

        // ---- In the bank ----

        private void SetUpBankSpace(VisualElement root)
        {
            var stats = root.Q("bank-slots")?.parent;
            if (stats == null) return;
            bankMoreButton = new Button(() => OpenShopAt(new SearchEntry { Extra = BankSpaceCategory, Name = "" })) { name = "bank-more", text = "Get more slots" };
            bankMoreButton.AddToClassList("button");
            bankMoreButton.AddToClassList("bank__more");
            stats.Insert(0, bankMoreButton);
            // What waits outside a full bank changes without a change in the bank, so it is looked at now and then.
            if (root.Q("bank-view")?.Q(className: "bank__tools") is not { } tools) return;
            var waits = Words("", "bank__waiting", "waiting-goods");
            waits.name = "bank-waiting";
            SetDisplay(waits, false);
            tools.parent.Insert(tools.parent.IndexOf(tools) + 1, waits);
            waits.schedule.Execute(() =>
            {
                string text = WaitingGoods.Text(currentSession, database);
                if (waits.text != text) waits.text = text;
                SetDisplay(waits, text.Length > 0);
            }).Every(500);
        }

        private void RefreshBankMoreButton()
        {
            if (bankMoreButton == null || currentSession == null) return;
            SetDisplay(bankMoreButton, inventory.Capacity < BankSpace.MostSlots);
            bankMoreButton.tooltip = $"Your bank can grow to {BankSpace.MostSlots:N0} slots. The Shop sells them, skill by skill.";
            bankMoreButton.EnableInClassList("button--primary", BankSpace.IsNearlyFull(inventory)); // gold once it is needed
        }
    }
}
