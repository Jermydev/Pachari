using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The Mastery window: every reward of a skill as one road in order of level (MasteryRoad), and below it what the chosen step gives.
    /// It opens on a step with an open choice, else on the next one.
    /// </summary>
    public partial class MainScreenController
    {
        private const long MasteryBeat = 1200; // between two looks at the level, and for the light on the next step to come or go

        private VisualElement masteryIcon, masteryFill, masteryNow, masteryRoadPlace, masteryDetail, masteryGlow;
        private Label masteryLevelText;
        private IVisualElementScheduledItem masteryTimer;
        private IReadOnlyList<MasteryStep> masterySteps = Array.Empty<MasteryStep>();
        private int masteryStepShown, masteryLevelDrawn;
        // The piece of the road that fills now, how much of it lies under the frames at its two ends, and the levels it goes from and to.
        private (VisualElement fill, float under, float over, int from, int to) masteryPiece;
        private long masteryGoldDrawn; // see GoldTooLow

        private void SetupMasteryRoad(VisualElement root)
        {
            masteryIcon = root.Q("skill-mastery-icon");
            masteryLevelText = root.Q<Label>("skill-mastery-level");
            masteryFill = root.Q("skill-mastery-fill");
            masteryNow = root.Q("skill-mastery-now");
            masteryRoadPlace = root.Q("skill-mastery-road");
            masteryBonuses = root.Q("skill-mastery-bonuses");
            SetupMasteryTip();
            masteryTimer?.Pause();
            masteryTimer = skillMasteryModal?.schedule.Execute(TickMastery).Every(MasteryBeat);
            masteryTimer?.Pause();
        }

        // The skill of the window: the one of the page, or another fighting skill of the row on top of it.
        private SkillDefinition masterySkill;
        private VisualElement masteryClasses;

        private void ShowSkillMastery() => ShowMasteryOf(selected);

        private void ShowMasteryOf(SkillDefinition skill)
        {
            if (skill == null || currentSession == null) return;
            masterySkill = skill;
            askedChange = null;
            HideMasteryTip();
            masteryStepShown = MasteryRoad.ToShow(currentSession, database, masterySkill.Id)?.Level ?? 0;
            RefreshSkillMastery();
            SetDisplay(skillMasteryModal, true);
            skillMasteryModal?.BringToFront();
            masteryTimer?.Resume();
        }

        private void CloseSkillMastery()
        {
            SetDisplay(skillMasteryModal, false);
            HideMasteryTip();
            masteryTimer?.Pause();
        }

        private void RefreshSkillMasteryIfOpen()
        {
            if (!IsShown(skillMasteryModal)) return;
            // The steps are made anew, so the keyboard and the controller are put back on the one they were on.
            string at = skillMasteryModal.panel?.focusController?.focusedElement is VisualElement focused && skillMasteryModal.Contains(focused) ? focused.name : null;
            var place = (skillMasteryList as ScrollView)?.scrollOffset ?? Vector2.zero;
            RefreshSkillMastery();
            OnceLaidOut(skillMasteryList, () => { if (skillMasteryList is ScrollView list) list.scrollOffset = place; });
            if (!string.IsNullOrEmpty(at)) FocusInMastery(at);
        }

        private void FocusInMastery(string name)
        {
            if (skillMasteryModal?.Q<Button>(name) is not { } button) return;
            button.Focus();
            if (pad?.Active == true) pad.Go(button);
        }

        // Only while the window is open: the bar of the level goes on, and a new level is seen at once.
        private void TickMastery()
        {
            if (!IsShown(skillMasteryModal) || currentSession == null || masterySkill == null) { masteryTimer?.Pause(); return; }
            if (currentSession.Skills.GetLevel(masterySkill.Id) != masteryLevelDrawn || GoldTooLow() != masteryGoldDrawn) RefreshSkillMasteryIfOpen();
            else { DrawMasteryLevel(); FillRoad(); }
            LookAfterMasteryTip();
            masteryGlow?.EnableInClassList("mastery-step__glow--on", GameSettings.ScreenEffects && !masteryGlow.ClassListContains("mastery-step__glow--on"));
        }

        private void RefreshSkillMastery()
        {
            if (skillMasteryList == null || currentSession == null || masterySkill == null || database == null) return;
            masterySteps = MasteryRoad.For(database, masterySkill.Id);
            skillMasteryTitle.text = $"{masterySkill.DisplayName} Mastery";
            if (skillMasterySummary != null)
                skillMasterySummary.text = "Rewards for your levels. You keep them all." + (masterySteps.Any(s => s.Choice != null) ? " At some levels you choose one of two bonuses." : "");
            masteryClasses?.RemoveFromHierarchy();
            masteryClasses = ClassTabs(masterySkill, ShowMasteryOf);
            if (masteryClasses != null) masteryNow?.parent.Insert(masteryNow.parent.IndexOf(masteryNow), masteryClasses);
            if (masteryIcon != null) masteryIcon.style.backgroundImage = masterySkill.Icon != null ? new StyleBackground(masterySkill.Icon) : new StyleBackground();
            DrawMasteryLevel();
            DrawMasteryNow();
            skillMasteryList.Clear();
            DrawMasteryRoad();
            skillMasteryList.Add(masteryDetail = Div("mastery-detail"));
            DrawMasteryDetail();
            RedrawMasteryTip();
        }

        private void DrawMasteryLevel()
        {
            masteryLevelDrawn = currentSession.Skills.GetLevel(masterySkill.Id);
            if (masteryLevelText != null) masteryLevelText.text = $"Level {masteryLevelDrawn}";
            if (masteryFill != null) masteryFill.style.width = Length.Percent(LevelPart() * 100f);
        }

        // How far the level of now is to the one after it, from 0 to 1.
        private float LevelPart() => masteryLevelDrawn >= XpTable.MaxLevel ? 1f : XpTable.ProgressInLevel(currentSession.Skills.GetXp(masterySkill.Id));

        private void DrawMasteryNow()
        {
            if (masteryNow == null) return;
            masteryNow.Clear();
            var have = MasteryRoad.Have(currentSession, masterySkill.Id);
            // A phone has only room for one line; everywhere else they are a list beside what the step gives.
            SetDisplay(masteryNow, phoneLayout);
            SetDisplay(masteryBonuses, !phoneLayout);
            if (!phoneLayout) { DrawMasteryBonuses(have); return; }
            masteryNow.Add(Words("You have now:", "mastery-now__caption"));
            string text = have.Count > 0 ? MasteryRoad.Text(have, masterySkill.Id) : NoBonusYet;
            var line = Words(text, "mastery-now__text");
            line.EnableInClassList("mastery-now__text--none", have.Count == 0);
            masteryNow.Add(line);
            // The other rewards of a skill are for this skill alone.
            if (masterySkill.Id == "defence" && have.Any(b => b.perk == GearPerk.EnemyGold)) masteryNow.Add(Words(GoldInEveryFight, "mastery-now__note"));
        }

        // ---- The road ----

        private void DrawMasteryRoad()
        {
            masteryRoadPlace?.Clear();
            masteryGlow = null;
            masteryPiece = default;
            var road = Div("mastery-road");
            road.EnableInClassList("mastery-road--short", masterySteps.Count <= 4);
            // On the phone the steps stand under each other, so they scroll with the rest.
            SetDisplay(masteryRoadPlace, !phoneLayout);
            (phoneLayout ? skillMasteryList : masteryRoadPlace)?.Add(road);
            var next = masterySteps.FirstOrDefault(s => !s.IsReached(currentSession));
            // One light at a time: on a choice that waits, else on the next reward.
            var glows = masterySteps.FirstOrDefault(s => currentSession.Choices.IsOpen(s.Choice)) ?? next;
            for (int i = 0; i < masterySteps.Count; i++) road.Add(StepOfRoad(i, masterySteps[i] == next, masterySteps[i] == glows));
            FillRoad();
        }

        /// <summary>A piece of the road that ends at a step, in the frame of the game's bars. It is full, empty, or fills with the levels.</summary>
        private VisualElement PieceOfRoad(int endsAt, string look)
        {
            var to = masterySteps[endsAt];
            bool isStart = endsAt == 0, isGoing = !to.IsReached(currentSession) && (isStart || masterySteps[endsAt - 1].IsReached(currentSession));
            var piece = Div("mastery-road__piece", look);
            var fill = Div("mastery-road__fill");
            piece.Add(fill);
            piece.EnableInClassList("mastery-road__piece--empty", !isGoing && !to.IsReached(currentSession));
            // The frames of the steps lie over both ends: what is seen of the piece is what fills.
            float length = phoneLayout ? 72f : isStart ? 118f : 1300f / masterySteps.Count;
            if (isGoing) masteryPiece = (fill, isStart ? 0f : (phoneLayout ? 31f : 43f) / length, (phoneLayout ? 31f : 53f) / length, isStart ? 1 : masterySteps[endsAt - 1].Level, to.Level);
            else SetFill(fill, to.IsReached(currentSession) ? 1f : 0f);
            return piece;
        }

        private void SetFill(VisualElement fill, float part)
        {
            fill.style.width = Length.Percent(phoneLayout ? 100f : part * 100f);
            fill.style.height = Length.Percent(phoneLayout ? part * 100f : 100f);
        }

        private void FillRoad()
        {
            var (fill, under, over, from, to) = masteryPiece;
            if (fill == null) return;
            float part = Mathf.Clamp01((masteryLevelDrawn - from + LevelPart()) / (to - from));
            SetFill(fill, under + part * (1f - under - over));
        }

        private Button StepOfRoad(int index, bool isNext, bool glows)
        {
            var step = masterySteps[index];
            bool isFirst = index == 0;
            bool reached = step.IsReached(currentSession), open = currentSession.Choices.IsOpen(step.Choice);
            var button = new Button(() => ShowMasteryStep(step.Level)) { name = "mastery-step-" + step.Level };
            button.AddToClassList("mastery-step");
            button.EnableInClassList("mastery-step--reached", reached);
            button.EnableInClassList("mastery-step--next", isNext);
            button.EnableInClassList("mastery-step--first", isFirst);
            button.EnableInClassList("mastery-step--last", index == masterySteps.Count - 1);
            button.EnableInClassList("mastery-step--open", open);
            button.EnableInClassList("mastery-step--shown", step.Level == masteryStepShown);
            button.EnableInClassList(PadNavigator.StartClass, step.Level == masteryStepShown);
            button.Add(Words($"Level {step.Level}", "mastery-step__level"));

            var spot = Div("mastery-step__spot");
            if (isFirst) spot.Add(PieceOfRoad(0, "mastery-road__piece--start"));
            if (index < masterySteps.Count - 1) spot.Add(PieceOfRoad(index + 1, "mastery-road__piece--on")); // the next step is drawn over its end
            spot.Add(Div("mastery-step__shadow"));
            if (glows) spot.Add(masteryGlow = Div("mastery-step__glow"));
            var disc = Div("mastery-step__disc");
            disc.Add(PictureOfStep(step, "mastery-step__picture"));
            spot.Add(disc);
            if (index == masterySteps.Count - 1) spot.Add(Picture(LookArt.Outfit("golden_crown"), "mastery-step__crown")); // the end of the road
            if (open) spot.Add(Words("!", "mastery-step__open"));
            else if (reached) spot.Add(Tick("mastery-step__tick"));
            if (isNext) spot.Add(Words("You", "mastery-step__you"));
            button.Add(spot);
            button.Add(Words(isNext ? LevelsToGo(step.Level - masteryLevelDrawn).TrimEnd('.') : NameOfStep(step, open), "mastery-step__name"));
            foreach (var part in button.Query().Where(e => e != button).ToList()) part.pickingMode = PickingMode.Ignore;
            WatchStep(button, step.Level);
            return button;
        }

        // "Title and bonus", or the name of the bonus that was chosen there.
        private string NameOfStep(MasteryStep step, bool open)
        {
            if (open) return "Choose a bonus";
            if (step.Goal?.LookId == null && step.Choice?.Option(currentSession.Choices.PickOf(step.Choice)) is { } picked) return picked.Name;
            var parts = new List<string>();
            if (step.Goal?.TitleId != null) parts.Add("title");
            if (step.Goal?.LookId != null) parts.Add("dye");
            if (step.Goal?.RecipeId != null) parts.Add("recipe");
            parts.Add("bonus");
            if (step.Choice != null && !step.IsReached(currentSession)) parts.Add("choice");
            string text = parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";
            return char.ToUpperInvariant(text[0]) + text[1..];
        }

        /// <summary>A signpost where the player chooses, then the bonus they chose. Every other step has its own picture (MasteryPictures).</summary>
        private VisualElement PictureOfStep(MasteryStep step, string look)
        {
            if (step.Choice == null) return Picture(MasteryPictures.Of(database, step) ?? masterySkill.Icon, look);
            if (step.Choice.Option(currentSession.Choices.PickOf(step.Choice)) is { } picked) return Picture(MasterySigns.Of(picked, step.SkillId, database), look);
            var signpost = Picture(MasterySigns.YourChoice, look);
            signpost.AddToClassList("mastery-question");
            return signpost;
        }

        private static VisualElement Tick(string look)
        {
            var tick = Div("mastery-tick", look);
            tick.generateVisualContent += context =>
            {
                var box = tick.contentRect;
                var pen = context.painter2D;
                pen.strokeColor = new Color(0.1f, 0.18f, 0.07f);
                pen.lineWidth = Mathf.Max(2f, box.width * 0.16f);
                pen.BeginPath();
                pen.MoveTo(new Vector2(box.width * 0.24f, box.height * 0.52f));
                pen.LineTo(new Vector2(box.width * 0.43f, box.height * 0.71f));
                pen.LineTo(new Vector2(box.width * 0.77f, box.height * 0.3f));
                pen.Stroke();
            };
            return tick;
        }

        private void ShowMasteryStep(int level)
        {
            masteryStepShown = level;
            askedChange = null;
            HideMasteryTip(); // it would lie over the same words below
            foreach (var step in skillMasteryModal.Query<Button>(className: "mastery-step").ToList()) step.EnableInClassList("mastery-step--shown", step.name == "mastery-step-" + level);
            DrawMasteryDetail();
            if (skillMasteryList is not ScrollView list) return;
            if (phoneLayout) OnceLaidOut(list, () => { if (masteryDetail?.panel != null) list.ScrollTo(masteryDetail); });
            else list.scrollOffset = Vector2.zero;
        }

        // ---- What the chosen step gives ----

        private void DrawMasteryDetail()
        {
            if (masteryDetail == null) return;
            masteryDetail.Clear();
            var step = masterySteps.FirstOrDefault(s => s.Level == masteryStepShown) ?? MasteryRoad.ToShow(currentSession, database, masterySkill.Id);
            if (step == null) return;
            int pick = currentSession.Choices.PickOf(step.Choice);
            bool reached = step.IsReached(currentSession), open = currentSession.Choices.IsOpen(step.Choice);
            bool isNext = IsNextStep(step);

            var head = Div("mastery-detail__head");
            head.Add(Words(TitleOfStep(step), "mastery-detail__title"));
            head.Add(Words(StateOfStep(step), "mastery-detail__state", reached ? "mastery-detail__state--reached" : "mastery-detail__state--open"));
            masteryDetail.Add(head);
            if (isNext) masteryDetail.Add(WayTo(step));

            // A step with nothing but percentages and a choice says them in one line, so that the choice stands out.
            bool isPlain = step.Goal == null && step.Choice != null && reached;
            if (isPlain) masteryDetail.Add(Words($"This level gives you:  {step.BonusText}", "mastery-detail__line"));
            else masteryDetail.Add(RewardsOf(step, reached));

            if (step.Choice is { } choice)
            {
                var caption = Div("mastery-detail__choice");
                caption.Add(Words(AskOfStep(step), "mastery-detail__caption"));
                if (pick == 0)
                {
                    var later = Div("mastery-price");
                    later.Add(Div("mastery-coin"));
                    later.Add(Words(ChangeLater(choice), "mastery-price__text"));
                    caption.Add(later);
                }
                masteryDetail.Add(caption);
                var pair = Div("mastery-cards");
                pair.Add(CardOf(choice, 1, reached, pick));
                pair.Add(CardOf(choice, 2, reached, pick));
                masteryDetail.Add(pair);
            }
            masteryDetail.Add(Words(phoneLayout ? "Click any step of the road to see what it gives." : "Point at a step to see what it gives.", "mastery-detail__hint"));
            masteryGoldDrawn = GoldTooLow();
        }

        private bool IsNextStep(MasteryStep step) => !step.IsReached(currentSession) && step == masterySteps.FirstOrDefault(s => !s.IsReached(currentSession));

        private string TitleOfStep(MasteryStep step) =>
            $"Level {step.Level}" + (currentSession.Choices.IsOpen(step.Choice) ? ": choose a bonus" : IsNextStep(step) ? ": your next reward" : !step.IsReached(currentSession) ? "" : step.Choice != null ? ": your bonus" : ": yours");

        // Whoever had it already keeps it when it comes at a higher level now.
        private string StateOfStep(MasteryStep step) =>
            step.IsReached(currentSession) ? step.Level > masteryLevelDrawn ? "Yours already" : "Reached" : LevelsToGo(step.Level - masteryLevelDrawn).TrimEnd('.');

        private string AskOfStep(MasteryStep step) =>
            !step.IsReached(currentSession) ? "And one of these two. You choose when you get there." : currentSession.Choices.IsOpen(step.Choice) ? "Now choose one of these two. The first time is free." : "You chose one of these two:";

        private static string ChangeLater(MasteryChoice choice) => $"You can change it later for {choice.ChangeCost:N0} gold.";

        /// <summary>The gold there is while it is too little to change the choice of the step that is shown, else -1.</summary>
        private long GoldTooLow() =>
            masterySteps.FirstOrDefault(s => s.Level == masteryStepShown)?.Choice is { } choice && currentSession.Choices.PickOf(choice) != 0 && currentSession.Gold < choice.ChangeCost ? currentSession.Gold : -1;

        private VisualElement WayTo(MasteryStep step)
        {
            int from = masterySteps.LastOrDefault(s => s.Level < step.Level)?.Level ?? 1;
            var bar = Div("mastery-bar", "mastery-bar--wide");
            var fill = Div("mastery-bar__fill");
            fill.style.width = Length.Percent(Mathf.Clamp01((masteryLevelDrawn - from + LevelPart()) / (step.Level - from)) * 100f);
            bar.Add(fill);
            return bar;
        }

        private VisualElement RewardsOf(MasteryStep step, bool reached)
        {
            var box = Div("mastery-rewards");
            VisualElement Row(Texture2D picture, string text, string look, string tooltip = null)
            {
                var row = Div("mastery-reward");
                if (tooltip != null) row.tooltip = tooltip;
                row.Add(Picture(picture, "mastery-reward__picture"));
                row.Add(Words(text, "mastery-reward__text", look));
                box.Add(row);
                return row;
            }
            foreach (var (picture, text, more, made) in ThingsOf(step, reached))
            {
                var row = Row(picture, text, "mastery-reward__text--thing", more);
                if (made != null) { ItemHover.Mark(row, () => made); MakeItemLink(row, made); }
            }
            // The picture of the step, or that of the bonus when the step's own is beside its title or dye.
            Row((box.childCount == 0 ? MasteryPictures.Of(database, step) : null) ?? MasterySigns.Of(step.Bonuses[0].perk, database), step.BonusText, "mastery-reward__text--bonus");
            return box;
        }

        /// <summary>What a step gives besides percentages: its title, dye and recipe.</summary>
        private IEnumerable<(Texture2D picture, string text, string more, ItemDefinition made)> ThingsOf(MasteryStep step, bool reached)
        {
            bool isLast = step.Level == XpTable.MaxLevel;
            if (currentSession.Titles.Catalog.Find(step.Goal?.TitleId) is { } title)
                yield return (isLast ? MasteryPictures.Of(database, step) : TitlePicture(title, database), $"Title: {title.Name}. {WearTitleHint}", isLast ? "There is a party for you, too." : null, null);
            if (Wardrobe.Find(step.Goal?.LookId) is { } dye)
                yield return (MasteryPictures.ClothOf(dye, database), $"Dye: {dye.Name}. Put it on in the Shop, under Outfits.", null, null);
            if (step.Goal?.RecipeId is { } recipe)
            {
                // What it makes stays a secret until the level is reached.
                var made = reached ? database.FindAction(recipe)?.Item : null;
                yield return (made != null ? made.Icon : JournalPicture("secret_recipe"), made != null ? $"Secret recipe: {made.DisplayName}" : "A secret recipe", null, made);
            }
        }

        // The whole card is the button: a large place to click, and the controller stays on it after a choice.
        private Button CardOf(MasteryChoice choice, int which, bool earned, int pick)
        {
            var option = choice.Option(which);
            bool isPicked = pick == which, isChange = earned && pick != 0 && !isPicked, canPay = !isChange || currentSession.Gold >= choice.ChangeCost;
            var card = new Button(() => PickMastery(choice, which)) { name = $"choice-{choice.Tier}-{which}" };
            card.AddToClassList("mastery-card");
            card.EnableInClassList("mastery-card--picked", isPicked);
            card.EnableInClassList("mastery-card--other", isChange);
            card.EnableInClassList("mastery-card--later", !earned);
            var frame = Div("mastery-card__frame");
            frame.Add(Picture(MasterySigns.Of(option, choice.SkillId, database), "mastery-card__picture"));
            if (isPicked) frame.Add(Tick("mastery-card__tick"));
            card.Add(frame);
            var body = Div("mastery-card__body");
            body.Add(Words(option.Name, "mastery-card__name"));
            body.Add(Words(option.Text(choice.SkillId), "mastery-card__text"));
            if (isPicked) body.Add(Words("Your choice", "mastery-card__yours"));
            else if (earned && pick == 0) body.Add(Words("Take this one", "mastery-card__take", "mastery-card__take--free"));
            else if (earned)
            {
                bool asks = canPay && askedChange == choice.Id + which;
                var take = Div("mastery-card__take", "mastery-card__take--gold");
                take.EnableInClassList("mastery-card__take--asks", asks);
                take.EnableInClassList("mastery-card__take--poor", !canPay);
                take.Add(Div("mastery-coin"));
                take.Add(Words(asks ? $"Click again to pay {choice.ChangeCost:N0} gold" : $"Change for {choice.ChangeCost:N0} gold", "mastery-card__price"));
                body.Add(take);
                if (!canPay) body.Add(Words($"You have {currentSession.Gold:N0} gold. You need {choice.ChangeCost - currentSession.Gold:N0} more.", "mastery-card__reason"));
            }
            card.Add(body);
            foreach (var part in card.Query().Where(e => e != card).ToList()) part.pickingMode = PickingMode.Ignore;
            card.SetEnabled(earned && canPay);
            return card;
        }
    }
}
