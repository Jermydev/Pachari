using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Shows and hides a part of a page, the same way for every view: "using static" brings it in.</summary>
    internal static class ElementDisplay
    {
        /// <summary>Only a real change is written, because each one makes the panel lay itself out again. A part the page does not have is left out.</summary>
        internal static void SetDisplay(VisualElement element, bool shown)
        {
            if (element == null) return;
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display) element.style.display = display;
        }
    }
}
