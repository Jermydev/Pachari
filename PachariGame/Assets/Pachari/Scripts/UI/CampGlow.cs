using System;
using System.Collections.Generic;
using Pachari.Camp;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Says under the mouse what can be clicked at the camp: the golden light of the houses in the town, here around a player, a trophy or a
    /// companion. It lies behind the picture and is in no way of the mouse.
    /// </summary>
    public sealed class CampGlow : VisualElement
    {
        /// <summary>The same gold as around a house in the town.</summary>
        public static readonly Color Gold = new Color32(245, 207, 120, 255);

        // One for each picture and size that was ever lit: a few small pictures, made when the mouse first comes to them.
        private static readonly Dictionary<(Texture, Vector2), Texture2D> Made = new();

        /// <param name="texels">How large the picture is drawn, in texels of the camp. The light reaches a little over its edge.</param>
        public CampGlow(Vector2 texels)
        {
            this.texels = texels;
            pickingMode = PickingMode.Ignore;
            AddToClassList("camp-glow");
            var edge = new Vector2(100f * GlowShape.Edge / texels.x, 100f * GlowShape.Edge / texels.y);
            style.position = Position.Absolute;
            style.left = style.right = Length.Percent(-edge.x);
            style.top = style.bottom = Length.Percent(-edge.y);
            style.unityBackgroundImageTintColor = Gold;
            PixelLabel.StretchBackground(this);
            style.display = DisplayStyle.None;
        }

        private readonly Vector2 texels;
        public bool IsLit { get; private set; }

        /// <summary>Lights up around this picture, or goes out.</summary>
        public void Light(bool lit, Texture picture)
        {
            lit &= picture != null;
            if (lit) style.backgroundImage = Of(picture, texels);
            IsLit = lit;
            style.display = lit ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static Texture2D Of(Texture picture, Vector2 texels)
        {
            if (Made.TryGetValue((picture, texels), out var made) && made != null) return made;
            int edge = Mathf.RoundToInt(GlowShape.Edge * GlowShape.Fine), w = Mathf.RoundToInt(texels.x * GlowShape.Fine), h = Mathf.RoundToInt(texels.y * GlowShape.Fine);
            // The picture fits into its place and keeps its shape, as it is drawn.
            float scale = Mathf.Min(w / (float)picture.width, h / (float)picture.height);
            int fitW = Mathf.Clamp(Mathf.RoundToInt(picture.width * scale), 1, w), fitH = Mathf.Clamp(Mathf.RoundToInt(picture.height * scale), 1, h);
            var inside = Small(picture, fitW, fitH);
            int width = w + 2 * edge, height = h + 2 * edge, left = edge + (w - fitW) / 2, below = edge + (h - fitH) / 2;
            var shape = new byte[width * height];
            for (int y = 0; y < fitH; y++)
            for (int x = 0; x < fitW; x++)
                shape[(y + below) * width + x + left] = inside[y * fitW + x].a;
            var light = GlowShape.Around(shape, width, height);
            var pixels = new Color32[light.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, light[i]);
            made = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = picture.name + "_glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return Made[(picture, texels)] = made;
        }

        // The picture in this size, also when it can only be read by the graphics card.
        private static Color32[] Small(Texture picture, int width, int height)
        {
            var before = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(picture, target);
                RenderTexture.active = target;
                var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                var pixels = copy.GetPixels32();
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy); else UnityEngine.Object.DestroyImmediate(copy);
                return pixels;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // ---- when ---------------------------------------------------------------------------------

        /// <summary>
        /// Knows whether the mouse is on one of several elements that belong together, or the keyboard or controller. A finger lights nothing up:
        /// there is nothing under it before it presses.
        /// </summary>
        public sealed class Watch
        {
            private readonly Action<bool> changed;
            private readonly HashSet<(VisualElement, bool byKeys)> on = new();

            public Watch(Action<bool> changed) => this.changed = changed;

            public void Over(VisualElement element)
            {
                element.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType != UnityEngine.UIElements.PointerType.touch) Set(element, false, true); });
                element.RegisterCallback<PointerLeaveEvent>(_ => Set(element, false, false));
                element.RegisterCallback<FocusInEvent>(_ => { if (UiFeel.ByKeys(element)) Set(element, true, true); });
                element.RegisterCallback<FocusOutEvent>(_ => Set(element, true, false));
            }

            /// <summary>Whoever was there is gone.</summary>
            public void Clear()
            {
                if (on.Count == 0) return;
                on.Clear();
                changed(false);
            }

            private void Set(VisualElement element, bool byKeys, bool there)
            {
                bool before = on.Count > 0;
                if (there) on.Add((element, byKeys)); else on.Remove((element, byKeys));
                if (before != on.Count > 0) changed(!before);
            }
        }
    }
}
