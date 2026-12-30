using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The cards of the Quest Board. Goods come in all the time, so a card is built once and its numbers are written into it
    /// (see <see cref="KeptRows"/>). Only another state of the quest gives it another card.
    /// </summary>
    public partial class MainScreenController
    {
        private readonly KeptRows questCards = new();

        // While a button on the board is held down, or the list is dragged, nothing on it changes.
        private const float LongestPress = 5f;
        private float boardPressedAt = float.MinValue;
        private bool IsBoardPressed => Time.unscaledTime - boardPressedAt < LongestPress;

        private void WatchBoardPresses(VisualElement root)
        {
            WatchPresses(questList);
            void LetGo() => boardPressedAt = float.MinValue;
            root.RegisterCallback<PointerUpEvent>(_ => LetGo(), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_ => LetGo(), TrickleDown.TrickleDown);
        }

        // Also for the cards in a building of the town.
        private void WatchPresses(VisualElement list)
        {
            list?.RegisterCallback<PointerDownEvent>(_ => boardPressedAt = Time.unscaledTime, TrickleDown.TrickleDown);
            list?.RegisterCallback<PointerCaptureOutEvent>(_ => boardPressedAt = float.MinValue, TrickleDown.TrickleDown); // a button keeps the pointer to itself until it is let go
        }

        private KeptRows.Row QuestRow(QuestDefinition quest)
        {
            var journal = currentSession.Quests;
            var state = journal.GetProgress(quest.Id);
            string shape = string.Join(" ", state?.accepted == true, state?.claimed == true, state?.progress >= quest.Goal, journal.IsUnlocked(quest),
                quest == journal.Current, journal.IsLeftBehind(quest), quest.ActNumber < journal.CurrentActNumber, currentSession.Pins.IsPinned(GoalKind.Quest, quest.Id, 0), TownPeople.IsThere(quest, journal), phoneLayout);
            return new KeptRows.Row(quest.Id, shape, () => QuestCard(quest));
        }

        private (VisualElement, Action) QuestCard(QuestDefinition definition)
        {
            var journal = currentSession.Quests;
            var state = journal.GetProgress(definition.Id);
            bool claimed = state?.claimed == true, accepted = state?.accepted == true;
            bool objectiveComplete = accepted && state.progress >= definition.Goal;
            bool questComplete = objectiveComplete || claimed;
            bool running = accepted && !questComplete;
            var card = Div("quest-card", "quest-card--story");
            if (definition.IsActFinal) card.AddToClassList("quest-card--finale");
            if (!journal.IsUnlocked(definition) && !questComplete && !accepted) card.AddToClassList("quest-card--locked");
            if (questComplete) card.AddToClassList("quest-card--complete");
            // The quest of now has the board to itself: its text on one side with room to breathe, what is to do on the other.
            // On a computer whoever asks for it stands large beside both, with the button below.
            bool isNow = definition == journal.Current;
            var asker = isNow && !phoneLayout ? Div("quest-card__asker") : null;
            if (QuestFace(definition) is { } face) (asker ?? card).Add(face);
            var body = Div("quest-card__body");
            var told = isNow ? Div("quest-card__told") : body;
            var work = isNow ? Div("quest-card__work") : body;
            if (isNow)
            {
                card.AddToClassList("quest-card--now");
                body.Add(told);
                body.Add(work);
            }
            var head = Div("quest-card__head");
            head.Add(Words(definition.Title, "quest-card__title"));
            head.Add(Words(QuestBoardWords.Place(journal, definition), "quest-card__eyebrow"));
            told.Add(head);
            if (GiverLine(definition) is { } giver) told.Add(giver);
            if (StorySwitch.IsOn)
            {
                var page = BookText.Page(definition.Description, "quest-card__description", currentSession.ProfileName); // everybody who speaks has a line
                told.Add(isNow ? BookText.Airy(page) : page);
            }
            else if (QuestBoardWords.Plain(database, definition) is { Length: > 0 } plain) told.Add(Words(plain, "quest-card__description"));
            var progressLabel = Words("", "quest-card__progress");
            if (questComplete) progressLabel.AddToClassList("quest-card__progress--complete");
            var progressRow = Div("quest-card__progress-row");
            progressRow.Add(progressLabel);
            VisualElement barFill = null;
            if (running && definition.Parts.Count == 0)
            {
                var bar = Div("quest-card__bar");
                bar.Add(barFill = Div("quest-card__bar-fill"));
                progressRow.Add(bar);
            }
            if (!claimed) work.Add(progressRow);
            Action fillParts = null;
            if (definition.Parts.Count > 0 && !claimed)
            {
                var rows = Div("quest-parts");
                foreach (var part in definition.Parts)
                {
                    var (row, fillRow) = QuestPartRow(definition, part, running);
                    rows.Add(row);
                    fillParts += fillRow;
                }
                work.Add(rows);
                card.AddToClassList("quest-card--parts");
            }
            var way = Words("", "quest-card__progress", "quest-card__way");
            work.Add(way);
            var pay = Div("quest-card__pay");
            if (claimed) pay.Add(progressRow); // a card to look back at: one line is enough
            pay.Add(Words(RewardSummary(journal, definition), "quest-card__rewards"));
            if (QuestRewardStrip(definition) is { } rewards) pay.Add(rewards);
            work.Add(pay);
            card.Add(body);

            Action click = null;
            var side = new Button(() => click?.Invoke());
            side.AddToClassList("button");
            side.AddToClassList("button--primary");
            side.AddToClassList("quest-card__action");
            var column = Div("quest-card__side");
            column.Add(side);
            if (ReadQuestButton(definition) is { } read) column.Add(read);
            if (running) column.Add(GoalPinButton(GoalKind.Quest, definition.Id, 0));
            if (asker != null)
            {
                asker.Add(column);
                card.Add(asker);
            }
            else if (isNow) work.Insert(0, column); // above what it asks for, so it is in sight however long that is
            else card.Add(column);

            void Fill()
            {
                // Where the work for a running quest is, in words here and as the button beside it.
                var where = running && definition.Parts.Count < 2 ? NextSteps.Goal(currentSession, database, definition) : null;
                int progress = journal.GetProgress(definition.Id)?.progress ?? 0;
                progressLabel.text = claimed ? "Done"
                    : objectiveComplete ? "Done! Claim your reward."
                    : accepted ? QuestBoardWords.Progress(definition, progress, where?.text)
                    : QuestLockText(definition);
                SetDisplay(progressRow, progressLabel.text.Length > 0);
                fillParts?.Invoke();
                way.text = QuestWayLine(definition) ?? "";
                SetDisplay(way, way.text.Length > 0);
                if (barFill != null) barFill.style.width = Length.Percent(Mathf.Clamp(100f * progress / definition.Goal, 0f, 100f));
                var step = QuestSide(definition, running, objectiveComplete && !claimed, where);
                // A locked card says why in its own line, and with a claimed one there is nothing left to do. Where goods are brought the
                // place of the button stays free, so the lines do not move when it comes and goes.
                SetDisplay(side, step != null || running && definition.Parts.Count > 0);
                SetDisplay(column, step != null || running || HasStoryText(definition));
                side.style.visibility = step != null ? Visibility.Visible : Visibility.Hidden;
                if (step == null) return;
                side.text = step.Value.text;
                side.tooltip = step.Value.tip;
                click = step.Value.act;
            }
            return (card, Fill);
        }

        /// <summary>The one button beside a card: what it says and does now. Null for none.</summary>
        private (string text, string tip, Action act)? QuestSide(QuestDefinition quest, bool running, bool canClaim, (string text, SearchEntry link)? where)
        {
            var journal = currentSession.Quests;
            if (QuestLevelStep(quest) is { } level) return level; // a quest that only waits for a level takes you to that skill
            if (canClaim) return ("Claim reward", "", () => journal.TryClaim(quest.Id));
            if (running && quest.Parts.Any(p => journal.CanGive(quest, p) > 0))
                return ("Hand over", HandOverTip, () => { if (journal.HandOver(quest.Id)) WantCue(Cue.Donate); });
            if (where is { } goal) return ("Go there", goal.text, () => OpenFound(goal.link));
            return null;
        }

        private VisualElement QuestRewardStrip(QuestDefinition definition)
        {
            var rewards = currentSession.Quests.GetResolvedRewards(definition);
            if (rewards.Count == 0) return null;
            var strip = Div("quest-reward-strip");
            foreach (var reward in rewards)
            {
                var chip = Div("quest-reward-chip");
                if (reward.item.Icon != null)
                {
                    var icon = new Image { image = reward.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    GearPicture.ShowSmall(icon, reward.item.Icon);
                    icon.AddToClassList("quest-reward-chip__icon");
                    chip.Add(icon);
                }
                var name = Words($"{reward.quantity:N0} × {reward.item.DisplayName}", "quest-reward-chip__name");
                GearLook.MarkName(name, reward.item);
                chip.Add(name);
                RegisterItemTooltip(chip, reward.item);
                MakeItemLink(chip, reward.item);
                strip.Add(chip);
            }
            return strip;
        }
    }
}
