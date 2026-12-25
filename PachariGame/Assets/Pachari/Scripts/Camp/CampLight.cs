using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// The light around the camp fire. The camp is painted in full firelight, and that picture never changes. What flickers is a warm
    /// shade over it: dark while the flame is low, gone when it burns high. It is strongest at the fire ring, gets weaker outward and
    /// ends before the trees, so the forest stands still and no blue light can show.
    /// </summary>
    public sealed class CampLight
    {
        /// <summary>The colour of the shade: nearly black, a little red, never blue.</summary>
        public static readonly Color Shade = new Color32(12, 5, 2, 255);
        /// <summary>The light while "Background motion" is off.</summary>
        public const float Still = .78f;

        // Parts of the picture: the fire ring, how far its light flickers to each side, up and down, and the lantern at the tent.
        private static readonly Vector2 Fire = new(.498f, .600f), Reach = new(.40f, .34f), Lantern = new(.144f, .222f), LanternReach = new(.115f, .24f);
        private const float Deepest = 1.15f, SideShare = .55f, LanternDeepest = .2f;
        private const float Follow = 13f; // the ground follows the flame a moment later and softly

        private float time;

        /// <summary>How bright the fire lights the ground, 0 to 1.</summary>
        public float Level { get; private set; } = Still;
        /// <summary>Which way the light leans, -1 to 1.</summary>
        public float Lean { get; private set; }

        /// <summary>How dark the shades are now: around the fire, on its left, on its right, at the lantern.</summary>
        public float Around => Fine((1f - Level) * Deepest);
        public float Left => Fine(Mathf.Max(0f, Lean) * SideShare);
        public float Right => Fine(Mathf.Max(0f, -Lean) * SideShare);
        public float AtLantern { get; private set; }

        public void Update(float seconds, float intensity, float sway)
        {
            time += seconds;
            float near = 1f - Mathf.Exp(-Follow * Mathf.Max(0f, seconds));
            Level = Mathf.Lerp(Level, Mathf.Clamp01(intensity), near);
            Lean = Mathf.Lerp(Lean, Mathf.Clamp(sway, -1f, 1f), near);
            // The lantern has its own small flame behind glass: slow and quiet.
            AtLantern = Fine(LanternDeepest * (.5f + .28f * Mathf.Sin(time * 1.3f) + .22f * Mathf.Sin(time * 3.1f + 1f)));
        }

        /// <summary>Nothing moves: a warm middle light.</summary>
        public void Rest() => (Level, Lean, AtLantern) = (Still, 0f, LanternDeepest * .5f);

        // So fine that no step is seen, and nothing is drawn again for less.
        private static float Fine(float v) => Mathf.Round(v * 128f) / 128f;

        /// <summary>How much of each shade falls on a place of the picture (parts of its size, from the upper left).</summary>
        public static float AroundAt(float x, float y) => Round(x, y, Fire, Reach);
        public static float LeftAt(float x, float y) => AroundAt(x, y) * Mathf.SmoothStep(0f, 1f, (Fire.x - x) / .16f);
        public static float RightAt(float x, float y) => AroundAt(x, y) * Mathf.SmoothStep(0f, 1f, (x - Fire.x) / .16f);
        public static float LanternAt(float x, float y) => Round(x, y, Lantern, LanternReach);

        private static float Round(float x, float y, Vector2 middle, Vector2 reach)
        {
            float dx = (x - middle.x) / reach.x, dy = (y - middle.y) / reach.y;
            return 1f - Mathf.SmoothStep(.12f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
        }

        /// <summary>One of the shades as a small soft picture, to be stretched over the whole camp.</summary>
        public static Texture2D Paint(System.Func<float, float, float> at, string name)
        {
            const int w = 160, h = 90;
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(Shade.r, Shade.g, Shade.b, at((i % w + .5f) / w, 1f - (i / w + .5f) / h));
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
