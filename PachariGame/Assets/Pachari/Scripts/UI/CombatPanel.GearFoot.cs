using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands under the gear. While a fight is chosen that is everything about how the player fights: the stance, Mastery, what protects them and the
    /// special attacks. In a fight the stance, the protection and the special attacks go back to their places around the scene. The buttons that are needed
    /// now and then are folded away behind "More".
    /// </summary>
    public sealed partial class CombatPanel
    {
        private VisualElement gearPair, gearRow, gearMore;
        private Button moreButton;
        private Label wornSet;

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
            BuildTypes();
        }

        private void SetGearMore(bool open)
        {
            gearMore.EnableInClassList("combat-gear-more--open", open);
            moreButton.text = open ? "Less" : "More";
        }

        /// <summary>What there is to know about the enemy. On the computer it stands under its health, in the painting; a phone has a column for it.</summary>
        private void PlaceEnemyFacts()
        {
            VisualElement scene = playerPortrait.parent, facts = enemyStatRows;
            while (facts != null && !facts.ClassListContains("combat-enemy-sheet")) facts = facts.parent;
            var home = OnPhone() ? scene.parent : scene;
            scene.parent.pickingMode = PickingMode.Ignore; // it reaches up to the health of both
            if (facts != null && facts.parent != home) home.Add(facts);
        }

        private void PlaceGearFoot(bool choosing)
        {
            var specials = effects.Specials.Root;
            if (choosing)
            {
                gearPair.Insert(0, stanceButton);
                gearRow.Add(specials);
                gearRow.Add(moreButton);
                gearPair.parent.Insert(gearPair.parent.IndexOf(gearRow), stageBlock);
            }
            else
            {
                // On the computer the protection stays on the board with the gear: a phone has no room for it there.
                if (OnPhone()) encounterOpenButton.parent.Insert(0, stageBlock);
                else gearPair.parent.Insert(gearPair.parent.IndexOf(gearPair), stageBlock);
                encounterOpenButton.parent.Add(stanceButton);
                playerPortrait.parent.Add(specials);
                gearPair.Add(moreButton);
            }
        }
    }
}
