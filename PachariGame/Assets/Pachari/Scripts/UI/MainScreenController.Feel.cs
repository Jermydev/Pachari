using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>How the screens respond to the player: help texts on hover, movement and small sounds, for every screen at once.</summary>
    public partial class MainScreenController
    {
        private HoverBox hoverBox;
        private UiFeel feel;
        private VisualElement feelRoot;

        private void SetupFeel(VisualElement root)
        {
            if (feelRoot != root)
            {
                feelRoot = root;
                hoverBox = new HoverBox(root, IsItemOrSkillBoxOpen);
                feel = new UiFeel(root);
                // Windows sit at the top, menus on the main screen, and the screens themselves in its body.
                feel.Watch(root);
                feel.Watch(root.Q("root"));
                feel.Watch(mainScreen);
                feel.Watch(mainScreen?.Q(className: "body"));
                feel.Clicked += OnAnythingClicked;
            }
            GameSettings.ScreenEffectsChanged -= ApplyScreenEffects;
            GameSettings.ScreenEffectsChanged += ApplyScreenEffects;
            ApplyScreenEffects();
        }

        private void ApplyScreenEffects()
        {
            if (feel != null) feel.Moving = GameSettings.ScreenEffects;
        }

        private void ClearFeelHooks() => GameSettings.ScreenEffectsChanged -= ApplyScreenEffects;

        private void OnAnythingClicked(ClickKind kind, VisualElement target)
        {
            // Going from one skill to another keeps the same screen open, so its contents fade in instead.
            if (kind == ClickKind.Card && target.ClassListContains("skill-row") && !target.ClassListContains("nav-tile")) feel.Soften(skillDetail);
        }

        private bool IsItemOrSkillBoxOpen() =>
            equipmentTooltip?.style.display == DisplayStyle.Flex || skillHoverTooltip?.style.display == DisplayStyle.Flex;
    }
}
