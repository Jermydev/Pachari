using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A health bar with a mage's magic barrier on it: the blue part right of the health. The bar is as long as both when
    /// they are full, so a hit is seen to take the blue first. Without a barrier it is a plain health bar.
    /// </summary>
    public sealed class BarrierBar
    {
        private readonly VisualElement health, barrier, mark;

        /// <param name="health">The fill that is there already.</param>
        /// <param name="fillClass">Its class, so that the blue part lies the same way.</param>
        /// <param name="mark">A line at a number of health points, such as the potion mark.</param>
        public BarrierBar(VisualElement health, string fillClass, VisualElement mark = null)
        {
            this.health = health;
            this.mark = mark;
            barrier = new VisualElement { name = "barrier-fill", pickingMode = PickingMode.Ignore };
            barrier.AddToClassList(fillClass);
            barrier.AddToClassList("barrier-fill");
            health.parent.Insert(health.parent.IndexOf(health) + 1, barrier);
        }

        public void Set(int healthNow, int maximumHealth, int barrierNow, int maximumBarrier, int markAt = 0)
        {
            float whole = Mathf.Max(1, maximumHealth + maximumBarrier);
            float healthPart = Mathf.Clamp01(healthNow / whole);
            health.style.width = Length.Percent(100f * healthPart);
            barrier.style.display = maximumBarrier > 0 && barrierNow > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            barrier.style.left = Length.Percent(100f * healthPart);
            barrier.style.width = Length.Percent(100f * Mathf.Clamp01(barrierNow / whole));
            if (mark != null) mark.style.left = Length.Percent(100f * markAt / whole);
        }

        /// <summary>The barrier in words for the bar's tooltip, with a space after it; empty without one.</summary>
        public static string Text(int barrierNow, int maximumBarrier) =>
            maximumBarrier <= 0 ? "" : $"Magic barrier: {barrierNow:N0} of {maximumBarrier:N0}. It takes damage before your health does. ";
    }
}
