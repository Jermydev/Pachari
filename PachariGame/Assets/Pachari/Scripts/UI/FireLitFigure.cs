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

        /// <summary>The size a figure is drawn at the camp, in texels.</summary>
        public const float CampTexels = 76.8f;
        private CampGlow glow;

        /// <summary>The golden light around it that says it can be clicked.</summary>
        public bool Glows
        {
            get => glow is { IsLit: true };
            set
            {
                if (value == Glows) return;
                if (glow == null) Add(glow = new CampGlow(new Vector2(CampTexels, CampTexels)));
                glow.SendToBack(); // behind an outfit, too
                glow.Light(value, plain);
            }
        }

        /// <summary>The picture has an empty edge around the player: that is not the player, and at the camp a companion can sit there.</summary>
        public override bool ContainsPoint(Vector2 point)
        {
            var box = contentRect;
            return point.x >= box.width * .2f && point.x <= box.width * .8f && point.y >= box.height * .06f && point.y <= box.height * .94f;
        }

        private readonly System.Collections.Generic.List<Image> outfitLayers = new();
        private string lookShown = "";
        private Texture2D plain, dyed;
        private Color dyeColour = Color.clear;
        private Texture2D source;
        private bool wingless;
        private Vector2 fireDirection;
        private bool facesFire;
        private static readonly System.Collections.Generic.Dictionary<(Texture2D, int), Texture2D> WinglessCache = new();
        private int lookCharacter = -1;
        private bool lookBehind;
        /// <summary>The figure wears an outfit, not only a dye.</summary>
        public bool IsDressed => lookShown.Length > 0;

        /// <summary>Puts an outfit (a painted picture, placed by LookArt) and a dye (only the cloth is painted, see FigureDye) on the figure.</summary>
        /// <param name="look">The look as text, see Wardrobe.Look.</param>
        /// <param name="undyed">The figure's own colour.</param>
        /// <param name="character">The number of the camp figure (CampView.CharacterFor), which decides where the outfit sits.</param>
        /// <param name="fromBehind">The figure is seen from behind. A figure drawn mirrored mirrors its outfit too, as they share one frame.</param>
        public void SetLook(string look, Color undyed, int character, bool fromBehind)
        {
            var (worn, dye) = Pachari.Game.Wardrobe.Parse(look);
            bool wantWingless = worn != null && LookArt.MothOverWings(worn.Id, character);
            if (wantWingless != wingless && source != null) { wingless = wantWingless; Show(wingless ? Wingless(source, character) : source); }
            if (undyed != color) Color = undyed;
            bool moved = character != lookCharacter || fromBehind != lookBehind;
            lookCharacter = character; lookBehind = fromBehind;
            SetDye(dye == null ? Color.clear : LookArt.Tint(dye), moved);
            string key = worn == null ? "" : worn.Id + "/" + character + (fromBehind ? "b" : "f");
            if (key == lookShown) return;
            lookShown = key;
            foreach (var layer in outfitLayers) layer.RemoveFromHierarchy();
            outfitLayers.Clear();
            if (worn == null) return;
            var fit = LookArt.FitOf(worn.Id, character, fromBehind);
            var picture = LookArt.Outfit(worn.Id);
            if (fit.Mode == LookArt.Mode.Ring)
            {
                // A ring seen from slightly above: its far half goes behind the figure, its near half in front.
                Layer(picture, fit, new Rect(0, .5f, 1, .5f), true);
                Layer(picture, fit, new Rect(0, 0, 1, .5f), false);
            }
            else
            {
                float keep = fromBehind ? LookArt.BackKeep(worn.Id) : 1f;
                Layer(picture, fit, new Rect(0, 1 - keep, 1, keep), fit.Mode == LookArt.Mode.Behind);
            }
        }

        // One piece of an outfit: the share of the picture (uv) shown at its place, behind the figure or in front of it.
        private void Layer(Texture2D picture, LookArt.Fit fit, Rect uv, bool behind)
        {
            var image = new Image { image = picture, uv = uv, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, tintColor = new Color(.92f, .9f, .89f) };
            image.style.position = Position.Absolute;
            image.style.left = Length.Percent((fit.Area.x + fit.Area.width * uv.x) * 100);
            image.style.top = Length.Percent((fit.Area.y + fit.Area.height * (1 - uv.y - uv.height)) * 100);
            image.style.width = Length.Percent(fit.Area.width * uv.width * 100);
            image.style.height = Length.Percent(fit.Area.height * uv.height * 100);
            if (fit.Turn != 0) image.style.rotate = new Rotate(new Angle(fit.Turn));
            if (behind) Insert(0, image); else Add(image);
            outfitLayers.Add(image);
        }

        // Paints the cloth in a dye colour (clear for none); does the work only when the colour changes.
        private void SetDye(Color colour, bool force)
        {
            if (colour == dyeColour && !force) return;
            dyeColour = colour;
            ShowDye();
        }

        private static void Forget(UnityEngine.Object picture)
        {
            if (picture == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(picture); else UnityEngine.Object.DestroyImmediate(picture);
        }

        private void ShowDye()
        {
            if (plain == null) return;
            if (dyeColour.a == 0) { body.image = plain; Forget(dyed); dyed = null; return; }
            dyed = FigureDye.Paint(plain, dyeColour, dyed, LookArt.HairZone(lookCharacter, lookBehind));
            body.image = dyed;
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
            source = sprite; fireDirection = toFire; this.facesFire = facesFire; wingless = false;
            Show(sprite);
        }

        private void Show(Texture2D sprite)
        {
            lit?.Dispose();
            lit = FireLighting.Build(sprite, fireDirection, facesFire);
            plain = sprite;
            if (Glows) glow.Light(true, plain);
            ShowDye();
            shadow.image = lit.Shadow;
            light.image = lit.Light;
        }

        // A copy of a figure with its own wings cut away (made once per picture, kept: a few small pictures at most).
        private static Texture2D Wingless(Texture2D sprite, int character)
        {
            if (WinglessCache.TryGetValue((sprite, character), out var made)) return made;
            var pixels = FireLighting.ReadPixels(sprite);
            var cut = LookArt.WingCut(character);
            int w = sprite.width, h = sprite.height;
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = ((i % w) + .5f) / w, y = 1f - ((i / w) + .5f) / h;
                if (y > .62f || pixels[i].a == 0) continue;
                bool outer = y < .5f && (x < cut.z || x > cut.w);
                bool beside = x < cut.x || x > cut.y;
                if (!outer && !beside) continue;
                Color.RGBToHSV(pixels[i], out float hue, out float sat, out float val);
                hue *= 360f;
                bool orange = (sat > .3f && (hue <= 60f || hue >= 340f) && val > .3f) || pixels[i].a < 250;
                if (outer || orange) pixels[i].a = 0;
            }
            made = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = sprite.filterMode, wrapMode = TextureWrapMode.Clamp, name = sprite.name + "_wingless" };
            made.SetPixels32(pixels); made.Apply(false, true);
            WinglessCache[(sprite, character)] = made;
            return made;
        }

        /// <summary>Updates the colours for this frame's fire brightness (0-1).</summary>
        public void ApplyLight(float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            // Brighter fire: more of the warm overlay, and the shadow eases off. The overlay never goes far
            // down, because the moonlit figure under it is blue and would pulse. The steps are too small to be seen.
            SetOpacity(light, ref lightOpacity, Quantize(Mathf.Lerp(LeastLight, 1f, intensity)));
            SetOpacity(shadow, ref shadowOpacity, Quantize(Mathf.Lerp(1f, LeastShadow, intensity)));
        }

        /// <summary>Sets an element's opacity only if it changed (each change re-lays out and repaints).</summary>
        internal static void SetOpacity(VisualElement e, ref float current, float value)
        {
            if (Mathf.Approximately(current, value)) return;
            current = value;
            e.style.opacity = value;
        }

        private const float LeastLight = .5f, LeastShadow = .72f;
        private static float Quantize(float v) => Mathf.Round(v * 64f) / 64f;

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
            Forget(dyed);
            dyed = null;
        }
    }
}
