using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Where the item card stands: beside what it explains, never over it if there is any room, and always wholly on the screen.</summary>
    public static class ItemCardPlace
    {
        public const float Edge = 8f;
        private const float Gap = 10f, MouseGap = 18f;

        /// <summary>To the right of the item, else to its left. For something as wide as the page, above or below it.</summary>
        public static Vector2 Beside(Rect item, Vector2 card, Vector2 screen)
        {
            float x = item.xMax + Gap, y = item.yMin;
            if (x + card.x > screen.x - Edge) x = item.xMin - card.x - Gap;
            if (x < Edge)
            {
                x = item.xMin;
                float above = item.yMin - Edge, below = screen.y - item.yMax - Edge;
                bool goesAbove = above >= card.y + 4f || below < card.y + 4f && above > below;
                y = goesAbove ? item.yMin - card.y - 5f : item.yMax + 5f;
            }
            return OnScreen(x, y, card, screen);
        }

        /// <summary>Beside the mouse. It goes to the other side only when there is no room left, and up the screen no further than it must.</summary>
        /// <param name="left">On which side it stands; kept by the caller so the card does not jump back and forth.</param>
        public static Vector2 BesideMouse(Vector2 mouse, Vector2 card, Vector2 screen, ref bool left)
        {
            bool fitsRight = mouse.x + MouseGap + card.x <= screen.x - Edge, fitsLeft = mouse.x - MouseGap - card.x >= Edge;
            if (!left && !fitsRight && fitsLeft) left = true;
            else if (left && !fitsLeft) left = false;
            return OnScreen(left ? mouse.x - MouseGap - card.x : mouse.x + MouseGap, mouse.y + 16f, card, screen);
        }

        /// <summary>Inside a window: under the thing, or beside it when there is no room below. It never lies over the thing itself.</summary>
        public static Vector2 Under(Rect thing, Vector2 card, Rect window)
        {
            float x = thing.center.x - card.x / 2f, y = thing.yMax + 4f;
            if (y + card.y > window.yMax - Edge)
            {
                x = thing.xMax + Gap;
                if (x + card.x > window.xMax - Edge) x = thing.xMin - card.x - Gap;
                y = thing.yMin;
            }
            return new Vector2(
                Mathf.Round(Mathf.Clamp(x, window.xMin + Edge, Mathf.Max(window.xMin + Edge, window.xMax - card.x - Edge))),
                Mathf.Round(Mathf.Clamp(y, window.yMin + Edge, Mathf.Max(window.yMin + Edge, window.yMax - card.y - Edge))));
        }

        private static Vector2 OnScreen(float x, float y, Vector2 card, Vector2 screen) => new(
            Mathf.Round(Mathf.Clamp(x, Edge, Mathf.Max(Edge, screen.x - card.x - Edge))),
            Mathf.Round(Mathf.Clamp(y, Edge, Mathf.Max(Edge, screen.y - card.y - Edge))));
    }
}
