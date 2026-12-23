using System;
using System.Collections.Generic;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The night over the town: one small, soft picture stretched over the big one, dark away from the lights and a little warm in them. It is painted once when a
    /// level or the ground changes (a few milliseconds) and costs nothing after that. While the player looks on, the old one goes over into the new one.
    /// </summary>
    public sealed class TownVeil : VisualElement, IDisposable
    {
        /// <summary>One pixel of the veil for so many of the ground.</summary>
        internal const int Cell = 16;
        private const float ChangeSeconds = 1.6f;
        private static readonly Vector3 Night = new(5, 8, 24), Warm = new(255, 158, 66);
        private const float WarmMost = .15f;

        private Texture2D picture;
        private Color32[] shown = Array.Empty<Color32>(), from = Array.Empty<Color32>(), to = Array.Empty<Color32>();
        private int width, height;
        private float started;
        private readonly IVisualElementScheduledItem timer;

        /// <summary>How often the picture was painted, for the test that nothing happens by itself.</summary>
        internal int Painted { get; private set; }
        internal bool IsChanging { get; private set; }

        public TownVeil()
        {
            name = "town-veil";
            pickingMode = PickingMode.Ignore;
            AddToClassList("town-ground");
            timer = schedule.Execute(Step).Every(33);
            timer.Pause();
        }

        /// <param name="size">The ground in pixels.</param>
        public void Show(Vector2 size, IReadOnlyList<TownLight> lights, float darkness, bool softly)
        {
            int w = Mathf.CeilToInt(size.x / Cell), h = Mathf.CeilToInt(size.y / Cell);
            if (picture == null || w != width || h != height)
            {
                (width, height) = (w, h);
                Drop();
                picture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "town_veil", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                shown = new Color32[w * h];
                from = new Color32[w * h];
                to = new Color32[w * h];
                style.backgroundImage = picture;
                softly = false;
            }
            Paint(to, w, h, lights, darkness);
            if (softly)
            {
                Array.Copy(shown, from, shown.Length);
                started = Time.unscaledTime;
                IsChanging = true;
                timer.Resume();
            }
            else Finish();
        }

        /// <summary>Ends a change at once.</summary>
        public void Finish()
        {
            IsChanging = false;
            timer.Pause();
            if (picture == null) return;
            Array.Copy(to, shown, to.Length);
            Upload();
        }

        private void Step()
        {
            float done = (Time.unscaledTime - started) / ChangeSeconds;
            if (done >= 1f) { Finish(); return; }
            float part = Mathf.SmoothStep(0f, 1f, done);
            for (int i = 0; i < shown.Length; i++) shown[i] = Color32.Lerp(from[i], to[i], part);
            Upload();
        }

        private void Upload()
        {
            picture.SetPixels32(shown);
            picture.Apply(false);
            Painted++;
            MarkDirtyRepaint();
        }

        internal static void Paint(Color32[] into, int w, int h, IReadOnlyList<TownLight> lights, float darkness)
        {
            for (int row = 0; row < h; row++)
            {
                float y = (h - row - .5f) * Cell; // rows of a texture are counted from below
                for (int x = 0; x < w; x++)
                {
                    float gx = (x + .5f) * Cell, dark = 1f, warm = 0f;
                    for (int i = 0; i < lights.Count; i++)
                    {
                        float on = lights[i].On(gx, y);
                        if (on <= 0f) continue;
                        dark *= 1f - on;
                        warm = Mathf.Max(warm, on * lights[i].Warmth);
                    }
                    dark *= darkness;
                    warm *= WarmMost * Mathf.Min(1f, darkness * 1.8f); // where there is no night, the light needs no help
                    // The warm light lies over what is left of the night.
                    float alpha = warm + dark * (1f - warm);
                    var colour = alpha <= 0f ? Night : (Warm * warm + Night * (dark * (1f - warm))) / alpha;
                    into[row * w + x] = new Color32((byte)colour.x, (byte)colour.y, (byte)colour.z, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
        }

        private void Drop()
        {
            if (picture == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(picture);
            else UnityEngine.Object.DestroyImmediate(picture);
            picture = null;
        }

        public void Dispose()
        {
            timer.Pause();
            Drop();
        }
    }
}
