using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The quest journal and the shop.</summary>
    public partial class MainScreenController
    {
        private void RefreshQuestView()
        {
            if (questList == null || currentSession == null) return;
            if (RefreshBoardTab()) return;
            var journal = currentSession.Quests;
            var actDefinition = journal.Definitions.FirstOrDefault(q => q.ActNumber == journal.CurrentActNumber);
            if (questActBanner != null)
            {
                string actTitle = actDefinition?.ActTitle ?? "The Greenwood Promise";
                questActBanner.text = journal.CurrentActComplete
                    ? $"ACT {journal.CurrentActNumber} CLEARED  /  {actTitle.ToUpperInvariant()}"
                    : $"ACT {journal.CurrentActNumber}  /  {actTitle.ToUpperInvariant()}";
            }

            questActiveButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.Active);
            questAllButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.All);
            questCompletedButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.Completed);

            var quests = questViewMode switch
            {
                QuestJournalView.All => journal.Definitions.ToList(),
                QuestJournalView.Completed => journal.GetCompleted().ToList(),
                _ => ActiveQuests(journal)
            };
            var leftBehind = questViewMode == QuestJournalView.Active ? quests.Where(journal.IsLeftBehind).ToList() : new List<QuestDefinition>();
            if (questCountLabel != null) questCountLabel.text = $"{journal.GetActiveOrAvailable().Count(q => !journal.IsLeftBehind(q))} active";
            if (questBoardStatus != null)
            {
                // What just happened, or else what the tab shows: never both in one line.
                questBoardStatus.text = !string.IsNullOrEmpty(journal.LastMessage) ? journal.LastMessage
                    : questViewMode == QuestJournalView.All ? "Every quest is listed here, also the ones still locked."
                    : questViewMode == QuestJournalView.Completed ? "Quests you have finished and claimed."
                    : journal.IsAllDone ? "" : $"{actDefinition?.ActOpening} The next quest opens when all of these are done.";
            }
            var rows = new List<KeptRows.Row>();
            if (quests.Count == 0)
            {
                string emptyText = questViewMode == QuestJournalView.Active
                    ? journal.IsAllDone ? "You have finished every quest." : "No quest is ready."
                    : questViewMode == QuestJournalView.Completed
                        ? "None yet. A quest moves here once you claim its rewards."
                        : "The quest archive is empty.";
                rows.Add(new KeptRows.Row("empty", emptyText, () => (Words(emptyText, "quest-empty"), null)));
            }
            foreach (var definition in quests)
            {
                if (leftBehind.Count > 0 && definition == leftBehind[0])
                {
                    rows.Add(new KeptRows.Row("earlier", showLeftBehind.ToString(), LeftBehindHeader));
                    if (!showLeftBehind) break;
                }
                rows.Add(QuestRow(definition));
            }
            if (questViewMode != QuestJournalView.Completed && currentSession.CanBuyLantern)
                rows.Add(new KeptRows.Row("lantern", (currentSession.Gold >= GameSession.LanternPrice).ToString(), () => (LanternOffer(), null)));
            questCards.Show(questList, rows);
            RefreshQuestNavigation();
        }

        private string RewardSummary(QuestJournal journal, QuestDefinition definition)
        {
            long gold = (long)definition.GoldReward + (definition.IsActFinal ? definition.ActGoldReward : 0);
            long xp = (long)definition.XpReward + (definition.IsActFinal ? definition.ActXpReward : 0);
            string Name(string id) => database.Get(id)?.DisplayName ?? id;
            string xpSkill = definition.IsActFinal && definition.ActXpSkillId != journal.RewardSkill(definition)
                ? $"{Name(journal.RewardSkill(definition))} + {Name(definition.ActXpSkillId)}" : Name(journal.RewardSkill(definition));
            string summary = $"REWARD   {gold:N0} gold  ·  {xp:N0} {xpSkill} XP";
            if (definition.IsActFinal) summary += $"  ·  with the bonus for finishing act {definition.ActNumber}";
            return summary;
        }

        private void RefreshShopView()
        {
            if (shopList == null || shopCategories == null || database == null || currentSession == null) return;
            var tabs = ShopTabs.All(database);
            if (tabs.Count == 0) return;
            if (!tabs.Any(tab => tab.Key == shopSelectedCategory)) shopSelectedCategory = tabs[0].Key;
            DrawShopTabs(tabs);

            shopList.Clear();
            if (AddGoldShopPage()) return;
            // How the potions do in the last dungeon may have to be tried out first: the shelf is there at once, the advice a moment later.
            if (!IsKnownOr("shop", () => currentSession.KnowsPotionToBuy(SelectedShopTab.Potions), RefreshOpenShop))
            {
                foreach (var offer in ShopOrder.Offers(currentSession, database, SelectedShopTab.Potions)) shopList.Add(OfferRow(offer));
                shopList.Insert(Math.Min(1, shopList.childCount), TryingOutRow());
                return;
            }
            var best = currentSession.PotionToBuy(SelectedShopTab.Potions);
            var potions = shopShelf.Keep("potions", ShopOrder.Offers(currentSession, database, SelectedShopTab.Potions).OrderByDescending(o => o == best), o => o.Item.Id);
            for (int i = 0; i < potions.Count; i++)
            {
                shopList.Add(OfferRow(potions[i]));
                if (i == 0 && PotionHoursRow(potions[i]) is { } hours) shopList.Add(hours);
            }
        }

        private void RefreshOpenShop() { if (shopView?.style.display == DisplayStyle.Flex) RefreshShopView(); }

        private VisualElement TryingOutRow()
        {
            var row = Div("potion-hours");
            row.Add(Words($"{currentSession.Combat.LastFightName}: trying out how safe you are there…", "potion-hours__text"));
            return row;
        }

        /// <summary>Under the first potion: as many as the last fight takes in 10 hours, for no more than the gold there is.</summary>
        private VisualElement PotionHoursRow(ShopOffer offer)
        {
            var combat = currentSession.Combat;
            if (combat.LastFightName is not { } fight) return null;
            if (!IsKnownOr("shop", () => combat.KnowsLastFight(offer.Item), RefreshOpenShop)) return TryingOutRow();
            var buy = currentSession.PotionsMissing(offer);
            var row = Div("potion-hours");
            string hours = $"{GameSession.PotionHours:0} hours", name = offer.Item.DisplayName;
            if (combat.CanBeCrushedInLastFight)
            {
                row.Add(Words($"{fight}: one blow can take all your health there. Your armor is far too weak, and better potions do not help.", "potion-hours__text"));
                return row;
            }
            bool full = !inventory.CanAdd(offer.Item.Id);
            bool weak = buy.Needed > 0 && !combat.SuitsLastFight(offer.Item); // no pack of these is enough
            row.Add(Words(weak ? $"{fight}: {CombatManager.TooWeakText(offer.Item, "there")}"
                : buy.Needed == 0 ? $"{fight}: you need no potions there, by the forecast."
                : buy.IsAll && buy.Packs == 0 ? $"{fight}: your {buy.Held:N0} are enough for {hours}, by the forecast."
                : $"{fight}: {hours} take about {buy.Needed:N0} of them, by the forecast. You have {buy.Held:N0}.", "potion-hours__text"));
            if (weak || buy.Needed == 0 || (buy.IsAll && buy.Packs == 0)) return row;
            var button = new Button(() =>
            {
                long before = inventory.Count(offer.Item.Id);
                shopStatus.text = !currentSession.BuyPotionsForHours(offer, buy.Packs, out var inSlot) ? "Cannot buy that: check your gold and bank space."
                    : $"Bought {inventory.Count(offer.Item.Id) - before:N0} × {name}." + (inSlot != null ? " They are in your potion slot now." : "");
                RefreshShopView();
            }) { name = "potion-hours", text = buy.Packs == 0 ? $"Enough for {hours}" : buy.IsAll ? $"Enough for {hours}: {buy.Count:N0} for {buy.Gold:N0} gold" : $"As many as you can pay: {buy.Count:N0} for {buy.Gold:N0} gold" };
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("potion-hours__button");
            Allow(button, full ? "Your bank is full. Sell something first." : buy.Packs == 0 ? GoldShort(currentSession.ShopPrice(offer.GoldCost)) : null);
            row.Add(button);
            return row;
        }

        private static readonly int[] PackChoices = { 1, 5, 20 };

        private void BuyShopOffer(ShopOffer offer, int packs = 1)
        {
            if (offer == null || currentSession == null) return;
            bool bought = currentSession.BuyShopOffer(offer.Item.Id, packs, database);
            shopStatus.text = bought ? $"Bought {offer.UnitsPerPurchase * packs} × {offer.Item.DisplayName}." : "Cannot buy that offer: check your gold and bank space.";
            RefreshShopView();
        }

        // Quest progress moves on every action and kill: the board is redrawn once, next frame.
        private void OnQuestJournalChanged() => questsDirty = true;
    }
}
