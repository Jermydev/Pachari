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

        private void SetupMasteryRoad(VisualElement root)
        {
            masteryIcon = root.Q("skill-mastery-icon");
            masteryLevelText = root.Q<Label>("skill-mastery-level");
            masteryFill = root.Q("skill-mastery-fill");
            masteryNow = root.Q("skill-mastery-now");
            masteryRoadPlace = root.Q("skill-mastery-road");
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
            masteryStepShown = MasteryRoad.ToShow(currentSession, database, masterySkill.Id)?.Level ?? 0;
            RefreshSkillMastery();
            SetDisplay(skillMasteryModal, true);
            skillMasteryModal?.BringToFront();
            masteryTimer?.Resume();
        }

        private void CloseSkillMastery()
        {
            SetDisplay(skillMasteryModal, false);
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
            if (currentSession.Skills.GetLevel(masterySkill.Id) != masteryLevelDrawn) RefreshSkillMasteryIfOpen(); else DrawMasteryLevel();
            masteryGlow?.EnableInClassList("mastery-step__glow--on", GameSettings.ScreenEffects && !masteryGlow.ClassListContains("mastery-step__glow--on"));
        }

        private void RefreshSkillMastery()
        {
            if (skillMasteryList == null || currentSession == null || masterySkill == null || database == null) return;
            masterySteps = MasteryRoad.For(database, masterySkill.Id);
            skillMasteryTitle.text = $"{masterySkill.DisplayName} Mastery";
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
            masteryNow.Add(Words("You have now:", "mastery-now__caption"));
            string text = have.Count > 0 ? MasteryRoad.Text(have, masterySkill.Id) : $"Nothing yet. The first reward comes at level {masterySteps[0].Level}.";
            var line = Words(text, "mastery-now__text");
            line.EnableInClassList("mastery-now__text--none", have.Count == 0);
            masteryNow.Add(line);
            // The other rewards of a skill are for this skill alone.
            if (masterySkill.Id == "defence" && have.Any(b => b.perk == GearPerk.EnemyGold)) masteryNow.Add(Words("The gold comes in every fight.", "mastery-now__note"));
        }

        // ---- The road ----

        private void DrawMasteryRoad()
        {
            masteryRoadPlace?.Clear();
            masteryGlow = null;
            var road = Div("mastery-road");
            road.EnableInClassList("mastery-road--short", masterySteps.Count <= 4);
            // On the phone the steps stand under each other, so they scroll with the rest.
            SetDisplay(masteryRoadPlace, !phoneLayout);
            (phoneLayout ? skillMasteryList : masteryRoadPlace)?.Add(road);
            var next = masterySteps.FirstOrDefault(s => !s.IsReached(currentSession));
            for (int i = 0; i < masterySteps.Count; i++) road.Add(StepOfRoad(masterySteps[i], masterySteps[i] == next, i == 0, i == masterySteps.Count - 1));
        }

        private Button StepOfRoad(MasteryStep step, bool isNext, bool isFirst, bool isLast)
        {
            bool reached = step.IsReached(currentSession), open = currentSession.Choices.IsOpen(step.Choice);
            var button = new Button(() => ShowMasteryStep(step.Level)) { name = "mastery-step-" + step.Level };
            button.AddToClassList("mastery-step");
            button.EnableInClassList("mastery-step--reached", reached);
            button.EnableInClassList("mastery-step--next", isNext);
            button.EnableInClassList("mastery-step--first", isFirst);
            button.EnableInClassList("mastery-step--open", open);
            button.EnableInClassList("mastery-step--shown", step.Level == masteryStepShown);
            button.EnableInClassList(PadNavigator.StartClass, step.Level == masteryStepShown);
            button.Add(Words($"Level {step.Level}", "mastery-step__level"));

            var spot = Div("mastery-step__spot");
            var before = Div("mastery-step__line", "mastery-step__line--before");
            var after = Div("mastery-step__line", "mastery-step__line--after");
            before.EnableInClassList("mastery-step__line--done", reached || isNext);
            after.EnableInClassList("mastery-step__line--done", reached);
            before.EnableInClassList("mastery-step__line--end", isFirst);
            after.EnableInClassList("mastery-step__line--end", isLast);
            spot.Add(before);
            spot.Add(after);
            if (isNext) spot.Add(masteryGlow = Div("mastery-step__glow"));
            var disc = Div("mastery-step__disc");
            disc.Add(PictureOfStep(step, "mastery-step__picture"));
            spot.Add(disc);
            if (open) spot.Add(Words("!", "mastery-step__open"));
            else if (reached) spot.Add(Tick("mastery-step__tick"));
            if (isNext) spot.Add(Words("You", "mastery-step__you"));
            button.Add(spot);
            button.Add(Words(isNext ? LevelsToGo(step.Level - masteryLevelDrawn).TrimEnd('.') : NameOfStep(step, open), "mastery-step__name"));
            foreach (var part in button.Query().Where(e => e != button).ToList()) part.pickingMode = PickingMode.Ignore;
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

        /// <summary>The badge of its title, its dye as a color, the sign of the chosen bonus, or the sign of a plain bonus.</summary>
        private VisualElement PictureOfStep(MasteryStep step, string look)
        {
            if (Wardrobe.Find(step.Goal?.LookId) is { } dye) return Swatch(dye, look);
            if (currentSession.Titles.Catalog.Find(step.Goal?.TitleId) is { } title) return Picture(TitlePicture(title, database), look);
            if (currentSession.Choices.IsOpen(step.Choice)) return Words("?", look, "mastery-question");
            if (step.Choice?.Option(currentSession.Choices.PickOf(step.Choice)) is { } picked) return Picture(MasterySigns.Of(picked.Perk, step.SkillId, database), look);
            return Picture(MasterySigns.Painted(step.Bonuses[0].perk) ?? masterySkill.Icon, look);
        }

        private static VisualElement Swatch(LookItem dye, string look)
        {
            var swatch = Div(look, "mastery-swatch");
            swatch.style.backgroundColor = LookArt.Tint(dye);
            return swatch;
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
            bool isNext = !reached && step == masterySteps.FirstOrDefault(s => !s.IsReached(currentSession));

            var head = Div("mastery-detail__head");
            head.Add(Words($"Level {step.Level}" + (open ? ": choose a bonus" : isNext ? ": your next reward" : !reached ? "" : step.Choice != null ? ": your bonus" : ": yours"), "mastery-detail__title"));
            head.Add(Words(reached ? "Reached" : LevelsToGo(step.Level - masteryLevelDrawn).TrimEnd('.'), "mastery-detail__state", reached ? "mastery-detail__state--reached" : "mastery-detail__state--open"));
            masteryDetail.Add(head);
            if (isNext) masteryDetail.Add(WayTo(step));

            // A step with nothing but percentages and a choice says them in one line, so that the choice stands out.
            bool isPlain = step.Goal == null && step.Choice != null && reached;
            if (isPlain) masteryDetail.Add(Words($"You have from this step:  {step.BonusText}", "mastery-detail__line"));
            else masteryDetail.Add(RewardsOf(step, reached));

            if (step.Choice is { } choice)
            {
                masteryDetail.Add(Words(!reached ? "And one of these two. You choose when you get there:" : open ? "Take one of these two as well. The first time is free."
                    : "And the one of these two that you chose:", "mastery-detail__caption"));
                var pair = Div("mastery-cards");
                pair.Add(CardOf(choice, 1, reached, pick));
                pair.Add(CardOf(choice, 2, reached, pick));
                masteryDetail.Add(pair);
            }
            masteryDetail.Add(Words(open ? $"You can change it later for {step.Choice.ChangeCost:N0} gold."
                : reached && step.Choice != null ? "To change, click twice. The gold is paid with the second click." : "Click any step of the road to see what it gives.", "mastery-detail__hint"));
        }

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
            VisualElement Row(VisualElement picture, string text, string look, string tooltip = null)
            {
                var row = Div("mastery-reward");
                if (tooltip != null) row.tooltip = tooltip;
                row.Add(picture);
                row.Add(Words(text, "mastery-reward__text", look));
                box.Add(row);
                return row;
            }
            const string Look = "mastery-reward__picture";
            if (currentSession.Titles.Catalog.Find(step.Goal?.TitleId) is { } title)
                Row(Picture(TitlePicture(title, database), Look), $"Title: {title.Name}. {WearTitleHint}", "mastery-reward__text--thing", step.Level == XpTable.MaxLevel ? "Also a party for you." : null);
            if (Wardrobe.Find(step.Goal?.LookId) is { } dye)
                Row(Swatch(dye, Look), $"Dye: {dye.Name}. Put it on in the Shop, under Outfits.", "mastery-reward__text--thing");
            if (step.Goal?.RecipeId is { } recipe)
            {
                // What it makes stays a secret until the level is reached.
                var made = reached ? database.FindAction(recipe)?.Item : null;
                var row = Row(Picture(made != null ? made.Icon : JournalPicture("secret_recipe"), Look), made != null ? $"Secret recipe: {made.DisplayName}" : "A secret recipe", "mastery-reward__text--thing");
                if (made != null) { ItemHover.Mark(row, () => made); MakeItemLink(row, made); }
            }
            // With painted signs every bonus has its own, until then all of them share the picture of the skill.
            if (step.Bonuses.All(b => MasterySigns.Painted(b.perk) != null))
                foreach (var (perk, amount) in step.Bonuses) Row(Picture(MasterySigns.Painted(perk), Look), GearPerks.Sentence(perk, amount, step.SkillId), "mastery-reward__text--bonus");
            else Row(Picture(masterySkill.Icon, Look), step.BonusText, "mastery-reward__text--bonus");
            return box;
        }

        // The whole card is the button: a large place to click, and the controller stays on it after a choice.
        private Button CardOf(MasteryChoice choice, int which, bool earned, int pick)
        {
            var option = choice.Option(which);
            var card = new Button(() => PickMastery(choice, which)) { name = $"choice-{choice.Tier}-{which}" };
            card.AddToClassList("mastery-card");
            card.EnableInClassList("mastery-card--picked", pick == which);
            card.EnableInClassList("mastery-card--other", pick != 0 && pick != which);
            card.EnableInClassList("mastery-card--later", !earned);
            card.Add(Picture(MasterySigns.Of(option.Perk, choice.SkillId, database), "mastery-card__picture"));
            var body = Div("mastery-card__body");
            body.Add(Words(option.Name, "mastery-card__name"));
            body.Add(Words(option.Text(choice.SkillId), "mastery-card__text"));
            if (pick == which)
            {
                var yours = Div("mastery-card__yours");
                yours.Add(Tick("mastery-card__tick"));
                yours.Add(Words("Yours", "mastery-card__yours-text"));
                body.Add(yours);
            }
            else if (earned)
                body.Add(Words(pick == 0 ? "Take this one" : askedChange == choice.Id + which ? $"Click again to pay {choice.ChangeCost:N0} gold" : $"Change for {choice.ChangeCost:N0} gold",
                    "mastery-card__take", pick == 0 ? "mastery-card__take--free" : "mastery-card__take--gold"));
            card.Add(body);
            foreach (var part in card.Query().Where(e => e != card).ToList()) part.pickingMode = PickingMode.Ignore;
            card.SetEnabled(earned);
            return card;
        }
    }
}
