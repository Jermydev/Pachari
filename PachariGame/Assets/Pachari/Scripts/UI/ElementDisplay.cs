using System;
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

        /// <summary>
        /// Does something once what was just opened has its place on the screen, such as scrolling to it. A picture does what is due before it lays
        /// out the page, so after a slow one, as when a large page opens, the time was over and the place not known yet. The second step comes a
        /// picture later, however long the first one took.
        /// </summary>
        internal static void OnceLaidOut(VisualElement opened, Action then, long milliseconds = 30) =>
            opened?.schedule.Execute(() => opened.schedule.Execute(then)).StartingIn(milliseconds);
    }
}
