using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands under the gear: everything about how the player fights. Defense and what protects them, the special attacks, the stance and Mastery.
    /// The buttons that are needed now and then are folded away behind "More".
    /// </summary>
    public sealed partial class CombatPanel
    {
        private VisualElement gearPair, gearRow, gearMore;
        private Button moreButton;
        private Label wornSet;
        private VisualElement guardRow;
        private bool? gearFootOnBoard;

        /// <summary>The row under the gear for Defense (made by the screen, which knows its level) and what protects the player. Not on a phone.</summary>
        public VisualElement GuardRow => guardRow;

        private void BuildGearFoot()
        {
            var gear = combatEquipmentSlots.parent;
            // The boxes stand in the layout file: the screen puts its buttons in before this panel is made.
            wornSet = gear.Q<Label>("combat-worn-set");
            (gearPair, gearRow, gearMore) = (gear.Q("combat-gear-pair"), gear.Q("combat-gear-row"), gear.Q("combat-gear-more"));
            gear.Q("combat-gear-more-button")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            moreButton = new Button(() => SetGearMore(!gearMore.ClassListContains("combat-gear-more--open"))) { name = "combat-gear-more-button", tooltip = "Gear sets, all bonuses, and better gear for every skill" };
            moreButton.AddToClassList("button");
            moreButton.AddToClassList("gear-bonus-button");
            gearPair.Add(moreButton);
            SetGearMore(false);
            guardRow = gear.Q("combat-guard") ?? new VisualElement { name = "combat-guard" };
            guardRow.AddToClassList("combat-guard");
            BuildTypes();
        }

        private void SetGearMore(bool open)
        {
            gearMore.EnableInClassList("combat-gear-more--open", open);
            moreButton.text = open ? "Less" : "More";
        }

        /// <summary>The sheet with what there is to know about the enemy.</summary>
        private VisualElement EnemyFacts
        {
            get
            {
                VisualElement facts = enemyStatRows;
                while (facts != null && !facts.ClassListContains("combat-enemy-sheet")) facts = facts.parent;
                return facts;
            }
        }

        private void FactsChanged(GeometryChangedEvent e) { if (isBossShown) SizeFigures(playerPortrait.parent.layout); }

        /// <summary>What there is to know about the enemy. On the computer it stands under its health, in the painting; a phone has a column for it.</summary>
        private void PlaceEnemyFacts()
        {
            VisualElement scene = playerPortrait.parent, facts = EnemyFacts;
            var home = OnPhone() ? scene.parent : scene;
            scene.parent.pickingMode = PickingMode.Ignore; // it reaches up to the health of both
            if (facts == null || facts.parent == home) return;
            home.Add(facts);
            facts.UnregisterCallback<GeometryChangedEvent>(FactsChanged);
            facts.RegisterCallback<GeometryChangedEvent>(FactsChanged);
        }

        /// <summary>On a computer the board is the same while a fight is chosen and during it, so nothing is looked for twice. On a phone the stance, the protection
        /// and the special attacks stand around the scene.</summary>
        private void PlaceGearFoot(bool onBoard)
        {
            var specials = effects.Specials.Root;
            var board = gearPair.parent;
            if (onBoard)
            {
                board.Insert(board.IndexOf(gearPair), guardRow);
                guardRow.Add(stageBlock);
                board.Insert(board.IndexOf(gearPair), typePicker);
                board.Insert(board.IndexOf(gearPair), gearRow);
                gearRow.Add(specials);
                gearRow.Add(stanceButton);
            }
            else
            {
                encounterOpenButton.parent.Insert(0, stageBlock);
                encounterOpenButton.parent.Add(stanceButton);
                playerPortrait.parent.Add(specials);
                board.Insert(board.IndexOf(gearPair) + 1, gearRow);
                board.Insert(board.IndexOf(gearRow) + 1, typePicker);
                guardRow.RemoveFromHierarchy();
            }
            gearPair.Add(moreButton);
        }
    }
}
