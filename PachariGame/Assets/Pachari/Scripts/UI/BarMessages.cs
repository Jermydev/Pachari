using System;
using System.Collections.Generic;

namespace Pachari.UI
{
    /// <summary>
    /// Shares the bottom bar between what the character is doing, at the left, and the small messages, at the right. One message
    /// always has room: a long text at the left wraps before that, whether a message is there or not, so it never jumps when
    /// messages come and go. All widths in panel pixels.
    /// </summary>
    public static class BarMessages
    {
        public const int Most = 3;
        /// <summary>The room a message with a long name needs, the free space between two things, and the words "and 12 more".</summary>
        public const float Message = 344f, Gap = 6f, More = 92f;
        private const float ShortestText = 200f; // on a bar too narrow for both

        /// <summary>How wide the text at the left may get before it wraps.</summary>
        public static float TextRoom(float bar) => Math.Max(ShortestText, bar - Message - More - 2 * Gap);

        /// <summary>What a text of this length, if it stood on one line, leaves for the messages.</summary>
        public static float MessageRoom(float bar, float text) => Math.Max(0f, bar - Math.Min(text, TextRoom(bar)) - Gap);

        /// <summary>How many messages are shown: the newest ones that fit in one line, at least one, at most three.</summary>
        public static int Fitting(IReadOnlyList<float> newestFirst, float room)
        {
            int most = Math.Min(newestFirst.Count, Most), fits = Math.Min(1, most);
            float used = fits == 0 ? 0f : newestFirst[0] + Gap;
            for (; fits < most; fits++)
            {
                used += newestFirst[fits] + Gap;
                if (used + (fits + 1 < newestFirst.Count ? More : 0f) > room) break; // the rest is counted beside them
            }
            return fits;
        }
    }
}
