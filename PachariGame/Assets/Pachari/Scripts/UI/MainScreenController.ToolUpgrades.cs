using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The shop's Upgrades tab: permanent tool upgrades for the gathering and crafting skills.</summary>
    public partial class MainScreenController
    {
        private const string UpgradesCategory = "Upgrades";

        // One row per skill: the next rank to buy, or a finished row when all four are bought.
        private void AddToolUpgradeRows()
        {
            var skills = database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat).ToList();
            // The skill you have open comes first, as in the rest of the shop.
            skills.Sort((a, b) => string.Equals(a.DisplayName, shopPreferredCategory, StringComparison.Ordinal) ? -1
                : string.Equals(b.DisplayName, shopPreferredCategory, StringComparison.Ordinal) ? 1 : 0);
            foreach (var skill in skills)
            {
                var upgrade = currentSession.Tools.NextFor(database, skill.Id);
                if (upgrade == null) { shopList.Add(ToolUpgradeRow(skill, null)); continue; }
                shopList.Add(ToolUpgradeRow(skill, upgrade));
            }
        }

        private VisualElement ToolUpgradeRow(SkillDefinition skill, ToolUpgrade upgrade)
        {
            var row = new VisualElement();
            row.AddToClassList("shop-offer");
            // Each skill shows its own icon; the hammer is only the fallback for a skill with none.
            if (skill.Icon != null)
            {
                var skillIcon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                skillIcon.AddToClassList("shop-offer__icon");
                row.Add(skillIcon);
            }
            else
            {
                var icon = new Label("⚒");
                icon.AddToClassList("shop-offer__placeholder");
                row.Add(icon);
            }
            var body = new VisualElement();
            body.AddToClassList("shop-offer__body");
            row.Add(body);
            var name = new Label(upgrade?.DisplayName ?? ToolUpgrade.NameOf(skill.DisplayName, ToolUpgrades.Ranks));
            name.AddToClassList("shop-offer__name");
            body.Add(name);
            var category = new Label(upgrade == null ? $"{skill.DisplayName} · all four ranks bought"
                : $"{skill.DisplayName} · rank {upgrade.Rank} of {ToolUpgrades.Ranks} · bought ranks give a permanent bonus");
            category.AddToClassList("shop-offer__category");
            body.Add(category);
            var button = new Button();
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("shop-offer__button");
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.maxWidth = 280;
            row.Add(button);
            if (upgrade == null)
            {
                var done = new Label($"{ToolUpgrades.XpPerRank * ToolUpgrades.Ranks}% XP · {ToolUpgrades.SpeedPerRank * ToolUpgrades.Ranks}% action speed · {ToolUpgrades.YieldPerRank * ToolUpgrades.Ranks}% yield in total");
                done.AddToClassList("shop-offer__detail");
                body.Add(done);
                button.text = "Owned";
                button.SetEnabled(false);
                return row;
            }

            // What it gives, then what it needs next to what the player has.
            var gives = new Label($"Gives {upgrade.EffectSummary}");
            gives.AddToClassList("shop-offer__detail");
            body.Add(gives);
            int level = currentSession.Skills.GetLevel(skill.Id);
            var needsLine = new Label("Needs:");
            needsLine.AddToClassList("shop-offer__detail");
            body.Add(needsLine);
            // One line per need; the ones you do not have yet are coloured so the gap is clear.
            void Need(string text, bool met)
            {
                var line = new Label((met ? "Have: " : "Missing: ") + text);
                line.AddToClassList("shop-offer__need");
                line.AddToClassList(met ? "shop-offer__need--met" : "shop-offer__need--missing");
                body.Add(line);
            }
            body.Add(GoalPinButton(GoalKind.Upgrade, upgrade.Id, 0));
            Need($"{skill.DisplayName} level {upgrade.RequiredLevel} (you are {level})", level >= upgrade.RequiredLevel);
            Need($"{upgrade.GoldCost:N0} gold (you have {currentSession.Gold:N0})", currentSession.Gold >= upgrade.GoldCost);
            foreach (var cost in upgrade.Materials)
            {
                long have = inventory.Count(cost.ItemId);
                Need($"{database.FindItem(cost.ItemId)?.DisplayName ?? cost.ItemId}: {have:N0} of {cost.Count:N0}", have >= cost.Count);
            }

            var missing = currentSession.Tools.WhatIsMissing(upgrade, level, currentSession.Gold, inventory, database);
            button.text = missing.Count == 0 ? $"Buy · {upgrade.GoldCost:N0} gold" : "Can't buy yet";
            button.SetEnabled(missing.Count == 0);
            button.clicked += () => BuyToolUpgrade(upgrade);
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
