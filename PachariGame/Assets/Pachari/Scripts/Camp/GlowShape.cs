using System;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// The light around a shape that the mouse is on: a thin clear line close to it, like the one around a house in the town, and a soft
    /// light that fades outward. Made from the shape of the picture, so it needs no painting of its own.
    /// </summary>
    public static class GlowShape
    {
        /// <summary>All in texels of the camp picture: the clear line, how far the soft light reaches, and the empty edge that leaves room for both.</summary>
        public const float Line = .4f, Soft = 3.4f, Edge = 4f;
        /// <summary>Points of the light for one texel.</summary>
        public const int Fine = 3;
        private const float SoftStrength = .55f, LineStrength = .8f;

        /// <summary>How strong the light is around a shape, 0 to 255. Both have the same size; the shape needs an empty edge.</summary>
        /// <param name="shape">How solid each point is.</param>
        public static byte[] Around(byte[] shape, int width, int height)
        {
            // How far each point is from the shape: once down and once up over the picture, which is as good as exact for so short a way.
            const float side = 1f, corner = 1.4142f;
            var far = new float[shape.Length];
            for (int i = 0; i < far.Length; i++) far[i] = shape[i] >= 128 ? 0f : 1e6f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float best = far[i];
                if (x > 0) best = Math.Min(best, far[i - 1] + side);
                if (y > 0) best = Math.Min(best, far[i - width] + side);
                if (y > 0 && x > 0) best = Math.Min(best, far[i - width - 1] + corner);
                if (y > 0 && x < width - 1) best = Math.Min(best, far[i - width + 1] + corner);
                far[i] = best;
            }
            var light = new byte[shape.Length];
            for (int y = height - 1; y >= 0; y--)
            for (int x = width - 1; x >= 0; x--)
            {
                int i = y * width + x;
                float best = far[i];
                if (x < width - 1) best = Math.Min(best, far[i + 1] + side);
                if (y < height - 1) best = Math.Min(best, far[i + width] + side);
                if (y < height - 1 && x < width - 1) best = Math.Min(best, far[i + width + 1] + corner);
                if (y < height - 1 && x > 0) best = Math.Min(best, far[i + width - 1] + corner);
                far[i] = best;
                float line = Mathf.Clamp01(Line * Fine + 1f - best), fade = Mathf.Clamp01(1f - best / (Soft * Fine));
                light[i] = (byte)Mathf.RoundToInt(255f * Mathf.Max(LineStrength * line, SoftStrength * fade * fade));
            }
            return light;
        }
    }
}
