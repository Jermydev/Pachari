using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Where a fight is chosen. With no fight going on, the areas and dungeons stand on the fight page itself, in place of the
    /// empty scene. During a fight they are in a window, behind "Change fight". It is one list that changes places.
    /// </summary>
    public sealed partial class CombatPanel
    {
        private const string PickHint = "Pick an area, then an enemy. A dungeon has several fights and a chest at the end.";
        private static readonly Color ProblemColor = new(1f, 0.53f, 0.47f);

        private VisualElement choice, choiceTop, choiceSpecials;
        private Label choiceNote, choiceNoArmour;
        private bool choosingDungeons;   // which of the two lists was open last
        private bool areaPicked;         // the player chose an area; until then the page opens on the one that fits
        private bool startProblem;

        /// <summary>The lists are on the page itself now, not in the window.</summary>
        private bool ChoiceOnStage => choice != null && combatView.parent == choice;
        /// <summary>The page to choose a fight on; null while it is not shown.</summary>
        public VisualElement ChoicePage => ChoiceOnStage ? choice : null;
        private bool IsWindowOpen => encounterModal.style.display == DisplayStyle.Flex;

        private void BuildChoice()
        {
            choice = new VisualElement { name = "combat-choice" };
            choice.AddToClassList("combat-choice");
            var top = choiceTop = new VisualElement();
            top.AddToClassList("combat-choice__top");
            choiceNote = new Label(PickHint) { name = "combat-choice-note" };
            choiceNote.AddToClassList("combat-choice__note");
            choiceSpecials = new VisualElement();
            choiceSpecials.AddToClassList("combat-choice__specials");
            top.Add(choiceNote);
            top.Add(choiceSpecials);
            choice.Add(top);
            choiceNoArmour = new Label { name = "combat-no-armour" };
            choiceNoArmour.AddToClassList("combat-choice__no-armour");
            choice.Add(choiceNoArmour);
            var scene = playerPortrait.parent;
            scene.parent.Insert(scene.parent.IndexOf(scene), choice);
        }

        // The phone has no room for the lists beside the gear: there they stay in the window.
        private bool OnPhone()
        {
            for (VisualElement e = combatStage; e != null; e = e.parent)
                if (e.ClassListContains("phone")) return true;
            return false;
        }

        /// <summary>Puts the lists on the page or back into the window, whichever fits now.</summary>
        private void PlaceChoice()
        {
            bool onStage = combat.CurrentEnemy == null && !OnPhone();
            combatStage.EnableInClassList("combat-stage--choosing", onStage);
            if (onStage != ChoiceOnStage)
            {
                var home = onStage ? choice : encounterCloseButton.parent.parent;
                if (onStage) choiceTop.Insert(0, combatTabs); else home.Add(combatTabs);
                home.Add(combatView);
                home.Add(dungeonView);
                var specials = effects.Specials.Root;
                if (onStage) choiceSpecials.Add(specials); else playerPortrait.parent.Add(specials);
                startProblem = false;
                if (onStage)
                {
                    HideEncounters();
                    ShowList(choosingDungeons);
                }
            }
            if (!onStage) return;
            choiceNoArmour.text = combat.NoArmourNote(selectedCombatSkill);
            choiceNoArmour.style.display = choiceNoArmour.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (!areaPicked)
            {
                int fits = AreaThatFits();
                if (fits != selectedAreaIndex) SelectArea(fits);
            }
            choiceNote.text = string.IsNullOrEmpty(combat.LastMessage) || combat.LastMessage == CombatManager.NothingYet ? PickHint : combat.LastMessage;
            choiceNote.style.color = startProblem ? ProblemColor : StyleKeyword.Null;
        }

        /// <summary>The area of the fight that runs, or else the last one that is open to the player.</summary>
        private int AreaThatFits()
        {
            int running = areas.FindIndex(a => a.Id == combat.ActiveAreaId);
            if (running >= 0) return running;
            int best = 0;
            for (int i = 0; i < areas.Count; i++)
                if (combat.CanEnter(areas[i].RequiredLevel, selectedCombatSkill) && combat.Gate(areas[i].Id).Length == 0) best = i;
            return best;
        }

        // The choice in sight, also when it is far down the list.
        private void ScrollToChoice(ScrollView list, VisualElement picked)
        {
            if (picked == null) return;
            OnceLaidOut(list, () =>
            {
                if (picked.panel != null && picked.parent != null && list.Contains(picked) && list.contentViewport.layout.height > 0) list.ScrollTo(picked);
            }, 60);
        }

        private void ShowList(bool dungeons)
        {
            choosingDungeons = dungeons;
            combatTabs.style.display = DisplayStyle.Flex;
            combatView.style.display = dungeons ? DisplayStyle.None : DisplayStyle.Flex;
            dungeonView.style.display = dungeons ? DisplayStyle.Flex : DisplayStyle.None;
            combatTabButton.EnableInClassList("combat-panel-tab--active", !dungeons);
            dungeonTabButton.EnableInClassList("combat-panel-tab--active", dungeons);
        }

        private void OpenList(bool dungeons)
        {
            if (combat != null) PlaceChoice();
            if (!ChoiceOnStage) encounterModal.style.display = DisplayStyle.Flex;
            ResetStartProblem();
            ShowList(dungeons);
            RefreshState();
        }

        // The reason a fight did not start (no weapon, level too low) is said right above the lists.
        private void ResetStartProblem()
        {
            startProblem = false;
            if (encounterModal.Q(className: "encounter-modal__subtitle") is not Label subtitle) return;
            subtitle.text = PickHint;
            subtitle.style.color = StyleKeyword.Null;
        }

        private void ShowStartProblem()
        {
            if (string.IsNullOrEmpty(combat?.LastMessage)) return;
            startProblem = true;
            if (ChoiceOnStage) { PlaceChoice(); return; }
            if (encounterModal.Q(className: "encounter-modal__subtitle") is not Label subtitle) return;
            subtitle.text = combat.LastMessage;
            subtitle.style.color = ProblemColor;
        }
    }
}
