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
    /// <summary>The traveling merchant, the quest journal and the shop.</summary>
    public partial class MainScreenController
    {
        private void SummonMerchant()
        {
            if (currentSession?.Merchant == null) return;
            currentSession.Merchant.ForceAppear();
            // ForceAppear can happen while the merchant is already in town. In that case the
            // presence transition won't fire again, so explicitly refresh the test notification.
            ShowMerchantToast();
            RefreshMerchantView();
        }

        private void ShowMerchantToast()
        {
            if (merchantToast == null) return;
            merchantToastTimer = 12f;
            notifications.AddEvent("The traveling merchant has arrived", DateTime.Now);
            SetDisplay(merchantToast, true);
            // In the free part of the header. With large buttons there is none: then at the bottom right, under the item pop-ups.
            bool low = uiRoot?.Q("header")?.ClassListContains("header--compact") == true;
            merchantToast.EnableInClassList("merchant-toast--low", low);
            itemToastStack?.EnableInClassList("item-toast-stack--lifted", low);
        }

        private void HideMerchantToast()
        {
            SetDisplay(merchantToast, false);
            itemToastStack?.RemoveFromClassList("item-toast-stack--lifted");
        }

        private void OnMerchantChanged()
        {
            bool present = currentSession?.Merchant.IsPresent == true;
            if (present && !wasMerchantPresent)
                ShowMerchantToast();
            wasMerchantPresent = present;
            RefreshMerchantView();
        }

        private void RefreshMerchantView()
        {
            var merchant = currentSession?.Merchant;
            bool present = merchant?.IsPresent == true;
            bool shopOpen = shopView != null && shopView.style.display == DisplayStyle.Flex;
            if (shopMerchantButton != null) SetDisplay(shopMerchantButton, present && shopOpen);
            if (!present)
            {
                SetDisplay(merchantModal, false);
                merchantGoods?.Clear();
                if (merchantStatus != null) merchantStatus.text = "The peddler has moved on. Keep an ear out for the next visit.";
                return;
            }

            if (merchantGold != null) merchantGold.text = currentSession.Gold.ToString("N0");
            RefreshMerchantCountdown();
            if (merchantStatus != null) merchantStatus.text = "Stock changes each visit. Now and then there is a rare piece among it, and very seldom a legendary one.";
            if (merchantGoods == null) return;
            merchantGoods.Clear();
            foreach (var offer in merchant.Offers)
            {
                if (offer?.Item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("merchant-offer");
                var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("merchant-offer__icon");
                var body = new VisualElement();
                body.AddToClassList("merchant-offer__body");
                var name = new Label(offer.Item.DisplayName);
                name.AddToClassList("merchant-offer__name");
                var rarity = new Label(offer.Rarity);
                rarity.AddToClassList("merchant-offer__rarity");
                GearLook.Mark(row, offer.Item);
                var detail = new Label(offer.Item.GearRarity != GearRarity.None ? $"{offer.Detail} · {GearLook.Effects(offer.Item)}" : offer.Detail);
                detail.AddToClassList("merchant-offer__detail");
                var stock = new Label(offer.StockRemaining > 0 ? $"IN STOCK · {offer.StockRemaining} REMAINING" : "SOLD OUT");
                stock.AddToClassList("merchant-offer__stock");
                body.Add(name);
                body.Add(rarity);
                body.Add(detail);
                body.Add(stock);
                bool owned = offer.Item.IsEquipment && (inventory.Count(offer.Item.Id) > 0 || equipment.All.Any(entry => entry.itemId == offer.Item.Id));
                bool bankCanAdd = inventory.CanAdd(offer.Item.Id);
                bool canBuy = offer.StockRemaining > 0 && !owned && currentSession.Gold >= offer.GoldCost && bankCanAdd;
                var buy = new Button(() => BuyMerchantOffer(offer.Item.Id))
                {
                    text = offer.StockRemaining <= 0 ? "Sold out" : owned ? "Owned" : !bankCanAdd ? "Bank full" : $"Buy · {offer.GoldCost:N0} gold"
                };
                buy.AddToClassList("button");
                buy.AddToClassList("button--primary");
                buy.AddToClassList("merchant-offer__buy");
                Allow(buy, canBuy ? null : offer.StockRemaining <= 0 ? "The merchant has none left." : owned ? "You already have this." : !bankCanAdd ? "Your bank is full. Sell something first." : GoldShort(offer.GoldCost));
                row.Add(icon);
                row.Add(body);
                row.Add(buy);
                RegisterItemTooltip(row, offer.Item);
                merchantGoods.Add(row);
            }
        }

        private void RefreshMerchantCountdown()
        {
            if (merchantCountdown == null || currentSession?.Merchant == null) return;
            int seconds = Mathf.CeilToInt(currentSession.Merchant.SecondsRemaining);
            merchantCountdown.text = $"DEPARTS IN {seconds / 60:00}:{seconds % 60:00}";
        }

        private void BuyMerchantOffer(string itemId)
        {
            if (currentSession == null) return;
            bool bought = currentSession.Merchant.TryPurchase(itemId, currentSession);
            if (!bought && merchantStatus != null) merchantStatus.text = "Purchase failed · check your gold, bank space and remaining stock.";
            else if (bought && merchantStatus != null) merchantStatus.text = "A fine choice. Your goods have been sent to the bank.";
        }

        private void RefreshQuestView()
        {
            if (questList == null || currentSession == null) return;
            if (RefreshBoardTab()) return;
            questList.Clear();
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

            IEnumerable<QuestDefinition> visible = questViewMode switch
            {
                QuestJournalView.All => journal.Definitions,
                QuestJournalView.Completed => journal.GetCompleted(),
                _ => journal.GetActiveOrAvailable()
            };
            var quests = visible.ToList();
            // The Active tab also shows the next sealed contract, so a player always sees what to work toward.
            if (questViewMode == QuestJournalView.Active && journal.GetNextLocked() is { } nextLocked) quests.Add(nextLocked);
            if (questCountLabel != null) questCountLabel.text = $"{journal.ActiveCount} active";
            if (questBoardStatus != null)
            {
                // What just happened, or else what the tab shows: never both in one line.
                questBoardStatus.text = !string.IsNullOrEmpty(journal.LastMessage) ? journal.LastMessage
                    : questViewMode == QuestJournalView.All ? "Every quest is listed here, also the ones still locked."
                    : questViewMode == QuestJournalView.Completed ? "Quests you have finished and claimed."
                    : "Your quest now, and the one after it.";
            }
            if (quests.Count == 0)
            {
                string emptyText = questViewMode == QuestJournalView.Active
                    ? "No quest is ready. Finish the one before it, or reach the level it needs."
                    : questViewMode == QuestJournalView.Completed
                        ? "None yet. A quest moves here once you claim its rewards."
                        : "The quest archive is empty.";
                var empty = new Label(emptyText);
                empty.AddToClassList("quest-empty");
                questList.Add(empty);
            }

            foreach (var definition in quests)
            {
                var state = journal.GetProgress(definition.Id);
                bool objectiveComplete = state?.accepted == true && state.progress >= definition.Goal;
                bool questComplete = objectiveComplete || state?.claimed == true;
                bool unlocked = journal.IsUnlocked(definition);
                var card = new VisualElement();
                card.AddToClassList("quest-card");
                if (definition.IsActFinal) card.AddToClassList("quest-card--finale");
                if (!unlocked && !questComplete && state?.accepted != true) card.AddToClassList("quest-card--locked");
                if (questComplete) card.AddToClassList("quest-card--complete");
                var body = new VisualElement();
                body.AddToClassList("quest-card__body");
                var eyebrow = new Label($"ACT {definition.ActNumber}  ·  QUEST {definition.Step}"); // the act's name stands above the list
                eyebrow.AddToClassList("quest-card__eyebrow");
                var title = new Label(definition.Title);
                title.AddToClassList("quest-card__title");
                var description = new Label(definition.Description);
                description.AddToClassList("quest-card__description");
                // Where the work for a running quest is, in words here and as the button beside it.
                var where = state?.accepted == true && !questComplete ? NextSteps.Goal(currentSession, database, definition) : null;
                string progressText = state?.claimed == true ? "Done. You have the reward."
                    : objectiveComplete ? "Done! Claim your reward."
                    : state?.accepted == true ? $"{state.progress:N0} of {definition.Goal:N0} done" + (where != null ? $"  ·  {where.Value.text}" : "")
                    : unlocked ? "New quest. What you do after accepting it counts." : QuestLockText(definition);
                var progressLabel = new Label(progressText);
                progressLabel.AddToClassList("quest-card__progress");
                if (questComplete) progressLabel.AddToClassList("quest-card__progress--complete");
                body.Add(title);
                body.Insert(0, eyebrow);
                body.Add(description);
                body.Add(progressLabel);
                if (state?.accepted == true)
                {
                    var bar = new VisualElement();
                    bar.AddToClassList("quest-card__bar");
                    var fill = new VisualElement();
                    fill.AddToClassList("quest-card__bar-fill");
                    float progressPercent = questComplete ? 100f : Mathf.Clamp(100f * state.progress / definition.Goal, 0f, 100f);
                    fill.style.width = Length.Percent(progressPercent);
                    bar.Add(fill);
                    body.Add(bar);
                }

                if (state?.accepted == true && !questComplete) body.Add(GoalPinButton(GoalKind.Quest, definition.Id, 0));
                var rewardSummary = new Label(RewardSummary(journal, definition));
                rewardSummary.AddToClassList("quest-card__rewards");
                body.Add(rewardSummary);
                var rewardItems = journal.GetResolvedRewards(definition);
                if (rewardItems.Count > 0)
                {
                    var rewardStrip = new VisualElement();
                    rewardStrip.AddToClassList("quest-reward-strip");
                    foreach (var reward in rewardItems)
                    {
                        var rewardChip = new VisualElement();
                        rewardChip.AddToClassList("quest-reward-chip");
                        if (reward.item.Icon != null)
                        {
                            var icon = new Image { image = reward.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            icon.AddToClassList("quest-reward-chip__icon");
                            rewardChip.Add(icon);
                        }
                        var itemName = new Label($"{reward.quantity:N0} × {reward.item.DisplayName}");
                        itemName.AddToClassList("quest-reward-chip__name");
                        GearLook.MarkName(itemName, reward.item);
                        rewardChip.Add(itemName);
                        RegisterItemTooltip(rewardChip, reward.item);
                        MakeItemLink(rewardChip, reward.item);
                        rewardStrip.Add(rewardChip);
                    }
                    body.Add(rewardStrip);
                }
                var action = new Button();
                action.AddToClassList("button");
                action.AddToClassList("quest-card__action");
                if (state?.claimed == true)
                {
                    action = null; // nothing left to do with it
                }
                else if (objectiveComplete)
                {
                    action.text = "Claim reward";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryClaim(definition.Id);
                }
                else if (state?.accepted != true && unlocked)
                {
                    action.text = "Accept quest";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryAccept(definition.Id);
                }
                else if (where is { } goal)
                {
                    action.text = "Go there";
                    action.AddToClassList("button--primary");
                    action.tooltip = goal.text;
                    action.clicked += () => OpenFound(goal.link);
                }
                else action = null; // a locked card says why in its own line
                card.Add(body);
                if ((QuestLevelButton(definition) ?? action) is { } side) card.Add(side); // a quest that only waits for a level takes you to that skill
                questList.Add(card);
            }
            if (questViewMode != QuestJournalView.Completed) DrawLanternOffer();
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
            foreach (var offer in InOrder(SelectedShopTab.Potions)) shopList.Add(OfferRow(offer));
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
