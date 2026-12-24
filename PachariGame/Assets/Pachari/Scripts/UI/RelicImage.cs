using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    // A wave of light travels from the crystal to the outer rings.
    internal sealed class RelicImage : VisualElement
    {
        private readonly Image body = new() { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly Image[] rings = new Image[5];
        private int stage = -1;
        private IVisualElementScheduledItem beat;

        public RelicImage()
        {
            pickingMode = PickingMode.Ignore;
            Add(body);
            body.StretchToParentSize();
            for (int i = 0; i < rings.Length; i++)
            {
                var layer = rings[i] = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                Add(layer);
                layer.StretchToParentSize();
            }
            RegisterCallback<DetachFromPanelEvent>(_ => ClearMasks());
            RegisterCallback<AttachToPanelEvent>(_ => { if (stage > 0 && rings[0].image == null) BuildMasks(); });
        }

        public void SetStage(int value)
        {
            if (stage == value) return;
            ClearMasks();
            stage = value;
            body.image = Resources.Load<Texture2D>($"Pachari/Relic/seal_{stage}");
            if (stage > 0 && panel != null) BuildMasks();
            Pulse();
        }

        private void ClearMasks()
        {
            beat?.Pause();
            foreach (var layer in rings)
            {
                if (layer.image != null)
                {
                    if (Application.isPlaying) Object.Destroy(layer.image);
                    else Object.DestroyImmediate(layer.image); // in the tests of the editor
                }
                layer.image = null;
            }
        }

        private void BuildMasks()
        {
            if (body.image is not Texture2D tex || !tex.isReadable) return;
            const int side = 128;
            var pixels = tex.GetPixels32();
            var mask = new Color32[side * side];
            for (int i = 0; i < rings.Length; i++)
            {
                for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    var c = pixels[(y * tex.height / side) * tex.width + x * tex.width / side];
                    float distance = new Vector2(x - 64, y - 64).magnitude / 13f;
                    float weight = Mathf.Clamp01(1f - Mathf.Abs(distance - i));
                    float strength = Mathf.Clamp01((Mathf.Max(c.b, c.g) - 80) / 160f);
                    mask[y * side + x] = new Color32((byte)(stage >= 4 ? 255 : 156), 249, 255,
                        (byte)(weight * strength * c.a));
                }
                var texture = new Texture2D(side, side, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                texture.SetPixels32(mask);
                texture.Apply(false, true);
                rings[i].image = texture;
            }
            beat ??= schedule.Execute(Pulse).Every(33);
            beat.Resume();
        }

        private void Pulse()
        {
            float phase = Mathf.Repeat(Time.unscaledTime * (.26f + .045f * stage), 1f);
            float Flash(float t) => Mathf.Exp(-t * t * 55f);
            float power = GameSettings.ScreenEffects ? stage * .2f : 0;
            float glow = power * Mathf.Sin(phase * 2 * Mathf.PI);
            style.scale = new Scale(new Vector3(1 + .024f * glow, 1 + .024f * glow, 1));
            for (int i = 0; i < rings.Length; i++)
            {
                float t = Mathf.Repeat(phase - .24f - i * .105f + .5f, 1f) - .5f;
                rings[i].style.opacity = power * Flash(t);
            }
        }
    }
}