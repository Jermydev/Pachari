using UnityEngine;

namespace Pachari.Save
{
    /// <summary>
    /// When to save by itself. After a save that failed (disk full, folder locked) it waits a little before each new try,
    /// instead of trying every frame, until one works.
    /// </summary>
    public sealed class SaveClock
    {
        private static readonly float[] Pauses = { 5f, 15f, 60f };

        private float elapsed;
        private int failures;

        /// <summary>The last save did not reach the disk.</summary>
        public bool IsFailing => failures > 0;

        public bool IsDue(float interval) => elapsed >= (IsFailing ? Pauses[Mathf.Min(failures, Pauses.Length) - 1] : interval);

        public void Tick(float deltaSeconds) => elapsed += deltaSeconds;

        public void Worked() => (elapsed, failures) = (0f, 0);

        public void Failed(float interval)
        {
            // A trade or a raid can ask for a save in between: that failing too is no reason to wait longer.
            if (IsFailing && !IsDue(interval)) return;
            failures++;
            elapsed = 0f;
        }
    }
}
