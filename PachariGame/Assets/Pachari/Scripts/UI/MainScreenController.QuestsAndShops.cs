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
                    : journal.IsAllDone ? "" : "What you can do now. The next quest opens when all of these are done.";
            }
            if (quests.Count == 0)
            {
                string emptyText = questViewMode == QuestJournalView.Active
                    ? journal.IsAllDone ? "You have finished every quest." : "No quest is ready."
                    : questViewMode == QuestJournalView.Completed
                        ? "None yet. A quest moves here once you claim its rewards."
                        : "The quest archive is empty.";
                var empty = new Label(emptyText);
                empty.AddToClassList("quest-empty");
                questList.Add(empty);
            }

            foreach (var definition in quests)
            {
                if (leftBehind.Count > 0 && journal.IsLeftBehind(definition))
                {
                    questList.Add(LeftBehindHeader(journal, leftBehind));
                    leftBehind.Clear();
                    if (!showLeftBehind) break;
                }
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
                var eyebrow = new Label($"ACT {definition.ActNumber}  ·  QUEST {definition.Step}" + (!journal.IsLeftBehind(definition) ? "" : definition.ActNumber < journal.CurrentActNumber ? "  ·  FROM AN EARLIER ACT" : "  ·  FROM EARLIER")); // the act's name stands above the list
                eyebrow.AddToClassList("quest-card__eyebrow");
                var title = new Label(definition.Title);
                title.AddToClassList("quest-card__title");
                var description = new Label(definition.Description);
                description.AddToClassList("quest-card__description");
                // Where the work for a running quest is, in words here and as the button beside it.
                bool running = state?.accepted == true && !questComplete;
                var where = running && definition.Parts.Count < 2 ? NextSteps.Goal(currentSession, database, definition) : null;
                string progressText = state?.claimed == true ? "Done. You have the reward."
                    : objectiveComplete ? "Done! Claim your reward."
                    : state?.accepted == true ? NextSteps.ProgressText(definition, state.progress) + (where != null ? $"  ·  {where.Value.text}" : "")
                    : QuestLockText(definition);
                var progressLabel = new Label(progressText);
                progressLabel.AddToClassList("quest-card__progress");
                if (questComplete) progressLabel.AddToClassList("quest-card__progress--complete");
                body.Add(title);
                body.Insert(0, eyebrow);
                body.Add(description);
                body.Add(progressLabel);
                if (definition.Parts.Count > 0 && state?.claimed != true)
                {
                    body.Add(QuestPartRows(definition, running));
                    card.AddToClassList("quest-card--parts");
                }
                if (QuestWayLine(definition) is { } wayLine) body.Add(wayLine);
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

                if (running) body.Add(GoalPinButton(GoalKind.Quest, definition.Id, 0));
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
                else if (running && HandOverButton(definition) is { } give) action = give;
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
            var best = currentSession.PotionToBuy(SelectedShopTab.Potions);
            var potions = shopShelf.Keep("potions", ShopOrder.Offers(currentSession, database, SelectedShopTab.Potions).OrderByDescending(o => o == best), o => o.Item.Id);
            for (int i = 0; i < potions.Count; i++)
            {
                shopList.Add(OfferRow(potions[i]));
                if (i == 0 && PotionHoursRow(potions[i]) is { } hours) shopList.Add(hours);
            }
        }

        /// <summary>Under the first potion: as many as the last fight takes in 10 hours, for no more than the gold there is.</summary>
        private VisualElement PotionHoursRow(ShopOffer offer)
        {
            var combat = currentSession.Combat;
            if (combat.LastFightName is not { } fight) return null;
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
