using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>How the screens respond to the player: help texts on hover, movement and small sounds, for every screen at once.</summary>
    public partial class MainScreenController
    {
        private HoverBox hoverBox;
        private VisualElement feelRoot;

        private void SetupFeel(VisualElement root)
        {
            if (feelRoot == root) return;
            feelRoot = root;
            hoverBox = new HoverBox(root, IsItemOrSkillBoxOpen);
        }

        private bool IsItemOrSkillBoxOpen() =>
            equipmentTooltip?.style.display == DisplayStyle.Flex || skillHoverTooltip?.style.display == DisplayStyle.Flex;
    }
}
