using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// Where a page of a long text may begin when it is turned: at a paragraph, or at least at a line. Otherwise the upper edge of the window
    /// goes right through a line, and only the lower half of its letters can be seen.
    /// </summary>
    internal static class PageBreaks
    {
        private const float Same = .5f; // the layout rounds

        /// <summary>The last beginning of a paragraph between two places; without one the last beginning of a line, and without that the lower place itself.</summary>
        public static float Before(IReadOnlyList<(float top, float height, int lines)> text, float least, float most)
        {
            float paragraph = float.MinValue, line = float.MinValue;
            foreach (var (top, height, lines) in text)
                for (int i = 0; i < lines; i++)
                {
                    float at = top + height * i / lines;
                    if (at < least || at > most + Same) continue;
                    line = Mathf.Max(line, at);
                    if (i == 0) paragraph = Mathf.Max(paragraph, at);
                }
            return paragraph > float.MinValue ? paragraph : line > float.MinValue ? line : most;
        }

        /// <summary>The first beginning of a line from this place on; the place itself when no line follows.</summary>
        public static float After(IReadOnlyList<(float top, float height, int lines)> text, float place)
        {
            float next = float.MaxValue;
            foreach (var (top, height, lines) in text)
                for (int i = 0; i < lines; i++)
                    if (top + height * i / lines is var at && at >= place - Same) next = Mathf.Min(next, at);
            return next < float.MaxValue ? Mathf.Max(place, next) : place;
        }
    }
}
