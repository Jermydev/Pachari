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
            // The screen can be set up again on the same root.
            foreach (string old in new[] { "combat-gear-pair", "combat-gear-row", "combat-gear-more", "combat-worn-set" }) gear.Q(old)?.RemoveFromHierarchy();
            gear.Add(wornSet = new Label { name = "combat-worn-set" });
            wornSet.AddToClassList("combat-worn-set");
            gear.Add(gearPair = Box("gear-bonus-pair"));
            gear.Add(gearRow = Box("combat-gear-row"));
            gear.Add(gearMore = Box("combat-gear-more"));
            (gearPair.name, gearRow.name, gearMore.name) = ("combat-gear-pair", "combat-gear-row", "combat-gear-more");
            moreButton = new Button(() => SetGearMore(!gearMore.ClassListContains("combat-gear-more--open"))) { name = "combat-gear-more-button", tooltip = "Gear sets, all bonuses, and better gear for every skill" };
            moreButton.AddToClassList("button");
            moreButton.AddToClassList("gear-bonus-button");
            gearPair.Add(moreButton);
            SetGearMore(false);
        }

        private void SetGearMore(bool open)
        {
            gearMore.EnableInClassList("combat-gear-more--open", open);
            moreButton.text = open ? "Less" : "More";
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
                encounterOpenButton.parent.Insert(0, stageBlock);
                encounterOpenButton.parent.Add(stanceButton);
                playerPortrait.parent.Add(specials);
                gearPair.Add(moreButton);
            }
        }
    }
}
