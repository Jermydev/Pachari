using System;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// The camp fire's light over time: overall brightness (with occasional flare-ups) and which
    /// way the flame is leaning. One instance drives the flame, the ground light and the players
    /// so everything flickers together.
    /// </summary>
    public class FireFlicker
    {
        private readonly System.Random rng;
        private float level = 0.8f, levelTarget = 0.8f, levelTimer;
        private float sway, swayTarget, swayTimer;
        private float flare, jitter, jitterTimer;

        public FireFlicker(int seed = 11) => rng = new System.Random(seed);

        /// <summary>0-1 brightness this frame.</summary>
        public float Intensity => Mathf.Clamp01(level + flare + jitter);

        /// <summary>-1 (leaning left) to 1 (leaning right).</summary>
        public float Sway => sway;

        public void Update(float deltaSeconds)
        {
            float dt = Mathf.Max(0f, deltaSeconds);
            float R() => (float)rng.NextDouble();

            // Brightness wanders between new targets every 0.08-0.33 s.
            levelTimer -= dt;
            if (levelTimer <= 0)
            {
                levelTarget = 0.5f + 0.42f * R();
                levelTimer = 0.08f + 0.25f * R();
            }
            level = Mathf.MoveTowards(level, levelTarget, dt * 3.5f);

            // The flame leans one way, then the other, every 0.4-1.6 s.
            swayTimer -= dt;
            if (swayTimer <= 0)
            {
                swayTarget = (R() * 2f - 1f) * 0.9f;
                swayTimer = 0.4f + 1.2f * R();
            }
            sway = Mathf.Lerp(sway, swayTarget, 1f - Mathf.Exp(-dt * 2.5f));

            // Now and then a log pops and the fire flares up.
            flare = Mathf.Max(0f, flare - dt * 1.6f);
            if (R() < dt * 0.35f) flare = 0.22f + 0.2f * R();

            // Small crackle, re-rolled on a timer so it reads the same at any frame rate.
            jitterTimer -= dt;
            if (jitterTimer <= 0f)
            {
                jitterTimer = 0.06f + 0.06f * R();
                jitter = (R() - 0.5f) * 0.12f;
            }
        }
    }

    /// <summary>The overlays that light one sprite from the fire.</summary>
    public sealed class LitSprite : IDisposable
    {
        /// <summary>Fire-facing side (and rim) of the sprite: brightened, alpha = how lit.</summary>
        public Texture2D Light { get; }
        /// <summary>Side turned away from the fire: dark cool colour, alpha = how shadowed.</summary>
        public Texture2D Shadow { get; }

        internal LitSprite(Texture2D light, Texture2D shadow)
        {
            Light = light;
            Shadow = shadow;
        }

        public void Dispose()
        {
            Destroy(Light);
            Destroy(Shadow);
        }

        private static void Destroy(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
    }

    /// <summary>
    /// Builds fire lighting for any character sprite, so new player models get lit and shaded
    /// without any extra art: give it the sprite, the direction from the sprite to the fire and
    /// whether the character faces the fire, and it returns a light and a shadow overlay at the
    /// same texel size (stepped and dithered so they stay pixel art).
    /// </summary>
    public static class FireLighting
    {
        /// <summary>Most a shadow can darken (0-1): enough to read the form, not hide details.</summary>
        public const float ShadowStrength = 0.5f;
        /// <summary>How many texels in from the fire-side edge the rim light reaches.</summary>
        public const int RimWidth = 3;

        private static readonly Color32 ShadowColor = new(0x0b, 0x0c, 0x16, 255);
        private static readonly int[,] Bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

        /// <param name="sprite">The character sprite (any size; readable or not).</param>
        /// <param name="toFireUi">Direction from the sprite to the fire in UI space (x right, y down).</param>
        /// <param name="facesFire">
        /// True when we see the side that faces the fire (back row, facing the camera): that side
        /// is lit with a soft falloff. False when we see the character's back (front row): mostly
        /// shadow with a rim of light around the fire-side edge.
        /// </param>
        public static LitSprite Build(Texture2D sprite, Vector2 toFireUi, bool facesFire)
        {
            int w = sprite.width, h = sprite.height;
            var src = ReadPixels(sprite);
            // Texture rows go bottom-up, UI goes top-down.
            var dir = new Vector2(toFireUi.x, -toFireUi.y);
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;

            // Spread of the opaque pixels along the light direction, to normalize the falloff.
            float min = float.MaxValue, max = float.MinValue;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (src[y * w + x].a == 0) continue;
                float d = x * dir.x + y * dir.y;
                min = Mathf.Min(min, d);
                max = Mathf.Max(max, d);
            }
            float span = Mathf.Max(1f, max - min);

            var light = new Color32[w * h];
            var shadow = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var p = src[i];
                if (p.a == 0) continue;

                // t: 0 on the far side of the sprite, 1 on the side nearest the fire.
                float t = (x * dir.x + y * dir.y - min) / span;
                bool rim = IsRim(src, w, h, x, y, dir);
                float lum = (p.r * 0.3f + p.g * 0.59f + p.b * 0.11f) / 255f;
                bool ink = lum < 0.12f; // outlines and the face hole stay dark

                float lit, shade;
                if (facesFire)
                {
                    lit = Smooth(0.3f, 1f, t) * 0.9f + (rim ? 0.35f : 0f);
                    shade = Mathf.Clamp01((0.5f - t) / 0.5f);
                }
                else
                {
                    lit = (rim ? 0.85f : 0f) + Smooth(0.65f, 1f, t) * 0.35f;
                    shade = 0.4f + 0.6f * (1f - t);
                }
                if (ink) lit = 0f;

                float b = (Bayer[y & 3, x & 3] + 0.5f) / 16f;
                lit = Step(lit, b);
                shade = Step(shade, b) * ShadowStrength;

                byte bright = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * 255f * 1.25f + 30f), 0, 255);
                light[i] = new Color32(bright, bright, bright, (byte)Mathf.RoundToInt(lit * 255f));
                shadow[i] = new Color32(ShadowColor.r, ShadowColor.g, ShadowColor.b,
                    (byte)Mathf.RoundToInt(shade * 255f));
            }

            return new LitSprite(MakeTexture(w, h, light, sprite.name + "_FireLight"),
                MakeTexture(w, h, shadow, sprite.name + "_FireShadow"));
        }

        /// <summary>An opaque pixel within <see cref="RimWidth"/> texels of the fire-side edge.</summary>
        private static bool IsRim(Color32[] src, int w, int h, int x, int y, Vector2 dir)
        {
            for (int k = 1; k <= RimWidth; k++)
            {
                int qx = Mathf.RoundToInt(x + dir.x * k), qy = Mathf.RoundToInt(y + dir.y * k);
                if (qx < 0 || qy < 0 || qx >= w || qy >= h) return true;
                if (src[qy * w + qx].a == 0) return true;
            }
            return false;
        }

        /// <summary>Quantize to 0, 1/3, 2/3, 1 with an ordered dither between the steps.</summary>
        private static float Step(float v, float bayer) =>
            Mathf.Clamp01(Mathf.Floor(Mathf.Clamp01(v) * 3f + bayer) / 3f);

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D MakeTexture(int w, int h, Color32[] px, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name,
            };
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Pixels of any texture, copying it through the GPU when it isn't CPU-readable.</summary>
        public static Color32[] ReadPixels(Texture2D tex)
        {
            if (tex.isReadable) return tex.GetPixels32();
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                copy.Apply(false);
                var px = copy.GetPixels32();
                UnityEngine.Object.DestroyImmediate(copy);
                return px;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
