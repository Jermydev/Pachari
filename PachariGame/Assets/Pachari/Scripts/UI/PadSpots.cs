using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Where the controller goes from one thing on the screen to the next: plain geometry, so it can be tested.</summary>
    public static class PadSpots
    {
        // Going sideways is worth three times going straight on, so a column or a row is followed to its end.
        private const float AcrossWeight = 3f, MiddleWeight = 0.2f, MostAside = 500f, ByTheWay = 300f, Slanting = 400f;

        /// <summary>
        /// How far a spot is from here in a direction (right is x +1, down is y +1). Infinity if it is not that way at all.
        /// </summary>
        public static float Distance(Rect from, Rect to, Vector2 way)
        {
            bool sideways = Mathf.Abs(way.x) > Mathf.Abs(way.y);
            float sign = Mathf.Sign(sideways ? way.x : way.y);
            var (fromLow, fromHigh, toLow, toHigh) = sideways ? (from.xMin, from.xMax, to.xMin, to.xMax) : (from.yMin, from.yMax, to.yMin, to.yMax);
            float ahead = sign * ((toLow + toHigh) - (fromLow + fromHigh)) / 2f;
            if (ahead < 2f) return float.PositiveInfinity;
            float gap = sign > 0 ? toLow - fromHigh : fromLow - toHigh;
            // Next to each other and only slightly lower is not "down", unless one sits inside the other (a button on a card).
            bool inside = Holds(from, to) || Holds(to, from);
            if (!inside && gap < -0.5f * Mathf.Min(fromHigh - fromLow, toHigh - toLow)) return float.PositiveInfinity;
            var (aLow, aHigh, bLow, bHigh) = sideways ? (from.yMin, from.yMax, to.yMin, to.yMax) : (from.xMin, from.xMax, to.xMin, to.xMax);
            float across = Mathf.Max(0f, Mathf.Max(aLow - bHigh, bLow - aHigh));
            // Straight down from a button on the right must not end in the list on the left; better to stay.
            if (!sideways && across > Mathf.Max(MostAside, 3f * gap)) return float.PositiveInfinity;
            // It stands below me and only reaches a little further: that is hardly "to the right", so what really lies there comes first.
            float slanting = !inside && gap < -2f && across > 0f ? Slanting : 0f;
            float middles = Mathf.Abs((aLow + aHigh) - (bLow + bHigh)) / 2f;
            return Mathf.Max(0f, gap) + slanting + across * AcrossWeight + Mathf.Min(middles, 600f) * MiddleWeight;
        }

        private static bool Holds(Rect outer, Rect inner) =>
            outer.xMin <= inner.xMin + 1f && outer.xMax >= inner.xMax - 1f && outer.yMin <= inner.yMin + 1f && outer.yMax >= inner.yMax - 1f;

        /// <summary>
        /// The spots in that direction, nearest first, as places in the list. The lesser ones (names of items between the buttons)
        /// count as further away except on the way up, so a page is still run down from button to button and nothing is out of reach.
        /// </summary>
        public static List<int> Ahead(Rect from, IReadOnlyList<Rect> spots, Vector2 way, Predicate<int> lesser = null)
        {
            var found = new List<(float far, int at)>();
            for (int i = 0; i < spots.Count; i++)
            {
                float far = Distance(from, spots[i], way);
                if (lesser != null && way.y >= 0f && lesser(i)) far += ByTheWay;
                if (!float.IsInfinity(far)) found.Add((far, i));
            }
            found.Sort((a, b) => a.far != b.far ? a.far.CompareTo(b.far) : a.at.CompareTo(b.at));
            return found.ConvertAll(f => f.at);
        }

        /// <summary>Something scrolled out of view in another list counts as sitting at that list's edge, not under what lies there.</summary>
        public static Rect AtEdge(Rect spot, Rect window)
        {
            float x = Mathf.Clamp(spot.center.x, window.xMin, window.xMax), y = Mathf.Clamp(spot.center.y, window.yMin, window.yMax);
            return new Rect(x - spot.width / 2f, y - spot.height / 2f, spot.width, spot.height);
        }
    }
}
