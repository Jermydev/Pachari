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
        /// Under the Party button, so it is clear what it is about. On the Party page the tabs Raids and Dungeons are there: then below
        /// the tabs at the right end of the page, over the rewards, where nothing is to be pressed.
        /// </summary>
        /// <param name="tabs">The two tabs, or an empty box while they are not shown.</param>
        /// <param name="page">The Party page.</param>
        public static Vector2 Place(Rect button, Rect tabs, Rect page) =>
            tabs.width > 1f ? new Vector2(page.xMax - Gap - Width, tabs.yMax + Gap) : new Vector2(button.xMin, button.yMax + Gap);
    }
}
