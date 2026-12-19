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
    /// <summary>The travelling merchant, the quest journal and the shop.</summary>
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
            if (merchantStatus != null) merchantStatus.text = "Stock changes each visit. Offers are within 5 levels of the relevant skill.";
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
                var detail = new Label(offer.Detail);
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
                string prefix = questViewMode == QuestJournalView.All ? "Every quest is listed here, also the ones still locked. "
                    : questViewMode == QuestJournalView.Completed ? "Quests you have finished and claimed. "
                    : "Your quests now, and the next one to come. ";
                questBoardStatus.text = prefix + journal.LastMessage;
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
                var eyebrow = new Label($"ACT {definition.ActNumber}  /  STEP {definition.Step:00}  /  {definition.Questline.ToUpperInvariant()}");
                eyebrow.AddToClassList("quest-card__eyebrow");
                var title = new Label(definition.Title);
                title.AddToClassList("quest-card__title");
                var description = new Label(definition.Description);
                description.AddToClassList("quest-card__description");
                string progressText = state?.claimed == true ? "QUEST COMPLETE  ·  REWARD CLAIMED"
                    : objectiveComplete ? "OBJECTIVE COMPLETE  ·  REWARD READY TO CLAIM"
                    : state?.accepted == true ? $"IN PROGRESS  ·  {state.progress:N0} / {definition.Goal:N0}"
                    : unlocked ? "NEW QUEST  ·  READY TO ACCEPT" : QuestLockText(definition);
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

                if (state?.claimed != true) body.Add(GoalPinButton(GoalKind.Quest, definition.Id, 0));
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
                        rewardChip.Add(itemName);
                        RegisterItemTooltip(rewardChip, reward.item);
                        rewardStrip.Add(rewardChip);
                    }
                    body.Add(rewardStrip);
                }
                var action = new Button();
                action.AddToClassList("button");
                action.AddToClassList("quest-card__action");
                if (state?.claimed == true)
                {
                    action.text = "Filed";
                    action.SetEnabled(false);
                }
                else if (objectiveComplete)
                {
                    action.text = "Claim rewards";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryClaim(definition.Id);
                }
                else if (state?.accepted != true && unlocked)
                {
                    action.text = "Accept quest";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryAccept(definition.Id);
                }
                else if (state?.accepted == true)
                {
                    action.text = "In progress";
                    action.SetEnabled(false);
                }
                else if (!unlocked)
                {
                    action.text = "Locked";
                    Allow(action, journal.UnlockReason(definition));
                }
                else
                {
                    action.text = "In progress";
                    action.SetEnabled(false);
                }
                card.Add(body);
                card.Add(QuestLevelButton(definition) ?? action); // a quest that only waits for a level takes you to that skill
                questList.Add(card);
            }
            if (questViewMode != QuestJournalView.Completed) DrawLanternOffer();
            RefreshQuestNavigation();
        }

        private static string RewardSummary(QuestJournal journal, QuestDefinition definition)
        {
            long gold = (long)definition.GoldReward + (definition.IsActFinal ? definition.ActGoldReward : 0);
            long xp = (long)definition.XpReward + (definition.IsActFinal ? definition.ActXpReward : 0);
            string xpSkill = definition.IsActFinal && definition.ActXpSkillId != journal.RewardSkill(definition)
                ? $"{journal.RewardSkill(definition)} + {definition.ActXpSkillId}" : journal.RewardSkill(definition);
            string summary = $"REWARDS   {gold:N0} gold  ·  {xp:N0} {xpSkill} XP";
            if (definition.IsActFinal) summary += $"  ·  ACT {definition.ActNumber} CHAPTER BONUS";
            return summary;
        }

        private void RefreshShopView()
        {
            if (shopList == null || shopCategories == null || database == null || currentSession == null) return;
            shopGold.text = currentSession.Gold.ToString("N0");
            var offers = ShopCatalog.GetOffers(database).Where(offer => offer?.Item != null).ToList();
            var categories = offers.Select(offer => offer.Category)
                .Where(category => !string.IsNullOrWhiteSpace(category))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            categories.InsertRange(0, new[] { UpgradesCategory, BankSpaceCategory, OutfitsCategory });
            if (!categories.Contains(shopSelectedCategory, StringComparer.Ordinal))
            {
                shopSelectedCategory = categories.Contains(shopPreferredCategory, StringComparer.Ordinal)
                    ? shopPreferredCategory
                    : categories.FirstOrDefault();
            }

            shopCategories.Clear();
            foreach (var categoryName in categories)
            {
                var categoryButton = new Button(() =>
                {
                    shopSelectedCategory = categoryName;
                    shopPreferredCategory = null;
                    RefreshShopView();
                }) { text = categoryName };
                categoryButton.AddToClassList("shop-category");
                if (string.Equals(categoryName, shopSelectedCategory, StringComparison.Ordinal))
                    categoryButton.AddToClassList("shop-category--selected");
                shopCategories.Add(categoryButton);
            }

            shopList.Clear();
            if (AddGoldShopPage()) return;
            foreach (var offer in offers.Where(offer => string.Equals(offer.Category, shopSelectedCategory, StringComparison.Ordinal)))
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
                var detail = new Label(offer.Detail);
                detail.AddToClassList("shop-offer__detail");
                body.Add(name);
                body.Add(detail);
                row.Add(body);

                bool alreadyOwned = offer.Item.IsEquipment && (inventory.Count(offer.Item.Id) > 0 || equipment.All.Any(e => e.itemId == offer.Item.Id));
                bool canBuy = !alreadyOwned && currentSession.Gold >= currentSession.ShopPrice(offer.GoldCost) && inventory.CanAdd(offer.Item.Id);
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
                        Allow(pack, inventory.CanAdd(offer.Item.Id) ? GoldShort((long)currentSession.ShopPrice(offer.GoldCost) * packCount) : "Your bank is full. Sell something first.");
                        packs.Add(pack);
                    }
                    row.Add(packs);
                }
                else row.Add(button);
                RegisterItemTooltip(row, offer.Item);
                shopList.Add(row);
            }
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
