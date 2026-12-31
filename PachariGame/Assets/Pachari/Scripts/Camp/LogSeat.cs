using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// The players in front of the fire sit on their log with their backs to us, so the log hides their shins and boots. The figures are painted
    /// whole; here the legs are taken away where the far edge of the log is in front of them. Capes, coats and what hangs from the belt stay: they
    /// fall over the log on our side. Everything is in percent of the figure's picture, from the left and from the top.
    /// </summary>
    public static class LogSeat
    {
        // Around both legs, for each figure (CampView.CharacterFor): along the seat and the edge of the coat down to the ground, and out to the right.
        private static readonly float[][] Legs =
        {
            new[] { 64.2f, 69.2f, 62.5f, 71.7f, 61.0f, 73.8f, 60.2f, 74.8f, 58.8f, 73.2f, 57.3f, 73.5f, 56.8f, 78.8f, 55.7f, 81.0f, 54.8f, 78.3f, 53.5f, 79.3f, 52.7f, 82.5f, 52.1f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // barbarian
            new[] { 64.2f, 69.8f, 62.1f, 70.7f, 55.8f, 70.7f, 55.6f, 74.2f, 55.8f, 80.8f, 54.6f, 82.1f, 52.9f, 82.9f, 52.1f, 84.6f, 51.7f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // knight
            new[] { 64.2f, 69.3f, 62.5f, 69.8f, 58.8f, 70.4f, 57.9f, 71.7f, 58.2f, 83.3f, 57.3f, 85.8f, 55.4f, 84.6f, 54.0f, 86.7f, 53.2f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // black knight
            new[] { 64.2f, 69.3f, 62.5f, 70.0f, 60.0f, 70.8f, 57.3f, 70.2f, 57.0f, 75.8f, 54.8f, 79.2f, 53.5f, 77.9f, 52.7f, 80.0f, 52.2f, 83.3f, 52.2f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // winged knight
            new[] { 64.2f, 68.5f, 62.9f, 69.0f, 61.5f, 70.8f, 60.2f, 73.2f, 58.3f, 73.8f, 55.4f, 73.2f, 52.7f, 75.8f, 51.0f, 77.9f, 51.0f, 86.7f, 51.0f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // scout
            new[] { 64.2f, 68.5f, 63.3f, 69.3f, 61.5f, 71.7f, 59.2f, 71.3f, 56.5f, 70.8f, 56.5f, 74.2f, 57.5f, 79.3f, 55.8f, 79.3f, 54.3f, 80.0f, 53.0f, 83.8f, 52.7f, 86.7f, 52.5f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // ranger
            new[] { 64.2f, 69.0f, 62.1f, 69.8f, 60.0f, 70.4f, 59.2f, 71.7f, 59.8f, 78.3f, 58.9f, 79.0f, 57.7f, 76.7f, 56.2f, 77.1f, 56.0f, 83.3f, 54.0f, 84.6f, 53.5f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // black ranger
            new[] { 64.2f, 69.8f, 62.5f, 70.2f, 59.2f, 70.8f, 56.0f, 70.8f, 55.7f, 82.5f, 54.3f, 83.3f, 52.9f, 85.8f, 52.5f, 101f, 90.0f, 101f, 90.0f, 59.2f, 64.2f, 59.2f }, // winged ranger
            new[] { 67.0f, 66.7f, 65.4f, 70.4f, 64.2f, 72.1f, 61.7f, 73.2f, 57.9f, 74.0f, 57.3f, 78.3f, 57.7f, 84.2f, 56.8f, 85.4f, 55.2f, 84.6f, 54.0f, 86.5f, 53.5f, 88.3f, 53.5f, 101f, 90.0f, 101f, 90.0f, 59.2f, 67.0f, 59.2f }, // apprentice
            new[] { 65.5f, 70.4f, 65.7f, 74.0f, 61.0f, 74.7f, 59.2f, 75.4f, 57.7f, 78.8f, 59.3f, 83.2f, 56.8f, 85.8f, 54.7f, 88.2f, 53.8f, 90.0f, 53.5f, 101f, 90.0f, 101f, 90.0f, 59.2f, 65.5f, 59.2f }, // mage
            new[] { 76.7f, 68.5f, 74.8f, 73.3f, 71.7f, 77.7f, 68.3f, 80.4f, 67.5f, 83.2f, 64.2f, 85.8f, 62.1f, 87.1f, 61.5f, 90.0f, 60.0f, 92.1f, 60.0f, 101f, 90.0f, 101f, 90.0f, 59.2f, 76.7f, 59.2f }, // black mage
            new[] { 77.1f, 74.8f, 74.2f, 77.1f, 70.8f, 79.3f, 67.1f, 83.3f, 66.0f, 85.2f, 62.5f, 87.1f, 60.2f, 88.8f, 59.2f, 90.0f, 58.8f, 92.3f, 55.0f, 93.3f, 55.0f, 101f, 90.0f, 101f, 90.0f, 59.2f, 77.1f, 59.2f }, // winged mage
        };

        // The far edge of the two logs as the figure sits on it (the right one mirrored, as its figure is), a hair lower, so that no ground shows between the leg and the bark.
        private static readonly float[] LeftLog = { 31.6f, 56.8f, 50.4f, 64.6f, 69f, 72.7f, 87.8f, 80f, 104.6f, 84.3f }, RightLog = { 33.2f, 58.1f, 52f, 65.5f, 70.6f, 72f, 89.3f, 79.2f, 104f, 84.8f };

        // Below every cape: only stray dots of the painting are there.
        private const float GroundAt = 98f;

        private static readonly Dictionary<(Texture2D, bool), Texture2D> Cache = new();

        /// <summary>How far down the far edge of the log is at this place.</summary>
        public static float EdgeAt(float x, bool rightLog)
        {
            var edge = rightLog ? RightLog : LeftLog;
            int i = 2;
            while (i < edge.Length - 2 && x > edge[i]) i += 2;
            return Mathf.LerpUnclamped(edge[i - 1], edge[i + 1], (x - edge[i - 2]) / (edge[i] - edge[i - 2]));
        }

        /// <summary>This place of the picture is a leg behind the log.</summary>
        public static bool Hides(int character, float x, float y, bool rightLog) =>
            character >= 0 && character < Legs.Length && (y > GroundAt || y > EdgeAt(x, rightLog) && IsInside(Legs[character], x, y));

        private static bool IsInside(float[] outline, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 2; i < outline.Length; j = i, i += 2)
                if (outline[i + 1] > y != outline[j + 1] > y && x < (outline[j] - outline[i]) * (y - outline[i + 1]) / (outline[j + 1] - outline[i + 1]) + outline[i]) inside = !inside;
            return inside;
        }

        /// <summary>The figure as it sits on the log (made once for each picture and log, and kept: 24 small pictures at most).</summary>
        public static Texture2D Seated(Texture2D figure, int character, bool rightLog)
        {
            if (Cache.TryGetValue((figure, rightLog), out var made) && made != null) return made;
            var pixels = FireLighting.ReadPixels(figure);
            int w = figure.width, h = figure.height;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 0 && Hides(character, (i % w + .5f) / w * 100f, 100f - (i / w + .5f) / h * 100f, rightLog)) pixels[i].a = 1; // not 0: the fire would light the cut as if it were an edge of the figure
            made = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = figure.filterMode, wrapMode = TextureWrapMode.Clamp, name = figure.name + "_seated" };
            made.SetPixels32(pixels);
            made.Apply(false, false);
            Cache[(figure, rightLog)] = made;
            return made;
        }
    }
}
