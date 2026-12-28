using System;

namespace Pachari.Online
{
    /// <summary>
    /// Notices that the player is no longer in the camp they see. Steam does not always say when the connection is gone, so the
    /// lobby looks for itself every few seconds. A short gap is forgiven: the line often comes back, and the camp with it.
    /// </summary>
    public sealed class LineWatch
    {
        public const float LookSeconds = 3f, LongestGapSeconds = 30f;

        private float sinceLook, gone;

        /// <summary>A new camp, or none: nothing is missing yet.</summary>
        public void Reset() => sinceLook = gone = 0f;

        /// <summary>Call every frame while in a camp. True when the connection has been gone for too long to wait any more.</summary>
        /// <param name="isThere">Whether everything is as it should be now; asked only every few seconds.</param>
        public bool IsLost(float deltaSeconds, Func<bool> isThere)
        {
            // A game that stood still, or a computer that slept, has not looked in that time: it counts as one look, not as a gap.
            sinceLook += Math.Min(deltaSeconds, LookSeconds);
            if (sinceLook < LookSeconds) return false;
            gone = isThere() ? 0f : gone + sinceLook;
            sinceLook = 0f;
            return gone >= LongestGapSeconds;
        }
    }
}
