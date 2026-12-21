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
            questList?.RegisterCallback<PointerDownEvent>(_ => boardPressedAt = Time.unscaledTime, TrickleDown.TrickleDown);
            void LetGo() => boardPressedAt = float.MinValue;
            root.RegisterCallback<PointerUpEvent>(_ => LetGo(), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_ => LetGo(), TrickleDown.TrickleDown);
            questList?.RegisterCallback<PointerCaptureOutEvent>(_ => LetGo(), TrickleDown.TrickleDown); // a button keeps the pointer to itself until it is let go
        }

        private KeptRows.Row QuestRow(QuestDefinition quest)
        {
            var journal = currentSession.Quests;
            var state = journal.GetProgress(quest.Id);
            string shape = string.Join(" ", state?.accepted == true, state?.claimed == true, state?.progress >= quest.Goal, journal.IsUnlocked(quest), journal.IsAhead(quest),
                journal.IsLeftBehind(quest), quest.ActNumber < journal.CurrentActNumber, currentSession.Pins.IsPinned(GoalKind.Quest, quest.Id, 0));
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
            bool ahead = !claimed && journal.IsAhead(definition);
            var card = Div("quest-card");
            if (definition.IsActFinal) card.AddToClassList("quest-card--finale");
            if (!journal.IsUnlocked(definition) && !questComplete && !accepted) card.AddToClassList("quest-card--locked");
            if (questComplete) card.AddToClassList("quest-card--complete");
            var body = Div("quest-card__body");
            body.Add(Words($"ACT {definition.ActNumber}  ·  QUEST {definition.Step}" + (!journal.IsLeftBehind(definition) ? "" : definition.ActNumber < journal.CurrentActNumber ? "  ·  FROM AN EARLIER ACT" : "  ·  FROM EARLIER"), "quest-card__eyebrow")); // the act's name stands above the list
            body.Add(Words(definition.Title, "quest-card__title"));
            body.Add(Words(journal.StoryOf(definition), "quest-card__description"));
            var progressLabel = Words("", "quest-card__progress");
            if (questComplete) progressLabel.AddToClassList("quest-card__progress--complete");
            body.Add(progressLabel);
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
                body.Add(rows);
                card.AddToClassList("quest-card--parts");
            }
            var way = Words("", "quest-card__progress", "quest-card__way");
            body.Add(way);
            VisualElement barFill = null;
            if (accepted)
            {
                var bar = Div("quest-card__bar");
                bar.Add(barFill = Div("quest-card__bar-fill"));
                body.Add(bar);
            }
            if (running) body.Add(GoalPinButton(GoalKind.Quest, definition.Id, 0));
            body.Add(Words(RewardSummary(journal, definition), "quest-card__rewards"));
            if (QuestRewardStrip(definition) is { } rewards) body.Add(rewards);
            card.Add(body);

            Action click = null;
            var side = new Button(() => click?.Invoke());
            side.AddToClassList("button");
            side.AddToClassList("button--primary");
            side.AddToClassList("quest-card__action");
            card.Add(side);

            void Fill()
            {
                // Where the work for a running quest is, in words here and as the button beside it.
                var where = running && definition.Parts.Count < 2 ? NextSteps.Goal(currentSession, database, definition) : null;
                int progress = journal.GetProgress(definition.Id)?.progress ?? 0;
                progressLabel.text = claimed ? "Done. You have the reward."
                    : objectiveComplete ? ahead ? "Done. The reward waits until the story gets here." : "Done! Claim your reward."
                    : accepted ? NextSteps.ProgressText(definition, progress) + (where != null ? $"  ·  {where.Value.text}" : "")
                    : QuestLockText(definition);
                fillParts?.Invoke();
                way.text = QuestWayLine(definition) ?? "";
                SetDisplay(way, way.text.Length > 0);
                if (barFill != null) barFill.style.width = Length.Percent(questComplete ? 100f : Mathf.Clamp(100f * progress / definition.Goal, 0f, 100f));
                var step = QuestSide(definition, running, objectiveComplete && !claimed && !ahead, where);
                // A locked card says why in its own line, and with a claimed one there is nothing left to do. Where goods are brought the
                // place of the button stays free, so the lines do not move when it comes and goes.
                SetDisplay(side, step != null || running && definition.Parts.Count > 0);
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
