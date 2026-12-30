using System.Linq;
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
        private const string PickHint = "Pick a place, then an enemy. A dungeon has several fights and a chest at the end.";
        private static readonly Color ProblemColor = new(1f, 0.53f, 0.47f);

        private enum FightList { Places, Enemies, Dungeons }

        private VisualElement choice;
        private Label choiceNote, choiceNoArmour;
        private FightList shownList;     // what was open last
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
            choiceNote = new Label { name = "combat-choice-note" };
            choiceNote.AddToClassList("combat-choice__note");
            choice.Add(choiceNote);
            choiceNoArmour = new Label { name = "combat-no-armour" };
            choiceNoArmour.AddToClassList("combat-choice__no-armour");
            choice.Add(choiceNoArmour);
            var scene = playerPortrait.parent;
            scene.parent.Insert(scene.parent.IndexOf(scene), choice);
        }

        // The phone has no room for the lists beside the gear: there they stay in the window.
        // The one word for a level that is still missing, the same on every page of the computer.
        private string GateWord => OnPhone() ? "Needs" : "Requires";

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
            PlaceEnemyFacts();
            PlaceCard();
            PlaceDungeons();
            bool onBoard = !OnPhone();
            if (gearFootOnBoard != onBoard) { gearFootOnBoard = onBoard; PlaceGearFoot(onBoard); }
            combatStage.EnableInClassList("combat-stage--choosing", onStage);
            if (onStage != ChoiceOnStage)
            {
                var home = onStage ? choice : encounterCloseButton.parent.parent;
                home.Add(combatView);
                home.Add(dungeonView);
                // On the computer the close button lies on the painting, on a phone it has a line of its own above it.
                if (OnPhone()) encounterCloseButton.parent.SendToBack(); else encounterCloseButton.parent.BringToFront();
                combatView.style.backgroundImage = onStage || database.CombatBackdrop == null ? StyleKeyword.Null : new StyleBackground(database.CombatBackdrop);
                startProblem = false;
                if (onStage)
                {
                    HideEncounters();
                    GoToLastFight();
                }
            }
            // The place that is open may be closed for the class that was chosen now.
            if (shownList == FightList.Enemies && ShownArea is { } area && !IsOpen(area) && !lookedUp) ShowList(FightList.Places);
            if (!onStage) return;
            choiceNoArmour.text = combat.NoArmourNote(selectedCombatSkill);
            choiceNoArmour.style.display = choiceNoArmour.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            choiceNote.text = string.IsNullOrEmpty(combat.LastMessage) || combat.LastMessage == CombatManager.NothingYet ? "" : combat.LastMessage;
            choiceNote.style.display = choiceNote.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            choiceNote.style.color = startProblem ? ProblemColor : StyleKeyword.Null;
        }

        private bool lookedUp; // a closed place that the search or a quest led to is shown all the same

        /// <summary>Where the player left off: at the enemy or the dungeon fought last, else at the places.</summary>
        private void GoToLastFight()
        {
            var (_, enemy, dungeon) = combat.LastFight;
            lookedUp = false;
            int area = enemy == null ? -1 : areas.FindIndex(a => a.Enemies.Contains(enemy)), run = dungeon == null ? -1 : dungeonChoices.IndexOf(dungeon);
            if (run >= 0) SelectDungeon(run);
            if (area >= 0)
            {
                chosenEnemy = enemy;
                SelectArea(area);
            }
            ShowList(run >= 0 ? FightList.Dungeons : area >= 0 ? FightList.Enemies : FightList.Places);
        }

        /// <summary>B on the controller and Escape: from the enemies or the dungeons back to the places. False when those are open already.</summary>
        public bool GoBackToPlaces()
        {
            if (shownList == FightList.Places || !IsWindowOpen && !(ChoiceOnStage && IsStageShown)) return false;
            OpenList(FightList.Places);
            return true;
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

        private void ShowList(FightList list)
        {
            shownList = list;
            SetDisplay(combatView, list != FightList.Dungeons);
            SetDisplay(dungeonView, list == FightList.Dungeons);
            SetDisplay(placesView, list == FightList.Places);
            SetDisplay(enemiesView, list == FightList.Enemies);
            if (dungeonChoices.Count > 0) ShowDungeonScene();
        }

        private void OpenList(FightList list)
        {
            if (combat != null) PlaceChoice();
            if (!ChoiceOnStage) encounterModal.style.display = DisplayStyle.Flex;
            ResetStartProblem();
            ShowList(list);
            if (list == FightList.Enemies) placeAhead.Ask(ShownArea);
            else if (list == FightList.Dungeons && dungeonChoices.Count > 0) placeAhead.Ask(dungeonChoices[selectedDungeon]);
            RefreshState();
        }

        private void OpenArea(int index)
        {
            lookedUp = false;
            SelectArea(index);
            OpenList(FightList.Enemies);
        }

        private void SelectArea(int index)
        {
            if (index < 0 || index >= areas.Count) return;
            selectedAreaIndex = index;
            BuildRows();
        }

        // The reason a fight did not start (no weapon, level too low) is said right above the lists.
        private void ResetStartProblem()
        {
            startProblem = false;
            if (encounterModal.Q(className: "encounter-modal__subtitle") is not Label subtitle) return;
            subtitle.text = PickHint;
            subtitle.RemoveFromClassList("encounter-modal__subtitle--problem");
            subtitle.style.color = StyleKeyword.Null;
        }

        private void ShowStartProblem()
        {
            if (string.IsNullOrEmpty(combat?.LastMessage)) return;
            startProblem = true;
            if (ChoiceOnStage) { PlaceChoice(); return; }
            if (encounterModal.Q(className: "encounter-modal__subtitle") is not Label subtitle) return;
            subtitle.text = combat.LastMessage;
            subtitle.AddToClassList("encounter-modal__subtitle--problem");
            subtitle.style.color = ProblemColor;
        }
    }
}
