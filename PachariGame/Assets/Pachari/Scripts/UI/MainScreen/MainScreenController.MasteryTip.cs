using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Two parts of the Mastery window: the card that opens over a step under the mouse or the controller, with the same words as the
    /// panel below, and the list of all bonuses the player has now.
    /// </summary>
    public partial class MainScreenController
    {
        private const string GoldInEveryFight = "The gold comes in every fight.";
        private string NoBonusYet => $"Nothing yet. The first reward comes at level {masterySteps[0].Level}.";

        private VisualElement masteryBonuses, masteryTip;
        private int masteryTipLevel; // 0 while no card is open
        private bool masteryTipByFocus; // opened by the arrow keys or the controller

        // ---- The bonuses of now ----

        private void DrawMasteryBonuses(IReadOnlyList<(GearPerk perk, int amount)> have)
        {
            if (masteryBonuses == null) return;
            masteryBonuses.Clear();
            masteryBonuses.Add(Words("Your bonuses now", "mastery-bonuses__title"));
            if (have.Count == 0) { masteryBonuses.Add(Words(NoBonusYet, "mastery-bonuses__none")); return; }
            foreach (var (perk, amount) in have)
            {
                var row = Div("mastery-bonus");
                row.Add(Picture(MasterySigns.Of(perk, masterySkill.Id, currentSession.Choices, database), "mastery-bonus__picture"));
                var (number, words) = MasteryRoad.Parts(perk, amount, masterySkill.Id);
                row.Add(Words(number, "mastery-bonus__number"));
                row.Add(Words(words, "mastery-bonus__words"));
                masteryBonuses.Add(row);
            }
            // The other rewards of a skill are for this skill alone.
            if (masterySkill.Id == "defence" && have.Any(b => b.perk == GearPerk.EnemyGold)) masteryBonuses.Add(Words(GoldInEveryFight, "mastery-bonuses__note"));
        }

        // ---- The card over a step ----

        private void SetupMasteryTip()
        {
            masteryTip?.RemoveFromHierarchy();
            masteryTipLevel = 0;
            if (skillMasteryModal == null) return;
            masteryTip = Div("equipment-tooltip", "mastery-tip");
            masteryTip.name = "mastery-tip";
            masteryTip.style.position = Position.Absolute;
            masteryTip.style.left = masteryTip.style.top = 0f; // moved with translate, as the item card is
            masteryTip.style.display = DisplayStyle.None;
            masteryTip.pickingMode = PickingMode.Ignore;
            masteryTip.RegisterCallback<GeometryChangedEvent>(_ => PlaceMasteryTip());
            skillMasteryModal.Add(masteryTip);
            skillMasteryModal.RegisterCallback<PointerMoveEvent>(_ => { if (masteryTipByFocus && pad?.Active != true && hoverBox?.ByKeys != true) HideMasteryTip(); });
        }

        private void WatchStep(Button button, int level)
        {
            if (phoneLayout) return; // a finger opens the step itself
            // The controller says with the same events what it stands on (PadNavigator).
            button.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType != UnityEngine.UIElements.PointerType.touch) ShowMasteryTip(level, pad?.Active == true); });
            button.RegisterCallback<PointerLeaveEvent>(_ => { if (button.panel != null && masteryTipLevel == level) HideMasteryTip(); });
            button.RegisterCallback<FocusInEvent>(_ => { if (hoverBox?.ByKeys == true) ShowMasteryTip(level, true); });
            button.RegisterCallback<FocusOutEvent>(_ => { if (masteryTipByFocus && masteryTipLevel == level) HideMasteryTip(); });
        }

        private void ShowMasteryTip(int level, bool byFocus)
        {
            if (masteryTip == null || masteryTipLevel == level && masteryTipByFocus == byFocus) return;
            masteryTipLevel = level;
            masteryTipByFocus = byFocus;
            hoverBox?.Hide();
            RedrawMasteryTip();
        }

        private void HideMasteryTip()
        {
            masteryTipLevel = 0;
            masteryTipByFocus = false;
            SetDisplay(masteryTip, false);
            masteryTip?.Clear();
        }

        /// <summary>Fills the card that is open. The steps are made anew with every level, and it goes on standing at the same one.</summary>
        private void RedrawMasteryTip()
        {
            if (masteryTip == null || masteryTipLevel == 0) return;
            if (phoneLayout || masterySteps.FirstOrDefault(s => s.Level == masteryTipLevel) is not { } step) { HideMasteryTip(); return; }
            FillMasteryTip(step);
            IgnoreTooltipPicking(masteryTip);
            SetDisplay(masteryTip, true);
            masteryTip.BringToFront();
            PlaceMasteryTip(); // and once more when the layout knows how large it is, still before it is drawn
        }

        // A step can go away from under a resting mouse.
        private void LookAfterMasteryTip()
        {
            if (masteryTipLevel == 0 || masteryTipByFocus) return;
            if (TipStep is not { panel: not null }) HideMasteryTip();
        }

        private Button TipStep => skillMasteryModal?.Q<Button>("mastery-step-" + masteryTipLevel);

        private void PlaceMasteryTip()
        {
            if (masteryTipLevel == 0 || TipStep is not { } step) return;
            var window = skillMasteryModal.WorldToLocal(skillMasteryModal.Q(className: "skill-mastery-modal__panel").worldBound);
            var size = masteryTip.layout.size;
            if (!(size.x > 1f) || !(window.width > 1f)) return; // its size comes in a moment, with the layout
            var at = ItemCardPlace.Under(skillMasteryModal.WorldToLocal(step.worldBound), size, window);
            var now = masteryTip.style.translate.value;
            if (now.x.value != at.x || now.y.value != at.y) masteryTip.style.translate = new Translate(at.x, at.y);
        }

        private void FillMasteryTip(MasteryStep step)
        {
            masteryTip.Clear();
            bool reached = step.IsReached(currentSession), open = currentSession.Choices.IsOpen(step.Choice);
            int pick = currentSession.Choices.PickOf(step.Choice);
            masteryTip.EnableInClassList("mastery-tip--choice", step.Choice != null);

            var header = Div("equipment-tooltip__header");
            header.Add(PictureOfStep(step, "equipment-tooltip__icon"));
            var title = Div("equipment-tooltip__title");
            title.Add(Words(TitleOfStep(step), "equipment-tooltip__name"));
            if (!open) title.Add(Words(NameOfStep(step, false), "equipment-tooltip__rarity"));
            header.Add(title);
            masteryTip.Add(header);

            VisualElement Row(Texture2D picture, string text, string look)
            {
                var row = Div("mastery-tip__row");
                row.Add(Picture(picture, "mastery-tip__picture"));
                row.Add(Words(text, "mastery-tip__text", look));
                masteryTip.Add(row);
                return row;
            }
            foreach (var (picture, text, more, _) in ThingsOf(step, reached)) Row(picture, more == null ? text : $"{text}\n{more}", "mastery-tip__text--thing");
            foreach (var (perk, amount) in step.Bonuses) Row(MasterySigns.Of(perk, database), GearPerks.Sentence(perk, amount, step.SkillId), "mastery-tip__text--bonus");

            if (step.Choice is { } choice)
            {
                masteryTip.Add(Words(AskOfStep(step), "mastery-tip__ask"));
                foreach (int which in new[] { 1, 2 })
                {
                    var option = choice.Option(which);
                    var row = Div("mastery-tip__option");
                    row.EnableInClassList("mastery-tip__option--picked", pick == which);
                    row.EnableInClassList("mastery-tip__option--other", pick != 0 && pick != which);
                    row.Add(Picture(MasterySigns.Of(option, choice.SkillId, database), "mastery-tip__sign"));
                    var words = Div("mastery-tip__words");
                    words.Add(Words(option.Name, "mastery-tip__name"));
                    words.Add(Words(option.Text(choice.SkillId), "mastery-tip__text", "mastery-tip__text--bonus"));
                    if (pick == which) words.Add(Words("Your choice", "mastery-tip__yours"));
                    row.Add(words);
                    if (pick == which) row.Add(Tick("mastery-tip__tick"));
                    masteryTip.Add(row);
                }
            }

            // The foot of every card: whether it is yours at the left, and at the right the gold.
            var foot = Div("equipment-tooltip__foot");
            foot.Add(Words(StateOfStep(step), "equipment-tooltip__count", reached ? "mastery-tip__state--reached" : "mastery-tip__state"));
            if (step.Choice != null)
            {
                var price = Div("equipment-tooltip__value");
                price.Add(Div("equipment-tooltip__coin"));
                price.Add(Words(pick == 0 ? ChangeLater(step.Choice) : $"Change for {step.Choice.ChangeCost:N0} gold", "equipment-tooltip__value-label"));
                foot.Add(price);
            }
            masteryTip.Add(foot);
        }
    }
}
