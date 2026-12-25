using System.Runtime.CompilerServices;
using Pachari.Camp;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// Dyes colour the cloth of a camp figure and nothing else. A mask is worked out once for each figure picture from its
    /// colours (skin, hair, dark leather, metal and gold trim stay as they are) and kept; a dye then paints one cached texture
    /// for the figure, only when the dye changes. Nothing runs per frame.
    /// </summary>
    public static class FigureDye
    {
        private static readonly ConditionalWeakTable<Texture2D, byte[]> Masks = new();

        /// <summary>For each pixel 0 (keep) or 255 (cloth), row by row like Texture2D.GetPixels32.</summary>
        public static byte[] MaskOf(Texture2D sprite, Rect? keep = null) => Masks.GetValue(sprite, s => Build(FireLighting.ReadPixels(s), s.width, s.height, keep));

        private static byte[] Build(Color32[] pixels, int width, int height, Rect? keep)
        {
            var mask = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a <= 200 || !IsCloth(pixels[i])) continue;
                // A zone that must keep its colour whatever it is (the loose hair of the bare headed figure): an ellipse.
                if (keep is Rect zone)
                {
                    // Texture rows run from the bottom, the zone is measured from the top.
                    float dx = ((i % width) + .5f) / width - zone.center.x, dy = 1f - ((i / width) + .5f) / height - zone.center.y;
                    if (dx * dx / (zone.width * zone.width / 4f) + dy * dy / (zone.height * zone.height / 4f) <= 1f) continue;
                }
                mask[i] = 255;
            }
            return mask;
        }

        private static bool IsCloth(Color32 c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            h *= 360f;
            if (v < .22f) return false;                                              // outlines, hair shadows, dark leather
            if (h is >= 8f and <= 38f && s is >= .30f and <= .70f && v >= .62f) return false; // skin
            if (h is >= 36f and <= 60f && s > .5f && v > .55f) return false;        // gold trim
            if (s < .18f && v < .8f) return false;                                   // grey steel (white cloth is above this)
            if (s < .45f && h is >= 170f and <= 300f) return false;                  // blue steel; saturated blue stays cloth
            if (s > .45f && v > .85f) return false;                                  // glowing wings and halos
            if (h is >= 15f and <= 40f && s is >= .35f and <= .6f && v is >= .22f and < .36f) return false; // dark brown leather and hair
            return true;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> Cloths = new();

        /// <summary>A folded cloth in the colour of a dye, made once from the picture of white cloth. Its gold hem stays gold.</summary>
        public static Texture2D Cloth(Pachari.Game.LookItem dye, Texture2D whiteCloth)
        {
            if (dye == null || whiteCloth == null) return whiteCloth;
            if (Cloths.TryGetValue(dye.Id, out var made) && made != null) return made;
            var pixels = FireLighting.ReadPixels(whiteCloth);
            var colour = LookArt.Tint(dye);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                Color.RGBToHSV(p, out _, out float strong, out _);
                float part = Mathf.InverseLerp(.62f, .48f, strong); // the hem is a strong gold, the cloth is pale
                if (p.a == 0 || part <= 0f) continue;
                float light = (.3f * p.r + .59f * p.g + .11f * p.b) / 255f * 1.3f;
                pixels[i] = new Color32((byte)Mathf.Lerp(p.r, Mathf.Clamp01(colour.r * light) * 255f, part), (byte)Mathf.Lerp(p.g, Mathf.Clamp01(colour.g * light) * 255f, part),
                    (byte)Mathf.Lerp(p.b, Mathf.Clamp01(colour.b * light) * 255f, part), p.a);
            }
            made = new Texture2D(whiteCloth.width, whiteCloth.height, TextureFormat.RGBA32, true) { name = "cloth " + dye.Id, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return Cloths[dye.Id] = made;
        }

        /// <summary>Paints the cloth of <paramref name="sprite"/> in a dye into <paramref name="target"/> (made when null), keeping the shading.</summary>
        public static Texture2D Paint(Texture2D sprite, Color dye, Texture2D target, Rect? keep = null)
        {
            var pixels = FireLighting.ReadPixels(sprite);
            var mask = MaskOf(sprite, keep);
            if (target == null || target.width != sprite.width || target.height != sprite.height)
            {
                if (target != null) UnityEngine.Object.Destroy(target);
                target = new Texture2D(sprite.width, sprite.height, TextureFormat.RGBA32, false)
                    { name = "dyed figure", filterMode = sprite.filterMode, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            }
            // The dye keeps the light and dark of the cloth: its colour is set by the dye, its brightness by the picture.
            float dyeLight = Mathf.Max(.35f, .3f * dye.r + .59f * dye.g + .11f * dye.b);
            for (int i = 0; i < pixels.Length; i++)
            {
                if (mask[i] == 0) continue;
                var p = pixels[i];
                float light = (.3f * p.r + .59f * p.g + .11f * p.b) / 255f * 1.25f / dyeLight;
                float r = Mathf.Clamp01(dye.r * light), g = Mathf.Clamp01(dye.g * light), b = Mathf.Clamp01(dye.b * light);
                // Most of the way to the dye, so a trace of the old colour keeps the cloth looking woven.
                pixels[i] = new Color32((byte)Mathf.Lerp(p.r, r * 255f, .85f), (byte)Mathf.Lerp(p.g, g * 255f, .85f), (byte)Mathf.Lerp(p.b, b * 255f, .85f), p.a);
            }
            target.SetPixels32(pixels);
            target.Apply(false);
            return target;
        }
    }
}
