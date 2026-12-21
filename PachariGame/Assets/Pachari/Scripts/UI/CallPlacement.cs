using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Where the calls of friends (a raid, a dungeon, a trade) hang. All places in panel pixels.</summary>
    public static class CallPlacement
    {
        public const float Gap = 8f;
        /// <summary>As .party-call in Party.uss: a call is placed before it has been drawn once.</summary>
        public const float Width = 430f;

        /// <summary>
        /// Under the Party button, so it is clear what it is about. On the Party page the tabs Raids and Dungeons and the bosses
        /// are there: then over the column of rewards, where nothing is to be pressed, and never wider than that column.
        /// </summary>
        /// <param name="rewards">The column of rewards of the Party page, or an empty box while it is not shown. Before it was drawn once its numbers are NaN.</param>
        /// <returns>The call's top left corner and width; its height comes from its words.</returns>
        public static Rect Place(Rect button, Rect rewards)
        {
            if (!(rewards.width >= 1f)) return new Rect(button.xMin, button.yMax + Gap, Width, 0f);
            float width = Mathf.Min(Width, rewards.width);
            return new Rect(rewards.xMax - width, rewards.yMin, width, 0f);
        }
    }
}
