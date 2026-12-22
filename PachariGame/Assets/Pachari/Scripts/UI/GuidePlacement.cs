using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Which side of the thing a tip is about its box goes to.</summary>
    public enum GuideSide { Right, Left, Below, Above }

    /// <summary>
    /// Finds the place for a tip's box: beside the thing it is about, on the screen, and never over the things that have to stay
    /// readable (page titles, buttons). The arrow only shows where it really points at the thing.
    /// </summary>
    public static class GuidePlacement
    {
        public const float Gap = 14f, Edge = 8f, ArrowEdge = 16f;
        public const float LineGap = 4f;
        private const float SlideStep = 8f, WideStep = 24f;

        public struct Spot
        {
            public Rect Box;
            public GuideSide Side;
            /// <summary>Where along the box the arrow sits; null when the box had to move too far for one.</summary>
            public float? Arrow;
        }

        /// <param name="sides">The sides that make sense, the best one first.</param>
        public static Spot Place(Rect target, Vector2 size, Vector2 screen, IReadOnlyList<GuideSide> sides, IReadOnlyList<Rect> keepClear) =>
            PlaceFree(target, size, screen, sides, keepClear) ?? At(Inside(Beside(target, size, sides[0]), screen), sides[0], target);

        /// <summary>The same, but null when the box would lie on something wherever it stands.</summary>
        public static Spot? PlaceFree(Rect target, Vector2 size, Vector2 screen, IReadOnlyList<GuideSide> sides, IReadOnlyList<Rect> keepClear)
        {
            if (FreeBeside(target, size, screen, sides, keepClear) is { } free) return free;
            // Nothing is free as it is: along the first side, the nearest free place up or down.
            var first = Inside(Beside(target, size, sides[0]), screen);
            for (float move = SlideStep; move < screen.y; move += SlideStep)
                foreach (float by in new[] { move, -move })
                {
                    var box = new Rect(first.x, first.y + by, size.x, size.y);
                    if (box.y >= Edge && box.yMax <= screen.y - Edge && IsFree(box, target, keepClear)) return At(box, sides[0], target);
                }
            return NearestFree(first, target, screen, keepClear) is { } far ? At(far, sides[0], target) : null;
        }

        // Anywhere on the screen, as near as there is room.
        private static Rect? NearestFree(Rect from, Rect target, Vector2 screen, IReadOnlyList<Rect> keepClear)
        {
            Rect? best = null;
            float least = float.MaxValue;
            for (float x = Edge; x <= screen.x - Edge - from.width; x += WideStep)
                for (float y = Edge; y <= screen.y - Edge - from.height; y += WideStep)
                {
                    float far = (new Vector2(x, y) - from.position).sqrMagnitude;
                    var box = new Rect(x, y, from.width, from.height);
                    if (far >= least || !IsFree(box, target, keepClear)) continue;
                    (best, least) = (box, far);
                }
            return best;
        }

        /// <summary>The first of these sides where the box hides nothing; null when there is none.</summary>
        public static Spot? FreeBeside(Rect target, Vector2 size, Vector2 screen, IReadOnlyList<GuideSide> sides, IReadOnlyList<Rect> keepClear)
        {
            foreach (var side in sides)
            {
                var box = Beside(target, size, side);
                if (!IsOnScreen(box, side, screen)) continue;
                box = Inside(box, screen);
                if (IsFree(box, target, keepClear)) return At(box, side, target);
            }
            return null;
        }

        /// <summary>How low a line at the top starts, so that it lies under every box that is in its way.</summary>
        public static float LineTop(Rect line, IReadOnlyList<Rect> boxes)
        {
            for (int again = 0; again < boxes.Count; again++)
                foreach (var box in boxes)
                    if (box.Overlaps(line)) line.y = box.yMax + LineGap;
            return line.y;
        }

        private static Rect Beside(Rect target, Vector2 size, GuideSide side) => side switch
        {
            GuideSide.Right => new Rect(target.xMax + Gap, target.center.y - size.y / 2, size.x, size.y),
            GuideSide.Left => new Rect(target.x - Gap - size.x, target.center.y - size.y / 2, size.x, size.y),
            GuideSide.Above => new Rect(target.center.x - size.x / 2, target.y - Gap - size.y, size.x, size.y),
            _ => new Rect(target.center.x - size.x / 2, target.yMax + Gap, size.x, size.y),
        };

        // Only the way it goes from the thing has to fit: along it the box can be nudged.
        private static bool IsOnScreen(Rect box, GuideSide side, Vector2 screen) => side is GuideSide.Right or GuideSide.Left
            ? box.x >= Edge && box.xMax <= screen.x - Edge : box.y >= Edge && box.yMax <= screen.y - Edge;

        private static Rect Inside(Rect box, Vector2 screen) => new(
            Mathf.Clamp(box.x, Edge, Mathf.Max(Edge, screen.x - box.width - Edge)), Mathf.Clamp(box.y, Edge, Mathf.Max(Edge, screen.y - box.height - Edge)), box.width, box.height);

        private static bool IsFree(Rect box, Rect target, IReadOnlyList<Rect> keepClear)
        {
            if (box.Overlaps(target)) return false;
            foreach (var other in keepClear) if (box.Overlaps(other)) return false;
            return true;
        }

        private static Spot At(Rect box, GuideSide side, Rect target)
        {
            float apart = side switch
            {
                GuideSide.Right => box.x - target.xMax,
                GuideSide.Left => target.x - box.xMax,
                GuideSide.Above => target.y - box.yMax,
                _ => box.y - target.yMax,
            };
            if (apart > Gap * 2f) return new Spot { Box = box, Side = side }; // it would point at whatever lies between them
            bool upright = side is GuideSide.Right or GuideSide.Left;
            float along = upright ? target.center.y - box.y : target.center.x - box.x, length = upright ? box.height : box.width;
            return new Spot { Box = box, Side = side, Arrow = along >= ArrowEdge && along <= length - ArrowEdge ? along : null };
        }
    }
}
