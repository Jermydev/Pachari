using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>The dark outline of a picture, for a boss of whom the story has not told yet. Each is made once, small, and kept.</summary>
    internal static class DarkPictures
    {
        private const int Longest = 256;
        private static readonly Color32 Shade = new(52, 42, 50, 255);
        private static readonly Dictionary<Texture2D, Texture2D> made = new();

        public static Texture2D Of(Texture2D picture)
        {
            if (picture == null) return null;
            if (made.TryGetValue(picture, out var dark) && dark != null) return dark;
            float part = Mathf.Min(1f, Longest / (float)Mathf.Max(picture.width, picture.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(picture.width * part)), height = Mathf.Max(1, Mathf.RoundToInt(picture.height * part));
            // The pictures of the game cannot be read by a script, so it goes over the graphics card.
            var before = RenderTexture.active;
            var canvas = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(picture, canvas);
            RenderTexture.active = canvas;
            dark = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "unknown", hideFlags = HideFlags.HideAndDontSave };
            dark.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(canvas);
            var pixels = dark.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(Shade.r, Shade.g, Shade.b, pixels[i].a);
            dark.SetPixels32(pixels);
            dark.Apply(false, true);
            return made[picture] = dark;
        }
    }
}
