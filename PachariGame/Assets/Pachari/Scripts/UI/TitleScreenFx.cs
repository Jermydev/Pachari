using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace Pachari.UI
{
    /// <summary>
    /// The title (profile select) screen's retro dressing: a pixel-font title, a rotating
    /// splash line typed in the upper left, embers rising from the camp fire, a flickering dithered
    /// fire glow, a bobbing logo, a slow backdrop drift, CRT scanlines and a dithered vignette.
    /// Everything is drawn in chunky texels (<see cref="Texel"/> screen pixels each).
    /// </summary>
    public sealed class TitleScreenFx : IDisposable
    {
        private const int Texel = 3;
        private const int EmberCount = 56;
        private const float TypeSpeed = 30f;   // characters per second
        private const float HoldTime = 3.8f;   // seconds a finished line stays
        private const float GlitchTime = 0.28f;

        private static readonly string[] Lines =
        {
            "THE FIRE NEVER GOES OUT",
            "NOW WITH 100% MORE LOGS",
            "YOUR PICKAXE MISSES YOU",
            "OFFLINE? THE GRIND ISN'T.",
            "AFK IS A LIFESTYLE",
            "99 IS ONLY THE BEGINNING",
            "THE GLOAM PEDDLER IS WATCHING",
            "BRING SNACKS TO THE RAID",
            "CHOP PINE. FEEL FINE.",
            "FOUR SEATS. ONE FIRE.",
            "NO DRAGONS WERE HARMED... YET",
            "GRIND NOW, FLEX LATER",
            "1,000 BANK SLOTS. STILL NOT ENOUGH.",
            "LEGENDARY DROPS SOLD SEPARATELY",
            "THE LOGS REMEMBER",
            "SKILL SURGE INCOMING!",
            "FORGED BY FIRELIGHT",
            "WARM HANDS, COLD STEEL",
            "EVERY ORE HAS A STORY",
            "THE WOODS ARE NEVER QUIET",
            "KEEP THE EMBERS ALIVE",
            "BUILT ONE LOG AT A TIME",
            "PIXELS FORGED IN THE DARK",
            "HUNGRY? COOK SOMETHING.",
            "THE WATCHTOWER SEES ALL",
            "CRAFT. CHOP. REPEAT.",
            "STILL GATHERING WHILE YOU SLEEP",
            "48 HOURS OF OFFLINE GAINS!",
            "MASTERY IS A MARATHON",
            "SHARPEN THE AXE FIRST",
            "ROCKS: NOW EXTRA ROCKY",
            "DON'T PET THE CAMPFIRE",
            "100% HAND-CRAFTED GRIND",
            "SIT BY THE FIRE A WHILE",
            "THE FOREST HAS EYES",
            "GOLD DOESN'T GROW ON TREES. LOGS DO.",
            "ONE MORE ACTION. JUST ONE.",
            "THE NIGHT IS LONG. THE XP IS LONGER.",
            "SMELTED WITH LOVE",
            "RAIDS ARE BETTER WITH FRIENDS",
        };

        private enum SplashPhase { Typing, Holding, Glitching }

        private sealed class Ember
        {
            public VisualElement Element;
            public float X, Y, Speed, Sway, Phase, Life, MaxLife;
            public int Size;
        }

        private readonly VisualElement screen;
        private readonly VisualElement backdrop, logo, glow, fade, roll;
        private readonly VisualElement splashBox, splashClip, cursor;
        // The logo's flame, animated: frames cut from the logo (Resources/LogoFire, made in
        // Blender from pachari_campfire_logo.png), laid exactly over the still flame.
        private const float LogoFireFps = 10f;
        private static readonly Rect LogoFireRect = new(588f / 1536f, 168f / 1024f, 360f / 1536f, 360f / 1024f);
        private const float LogoAspect = 1536f / 1024f;
        private readonly VisualElement logoFire;
        // The logo breathes: it grows and shrinks smoothly once every LogoBeat seconds, and the
        // gold halo behind it brightens and dims with it.
        private const float LogoBeat = 2.2f;
        private readonly VisualElement logoHalo;
        private readonly Texture2D[] logoFireFrames;
        private int logoFireFrame = -1;
        private readonly PixelLabel title, splash, footer;
        private readonly Ember[] embers = new Ember[EmberCount];
        private readonly List<Texture2D> textures = new();
        private readonly List<string> deck = new();
        private readonly List<string> extraLines = new();
        private readonly IVisualElementScheduledItem ticker;
        private float time;
        private float width = 1920, height = 1080;
        private int splashScale = 3;

        private string line = "";
        private SplashPhase phase;
        private float phaseTime;
        private int shown = -1;

        public TitleScreenFx(VisualElement screen)
        {
            this.screen = screen;
            backdrop = screen.Q(className: "profile-screen__backdrop");
            logo = screen.Q(className: "profile-screen__logo");
            var shade = screen.Q(className: "profile-screen__shade");
            var content = screen.Q(className: "profile-screen__content");

            // Sized so one dither cell is about one texel on a 1080p screen.
            glow = Layer("title-fx__glow", Dithered(360, 240, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v * 1.4f);
                float a = Mathf.Clamp01(1f - d);
                return a * a * 0.3f;
            }, new Color32(255, 128, 40, 255), 12));
            screen.Insert(screen.IndexOf(shade) + 1, glow);

            var emberLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            emberLayer.AddToClassList("title-fx__layer");
            screen.Insert(screen.IndexOf(glow) + 1, emberLayer);
            for (int i = 0; i < EmberCount; i++)
            {
                var e = new Ember { Element = new VisualElement { pickingMode = PickingMode.Ignore } };
                e.Element.AddToClassList("title-fx__ember");
                emberLayer.Add(e.Element);
                embers[i] = e;
                Respawn(e, Random.value);
            }

            var vignette = Layer("title-fx__vignette", Dithered(640, 360, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v) / 1.42f;
                return Mathf.Clamp01((d - 0.42f) / 0.58f) * 0.46f;
            }, new Color32(4, 5, 8, 255), 12));
            screen.Insert(screen.IndexOf(content), vignette);

            logoHalo = Layer("title-fx__halo", Dithered(300, 200, (u, v) =>
            {
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                return a * a * 0.6f;
            }, new Color32(255, 196, 92, 255), 12));
            screen.Insert(screen.IndexOf(content), logoHalo);

            // CRT: fine scanlines over everything, and a faint bright band rolling down.
            var scanTex = Track(new Texture2D(1, 2, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat });
            scanTex.SetPixels32(new[] { new Color32(0, 0, 0, 24), new Color32(0, 0, 0, 0) });
            scanTex.Apply(false, true);
            var scan = new VisualElement { pickingMode = PickingMode.Ignore };
            scan.AddToClassList("title-fx__layer");
            scan.style.backgroundImage = new StyleBackground(scanTex);
            scan.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.Repeat);
            // One tile as wide as the screen: small ones are a square each, and there were 160,000 of them.
            scan.style.backgroundSize = new BackgroundSize(Length.Percent(100), new Length(4));
            screen.Add(scan);
            roll = Layer("title-fx__roll", Dithered(2, 64, (u, v) => Mathf.Clamp01(1f - Mathf.Abs(v)),
                new Color32(255, 220, 170, 255), 32));
            screen.Add(roll);

            fade = new VisualElement { pickingMode = PickingMode.Ignore };
            fade.AddToClassList("title-fx__fade");
            screen.Add(fade);

            logoFireFrames = Resources.LoadAll<Texture2D>("LogoFire");
            Array.Sort(logoFireFrames, (x, y) => string.CompareOrdinal(x.name, y.name));
            if (logo != null && logoFireFrames.Length > 0)
            {
                logoFire = new VisualElement { pickingMode = PickingMode.Ignore };
                logoFire.AddToClassList("title-fx__logo-fire");
                PixelLabel.StretchBackground(logoFire);
                logo.Add(logoFire);
                logo.RegisterCallback<GeometryChangedEvent>(_ => PlaceLogoFire());
            }

            title = new PixelLabel();
            title.SetText("CHOOSE YOUR PROFILE", PixelText.Gold);
            screen.Q("title-pixel")?.Add(title);

            splashBox = screen.Q("title-splash");
            splashClip = new VisualElement { pickingMode = PickingMode.Ignore };
            splashClip.AddToClassList("splash__clip");
            splash = new PixelLabel();
            splash.style.position = Position.Absolute;
            splash.style.left = 0;
            splash.style.top = 0;
            splashClip.Add(splash);
            cursor = new VisualElement { pickingMode = PickingMode.Ignore };
            cursor.AddToClassList("splash__cursor");
            splashBox?.Add(splashClip);
            splashBox?.Add(cursor);

            footer = new PixelLabel();
            footer.SetText("A WORLD THAT KEEPS MOVING WHILE YOU'RE AWAY", PixelText.Gold);
            screen.Q("title-footer")?.Add(footer);

            screen.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            ticker = screen.schedule.Execute(() => Tick(0.033f)).Every(33);
            NextLine();
        }

        /// <summary>Lines that only make sense right now ("WELCOME BACK, ASH!"), mixed into the deck.</summary>
        public void SetExtraLines(IEnumerable<string> lines)
        {
            extraLines.Clear();
            extraLines.AddRange(lines);
            deck.Clear();
        }

        /// <summary>Plays the fade-in and starts on a fresh line; call each time the screen opens.</summary>
        public void Show()
        {
            fade.RemoveFromClassList("title-fx__fade--out");
            screen.schedule.Execute(() => fade.AddToClassList("title-fx__fade--out")).ExecuteLater(30);
            NextLine();
            ticker.Resume();
        }

        public void Hide() => ticker.Pause();

        private void OnGeometry(GeometryChangedEvent evt)
        {
            width = Mathf.Max(1, screen.resolvedStyle.width);
            height = Mathf.Max(1, screen.resolvedStyle.height);
            int scale = Mathf.Clamp(Mathf.FloorToInt(height / 260f), 2, 4);
            while (scale > 1 && title.TexelWidth * scale > width * 0.9f) scale--;
            title.Scale = scale;

            footer.Scale = width - 72f >= footer.TexelWidth * 2 ? 2 : 1;
            LayoutSplash();
        }

        // Splash text ------------------------------------------------------------------------

        private void NextLine()
        {
            if (deck.Count == 0)
            {
                deck.AddRange(Lines);
                deck.AddRange(extraLines);
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (deck[i], deck[j]) = (deck[j], deck[i]);
                }
                // Lines for this moment go first, so they're seen.
                foreach (var extra in extraLines)
                {
                    deck.Remove(extra);
                    deck.Add(extra);
                }
            }
            line = deck[^1];
            deck.RemoveAt(deck.Count - 1);
            splash.SetText(line, PixelText.Ember);
            phase = SplashPhase.Typing;
            phaseTime = 0;
            shown = -1;
            LayoutSplash();
        }

        private void LayoutSplash()
        {
            if (splashBox == null) return;
            // Reserve the top edge when the music control is visible.
            float available = Mathf.Max(1f, Mathf.Min(width * .46f, height * .54f));
            splashScale = Mathf.Max(2, Mathf.Clamp(Mathf.FloorToInt(height / 260f), 2, 4) - 1);
            while (splashScale > 1 && (splash.TexelWidth + 6) * splashScale > available) splashScale--;
            // Position the rotated bounds, including the widest point of the pulse.
            float w = (splash.TexelWidth + 6) * splashScale;
            float h = splash.TexelHeight * splashScale;
            var music = screen.Q<Button>("title-music");
            float inset = music != null && music.style.display != DisplayStyle.None ? 100f : 36f;
            splashBox.style.right = 34f + h * .15f;
            splashBox.style.top = inset + w * .15f;
            splash.Scale = splashScale;
            splashBox.style.width = splash.TexelWidth * splashScale + 6 * splashScale;
            splashBox.style.height = splash.TexelHeight * splashScale;
            cursor.style.width = 4 * splashScale;
            cursor.style.height = PixelText.GlyphHeight * splashScale;
            cursor.style.top = PixelText.Pad * splashScale;
            shown = -1;
        }

        private float stillFor;

        private void TickSplash(float dt)
        {
            if (splashBox == null) return;
            phaseTime += dt;
            int chars = line.Length;
            switch (phase)
            {
                case SplashPhase.Typing:
                    chars = Mathf.Min(line.Length, Mathf.FloorToInt(phaseTime * TypeSpeed));
                    if (chars >= line.Length) { phase = SplashPhase.Holding; phaseTime = 0; }
                    break;
                case SplashPhase.Holding:
                    if (phaseTime >= HoldTime) { phase = SplashPhase.Glitching; phaseTime = 0; }
                    break;
                case SplashPhase.Glitching:
                    if (phaseTime >= GlitchTime) { NextLine(); return; }
                    break;
            }

            if (chars != shown)
            {
                shown = chars;
                int texels = chars >= line.Length ? splash.TexelWidth
                    : PixelText.Pad + PixelText.MeasureInk(line.Substring(0, chars)) + (chars > 0 ? 2 : 0);
                splashClip.style.width = texels * splashScale;
                cursor.style.left = (chars > 0 ? texels : PixelText.Pad) * splashScale;
            }

            // Minecraft-style tilt and throb; a glitchy shake as the line leaves.
            float throb = 1f + 0.045f * Mathf.Abs(Mathf.Sin(time * 3.6f));
            float jitterX = 0, jitterY = 0;
            if (phase == SplashPhase.Glitching)
            {
                jitterX = Random.Range(-2, 3) * splashScale;
                jitterY = Random.Range(-1, 2) * splashScale;
                splashBox.style.opacity = Random.value < 0.35f ? 0.15f : 1f - phaseTime / GlitchTime * 0.6f;
            }
            else splashBox.style.opacity = 1;
            splashBox.style.rotate = new Rotate(16f);
            splashBox.style.scale = new Scale(new Vector3(throb, throb, 1));
            float bounce = 6f * Mathf.Abs(Mathf.Sin(time * 3.6f));
            splashBox.style.translate = new Translate(-bounce * .3f + jitterX, bounce + jitterY);

            bool blinkOn = phase == SplashPhase.Typing || Mathf.Repeat(time, 0.9f) < 0.5f;
            cursor.style.display = blinkOn && phase != SplashPhase.Glitching ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Ambience ---------------------------------------------------------------------------

        private void Tick(float dt)
        {
            time += dt;
            TickSplash(dt);

            // "Background motion" off: everything behind the buttons stops, once it has been put in its place.
            stillFor = Pachari.Game.GameSettings.BackgroundMotion ? 0f : stillFor + dt;
            if (stillFor > 0.5f) return;

            // Fire glow: two noise rates for an uneven, living flicker.
            float flicker = Mathf.PerlinNoise(time * 2.3f, 0.3f) * 0.6f + Mathf.PerlinNoise(time * 9f, 4.1f) * 0.4f;
            glow.style.opacity = 0.55f + flicker * 0.25f;

            // The logo floats, snapped to whole texels; the backdrop drifts very slowly.
            float bob = Mathf.Round(Mathf.Sin(time * 1.4f) * 2f) * 2f;
            float beat = LogoPulse(out float flare);
            if (logo != null)
            {
                logo.style.translate = new Translate(0, bob);
                logo.style.scale = new Scale(new Vector3(beat, beat, 1));
                PlaceHalo(bob, beat, flare);
            }
            if (backdrop != null)
            {
                backdrop.style.scale = new Scale(new Vector3(1.025f, 1.025f, 1));
                backdrop.style.translate = new Translate(Mathf.Round(Mathf.Sin(time * 0.06f) * 14f), Mathf.Round(Mathf.Cos(time * 0.045f) * 6f));
            }
            if (logoFire != null)
            {
                int frame = Mathf.FloorToInt(time * LogoFireFps) % logoFireFrames.Length;
                if (frame != logoFireFrame)
                {
                    logoFireFrame = frame;
                    logoFire.style.backgroundImage = new StyleBackground(logoFireFrames[frame]);
                }
            }
            float warm = 0.88f + flicker * 0.12f;
            title.style.unityBackgroundImageTintColor = new Color(1f, 0.93f + 0.07f * warm, 0.85f + 0.15f * warm, 1f);

            // Rolling CRT band.
            float rollY = Mathf.Repeat(time * 0.11f, 1.3f) - 0.15f;
            roll.style.top = Length.Percent(rollY * 100f);

            foreach (var e in embers) TickEmber(e, dt);
        }

        private void Respawn(Ember e, float age = 0)
        {
            e.X = 0.5f + Random.Range(-0.09f, 0.09f);
            e.Y = 0.6f + Random.Range(-0.02f, 0.05f);
            e.Speed = Random.Range(0.045f, 0.12f);
            e.Sway = Random.Range(0.004f, 0.02f);
            e.Phase = Random.value * 10f;
            e.MaxLife = Random.Range(3.5f, 8f);
            e.Life = e.MaxLife * age;
            e.Size = Random.value < 0.25f ? 2 : 1;
            e.Element.style.width = e.Size * Texel;
            e.Element.style.height = e.Size * Texel;
        }

        private void TickEmber(Ember e, float dt)
        {
            e.Life += dt;
            if (e.Life >= e.MaxLife) Respawn(e);
            float t = e.Life / e.MaxLife;
            e.Y -= e.Speed * dt;
            e.X += Mathf.Sin(time * 1.7f + e.Phase) * e.Sway * dt + 0.004f * dt;
            if (e.Y < -0.02f) Respawn(e);
            float px = Mathf.Round(e.X * width / Texel) * Texel;
            float py = Mathf.Round(e.Y * height / Texel) * Texel;
            e.Element.style.translate = new Translate(px, py);

            // Hot yellow, cooling through orange to a dull red.
            Color hot = new Color(1f, 0.93f, 0.55f), mid = new Color(1f, 0.55f, 0.16f), cold = new Color(0.62f, 0.16f, 0.08f);
            var color = t < 0.4f ? Color.Lerp(hot, mid, t / 0.4f) : Color.Lerp(mid, cold, (t - 0.4f) / 0.6f);
            bool twinkle = Mathf.PerlinNoise(time * 6f, e.Phase) > 0.62f;
            e.Element.style.backgroundColor = twinkle ? Color.Lerp(color, Color.white, 0.5f) : color;
            float fadeIn = Mathf.Clamp01(t / 0.08f), fadeOut = Mathf.Clamp01((1f - t) / 0.35f);
            e.Element.style.opacity = fadeIn * fadeOut;
        }

        /// <summary>The logo's scale now (about 1), and how bright the halo is (0 to 1): a steady,
        /// smooth breath in and out, so the logo always looks alive.</summary>
        private float LogoPulse(out float flare)
        {
            float wave = Mathf.Sin(time * Mathf.PI * 2f / LogoBeat); // -1..1
            flare = wave * 0.5f + 0.5f;
            return 1f + wave * 0.04f;
        }

        private void PlaceHalo(float bob, float beat, float flare)
        {
            var box = logo.layout;
            if (float.IsNaN(box.width) || box.width <= 0) return;
            var center = screen.WorldToLocal(logo.parent.LocalToWorld(box.center));
            float w = box.width * 1.25f * (0.95f + flare * 0.1f), h = box.height * 1.15f * (0.95f + flare * 0.1f);
            logoHalo.style.left = center.x - w / 2f;
            logoHalo.style.top = center.y - h / 2f + bob - box.height * 0.08f;
            logoHalo.style.width = w;
            logoHalo.style.height = h;
            logoHalo.style.opacity = 0.2f + flare * 0.3f;
        }

        /// <summary>Puts the flame frames over the flame in the logo, which is drawn scale-to-fit (letterboxed).</summary>
        private void PlaceLogoFire()
        {
            float w = logo.resolvedStyle.width, h = logo.resolvedStyle.height;
            if (w <= 0 || h <= 0) return;
            float drawW = Mathf.Min(w, h * LogoAspect), drawH = drawW / LogoAspect;
            float x0 = (w - drawW) / 2f, y0 = (h - drawH) / 2f;
            logoFire.style.left = x0 + LogoFireRect.x * drawW;
            logoFire.style.top = y0 + LogoFireRect.y * drawH;
            logoFire.style.width = LogoFireRect.width * drawW;
            logoFire.style.height = LogoFireRect.height * drawH;
        }

        // Textures ---------------------------------------------------------------------------

        private VisualElement Layer(string className, Texture2D texture)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("title-fx__layer");
            layer.AddToClassList(className);
            layer.style.backgroundImage = new StyleBackground(texture);
            PixelLabel.StretchBackground(layer);
            return layer;
        }

        private static readonly int[,] Bayer =
        {
            { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 },
        };

        /// <summary>
        /// A small texture whose alpha follows <paramref name="alpha"/> (u, v from -1 to 1),
        /// cut into a few hard steps with ordered dithering between them: the 32-bit look.
        /// </summary>
        private Texture2D Dithered(int w, int h, Func<float, float, float> alpha, Color32 color, int steps)
        {
            var texture = Track(new Texture2D(w, h, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Clamp01(alpha(u, v)) * steps;
                    int level = Mathf.FloorToInt(a);
                    if (a - level > (Bayer[y & 3, x & 3] + 0.5f) / 16f) level++;
                    pixels[y * w + x] = new Color32(color.r, color.g, color.b, (byte)(255 * Mathf.Clamp01(level / (float)steps)));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Texture2D Track(Texture2D texture)
        {
            textures.Add(texture);
            return texture;
        }

        public void Dispose()
        {
            ticker?.Pause();
            screen.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            title.Release();
            splash.Release();
            footer.Release();
            foreach (var texture in textures)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            textures.Clear();
        }
    }
}
