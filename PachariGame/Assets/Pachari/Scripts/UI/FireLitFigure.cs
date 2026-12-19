using System;
using Pachari.Camp;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A character sprite sitting by the camp fire: the sprite in cool ambient (moon) light, a
    /// shadow on the side turned away from the fire, and warm firelight on the side facing it
    /// that flickers with the flame. Works with any sprite: call <see cref="SetSprite"/> with
    /// the new art and the lighting is generated from it (see <see cref="FireLighting"/>).
    /// </summary>
    public class FireLitFigure : VisualElement, IDisposable
    {
        /// <summary>Moonlight on the side the fire doesn't reach.</summary>
        public static readonly Color Ambient = new(0.62f, 0.66f, 0.82f, 1f);
        /// <summary>Warm firelight colour mixed into the lit side.</summary>
        public static readonly Color FireColor = new(1f, 0.64f, 0.32f, 1f);

        private readonly Image body, shadow, light;
        private LitSprite lit;
        private Color color = Color.white;
        private float lightOpacity = -1f, shadowOpacity = -1f;

        public FireLitFigure()
        {
            pickingMode = PickingMode.Ignore;
            body = Layer();
            shadow = Layer();
            light = Layer();
            Add(body);
            Add(shadow);
            Add(light);
            Color = Color.white;
            ApplyLight(0.8f);
        }

        private Image outfit;
        private string lookShown = "";
        /// <summary>The figure wears an outfit, not only a dye.</summary>
        public bool IsDressed => lookShown.Length > 0;

        /// <summary>Puts an outfit (a TEMP picture from LookArt) and a dye (a tint: the art stays as it is) on the figure.</summary>
        /// <param name="look">The look as text, see Wardrobe.Look.</param>
        /// <param name="undyed">The figure's own colour, which the dye multiplies.</param>
        /// <param name="mirrored">The figure is drawn mirrored: the outfit is turned back so its word stays readable.</param>
        public void SetLook(string look, Color undyed, bool mirrored)
        {
            var (worn, dye) = Pachari.Game.Wardrobe.Parse(look);
            var tinted = undyed * LookArt.Tint(dye);
            if (tinted != color) Color = tinted;
            string key = worn == null ? "" : worn.Id + (mirrored ? "/mirrored" : "");
            if (key == lookShown) return;
            lookShown = key;
            outfit?.RemoveFromHierarchy();
            outfit = null;
            if (worn == null) return;
            var (area, behind) = LookArt.PlaceOf(worn.Id);
            outfit = new Image { image = LookArt.Outfit(worn.Id), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, tintColor = new Color(.9f, .87f, .86f) };
            outfit.style.position = Position.Absolute;
            outfit.style.left = Length.Percent(area.x * 100);
            outfit.style.top = Length.Percent(area.y * 100);
            outfit.style.width = Length.Percent(area.width * 100);
            outfit.style.height = Length.Percent(area.height * 100);
            if (mirrored) outfit.style.scale = new Scale(new Vector3(-1, 1, 1));
            if (behind) Insert(0, outfit);
            else Add(outfit);
        }

        /// <summary>Player colour (the sprite is greyscale and tinted with it).</summary>
        public Color Color
        {
            get => color;
            set
            {
                color = value;
                // Tints only change with the player colour, not with the flicker.
                body.tintColor = color * Ambient;
                var warm = Color.Lerp(color, FireColor, 0.73f);
                light.tintColor = new Color(warm.r, warm.g, warm.b, 1f);
            }
        }

        /// <summary>
        /// Sets the sprite and rebuilds its lighting.
        /// </summary>
        /// <param name="toFire">Direction from this figure to the fire, UI space (y down).</param>
        /// <param name="facesFire">True if we see the side facing the fire (see <see cref="FireLighting.Build"/>).</param>
        public void SetSprite(Texture2D sprite, Vector2 toFire, bool facesFire)
        {
            lit?.Dispose();
            lit = FireLighting.Build(sprite, toFire, facesFire);
            body.image = sprite;
            shadow.image = lit.Shadow;
            light.image = lit.Light;
        }

        /// <summary>Updates the colours for this frame's fire brightness (0-1).</summary>
        public void ApplyLight(float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            // Brighter fire: more of the warm overlay, and the shadow eases off slightly. Only
            // touch the styles when the stepped level changes, so the panel is not re-laid out
            // and repainted for nothing every frame.
            SetOpacity(light, ref lightOpacity, Quantize(Mathf.Lerp(0.35f, 1f, intensity)));
            SetOpacity(shadow, ref shadowOpacity, Quantize(Mathf.Lerp(1f, 0.8f, intensity)));
        }

        /// <summary>Sets an element's opacity only if it changed (each change re-lays out and repaints).</summary>
        internal static void SetOpacity(VisualElement e, ref float current, float value)
        {
            if (Mathf.Approximately(current, value)) return;
            current = value;
            e.style.opacity = value;
        }

        // Stepped rather than smooth, so the flicker reads as pixel-art light levels.
        private static float Quantize(float v) => Mathf.Round(v * 8f) / 8f;

        private static Image Layer()
        {
            var image = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            image.style.position = Position.Absolute;
            image.style.left = 0;
            image.style.top = 0;
            image.style.right = 0;
            image.style.bottom = 0;
            return image;
        }

        public void Dispose()
        {
            lit?.Dispose();
            lit = null;
        }
    }
}
