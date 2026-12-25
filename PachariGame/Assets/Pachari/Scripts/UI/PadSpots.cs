using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Where the controller goes from one thing on the screen to the next: plain geometry, so it can be tested.</summary>
    public static class PadSpots
    {
        // Going sideways is worth three times going straight on, so a column or a row is followed to its end.
        private const float AcrossWeight = 3f, MiddleWeight = 0.2f, MostAside = 600f, Slanting = 400f, OffTheLine = 100f;

        /// <summary>Added for the lesser spots (names of items between the buttons) except on the way up: a page is run down from button to button, and still nothing is out of reach.</summary>
        public const float ByTheWay = 120f;
        /// <summary>Added for the buttons of a small box that floats over the page: they win against what lies right under them, or nobody would get there.</summary>
        public const float OnTop = -60f;
        /// <summary>Added for what is outside the list the player is in, so a list is followed to its end before the way leads out of it.</summary>
        public const float OutOfTheList = 120f;
        /// <summary>Added for what another list has scrolled away: one goes into a list where it can be seen, and on from there.</summary>
        public const float OutOfSight = 300f;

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
            return Mathf.Max(0f, gap) + slanting + (across > 0f ? OffTheLine : 0f) + across * AcrossWeight + Mathf.Min(middles, 600f) * MiddleWeight;
        }

        private static bool Holds(Rect outer, Rect inner) =>
            outer.xMin <= inner.xMin + 1f && outer.xMax >= inner.xMax - 1f && outer.yMin <= inner.yMin + 1f && outer.yMax >= inner.yMax - 1f;

        /// <summary>The spots in that direction, nearest first, as places in the list. Some can count as further away than they are.</summary>
        public static List<int> Ahead(Rect from, IReadOnlyList<Rect> spots, Vector2 way, Func<int, float> further = null)
        {
            var found = new List<(float far, int at)>();
            for (int i = 0; i < spots.Count; i++)
            {
                float far = Distance(from, spots[i], way);
                if (further != null && !float.IsInfinity(far)) far += further(i);
                if (!float.IsInfinity(far)) found.Add((far, i));
            }
            found.Sort((a, b) => a.far != b.far ? a.far.CompareTo(b.far) : a.at.CompareTo(b.at));
            return found.ConvertAll(f => f.at);
        }

        /// <summary>Something scrolled out of view in another list counts as sitting at that list's edge, not under what lies there.</summary>
        public static Rect AtEdge(Rect spot, Rect window)
        {
            // All of it inside, where there is room: half over the edge it would lie beside a button right below the list, and not above it.
            float wide = Mathf.Min(spot.width, window.width) / 2f, high = Mathf.Min(spot.height, window.height) / 2f;
            float x = Mathf.Clamp(spot.center.x, window.xMin + wide, window.xMax - wide), y = Mathf.Clamp(spot.center.y, window.yMin + high, window.yMax - high);
            return new Rect(x - spot.width / 2f, y - spot.height / 2f, spot.width, spot.height);
        }
    }
}
