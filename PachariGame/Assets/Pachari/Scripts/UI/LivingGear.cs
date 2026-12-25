using System;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// A weapon or a piece of armor whose light is alive (GearEffects says how). It is drawn again into a texture a little larger than its picture,
    /// so that embers and mist have room, and everything in it follows from the time alone. "Down" is given with every drawing: so embers rise
    /// and mist sinks also when a hand turns the weapon. Where it glows is found once, from the painted colours; there is no file besides the picture.
    /// </summary>
    public sealed class LivingGear : IDisposable
    {
        public const string ShaderFile = "Pachari/Scenes/LivingGear";
        /// <summary>Height of every picture and the room around it, in the units of GearEffect.</summary>
        public const float Tall = 256f, Margin = 48f;
        public const float FlareSeconds = .55f, NoHit = 100f;
        public const int MostSparks = 32;
        private const int MostLines = 24, Arcs = 4, Joints = 11, IdleEmbers = 13, IdleCrystals = 7, HitSparks = 16, IdleMotes = 5;
        private const float Round = 3600f, ShineEvery = 4.6f, ShineRuns = 1.05f, GlintEnds = 1.5f, RimeEvery = 6.5f;

        private static readonly int Size = Shader.PropertyToID("_Size"), Kind = Shader.PropertyToID("_Kind"), DownIs = Shader.PropertyToID("_Down"), Now = Shader.PropertyToID("_Now"),
            Joint = Shader.PropertyToID("_Joint"), Arc = Shader.PropertyToID("_Arc"), Spark = Shader.PropertyToID("_Spark"), SparkColour = Shader.PropertyToID("_SparkColour"), SparkCount = Shader.PropertyToID("_SparkCount");
        private static Shader shader;

        private readonly Texture2D picture;
        private readonly GearEffect effect;
        private readonly bool onlyGlow;
        private readonly Material material;
        private readonly RenderTexture fields;
        private readonly float width;
        private readonly Vector4[] joints = new Vector4[Arcs * Joints], sparks = new Vector4[MostSparks], colours = new Vector4[MostSparks];
        private int count;
        private bool isCalm; // it was drawn without any light, and nothing changes until the next one

        /// <summary>The piece as it looks at this moment, with room around it.</summary>
        public RenderTexture Image { get; }

        /// <summary>False after the graphics card lost its memory: make a new one.</summary>
        public bool IsWhole => Image.IsCreated() && fields.IsCreated();

        /// <summary>How often anything was really drawn.</summary>
        public static int Drawn { get; private set; }

        /// <summary>The living form of a picture; null when it is an ordinary one, or this device cannot show it. On phones only its light lives.</summary>
        public static LivingGear For(Texture2D picture) => For(picture, Application.isMobilePlatform);

        internal static LivingGear For(Texture2D picture, bool onlyGlow)
        {
            if (picture == null || GearEffects.For(picture.name) is not { } effect) return null;
            if (shader == null) shader = Resources.Load<Shader>(ShaderFile);
            return shader == null || !shader.isSupported ? null : new LivingGear(picture, effect, onlyGlow);
        }

        private LivingGear(Texture2D picture, GearEffect effect, bool onlyGlow)
        {
            this.picture = picture;
            this.effect = effect;
            this.onlyGlow = onlyGlow;
            width = Tall * picture.width / picture.height;
            int room = Mathf.RoundToInt(Margin * picture.height / Tall);
            Image = Texture(picture.width + 2 * room, picture.height + 2 * room, RenderTextureReadWrite.sRGB);
            Image.name = picture.name + " (living)";
            Image.filterMode = picture.filterMode;
            Image.useMipMap = Image.autoGenerateMips = true; // it is often shown much smaller than it was painted
            Image.Create();
            fields = Texture(Image.width, Image.height, RenderTextureReadWrite.Linear);
            fields.filterMode = FilterMode.Point;
            fields.Create();

            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetVector(Size, new Vector4(width, Tall, Margin, 0f));
            material.SetVector("_Colour", effect.Colour.linear);
            material.SetVector("_Bright", effect.Bright.linear);
            material.SetVector("_Key", effect.Key); // compared as the eye sees it
            material.SetVector("_Way", new Vector4(effect.From.x, effect.From.y, effect.To.x, effect.To.y));
            material.SetVector("_Cord", effect.Cord);
            material.SetVector("_More", new Vector4(effect.Climb, effect.OnlyKey ? 1f : 0f, effect.NoStar ? 1f : 0f));
            material.SetVector(DownIs, new Vector4(0f, 1f, 0f, effect.Width));
            var lines = new Vector4[MostLines];
            int made = 0;
            foreach (var line in effect.Lines) for (int i = 1; i < line.Length && made < MostLines; i++) lines[made++] = new Vector4(line[i - 1].x, line[i - 1].y, line[i].x, line[i].y);
            material.SetVectorArray("_Line", lines);
            material.SetVector("_LineCount", new Vector4(made, 0f));

            var rough = RenderTexture.GetTemporary(fields.descriptor);
            rough.filterMode = FilterMode.Point;
            Blit(rough, 0);
            material.SetTexture("_Fields", rough);
            Blit(fields, 1);
            material.SetTexture("_Fields", fields);
            RenderTexture.ReleaseTemporary(rough);
        }

        private static RenderTexture Texture(int width, int height, RenderTextureReadWrite colours) =>
            new(width, height, 0, RenderTextureFormat.ARGB32, colours) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };

        private void Blit(RenderTexture into, int pass)
        {
            var before = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            GL.sRGBWrite = into.sRGB;
            Graphics.Blit(picture, into, material, pass);
            GL.sRGBWrite = srgb;
            RenderTexture.active = before;
        }

        /// <summary>How strong the flare is so many seconds after a hit: there at once, then calm again.</summary>
        public static float Flare(float sinceHit)
        {
            if (sinceHit < 0f || sinceHit >= FlareSeconds) return 0f;
            float rise = Mathf.Clamp01(sinceHit / .07f), fall = 1f - Mathf.Clamp01((sinceHit - .1f) / (FlareSeconds - .1f));
            return rise * fall * fall * (3f - 2f * fall);
        }

        /// <summary>Draws it as it is after so many seconds, so long after a hit, with "down" as the picture sees it. False when nothing had to be drawn.</summary>
        public bool Draw(float seconds, float sinceHit, Vector2 down)
        {
            if (picture == null) return false;
            float t = Mathf.Repeat(seconds, Round), flare = effect.Flares ? Flare(sinceHit) : 0f;
            var now = effect.Kind == GearGlow.Shine ? ShineAt(t) : RimeAt(t);
            bool calm = effect.Kind == GearGlow.Shine && now.y <= 0f && now.z <= 0f;
            if (calm && isCalm) return false;
            isCalm = calm;

            down = down.sqrMagnitude > .0001f ? down.normalized : Vector2.up; // the picture's y runs downwards
            material.SetVector(Size, new Vector4(width, Tall, Margin, t));
            material.SetVector(Kind, new Vector4((float)effect.Kind, effect.Grain, effect.Strength, flare));
            material.SetVector(DownIs, new Vector4(down.x, down.y, onlyGlow ? 0f : 1f, effect.Width));
            material.SetVector(Now, now);
            count = 0;
            if (!onlyGlow)
            {
                Fill(t, effect.Flares ? sinceHit : NoHit, down);
                if (effect.Kind == GearGlow.Storm)
                {
                    material.SetVector(Arc, Jump(t, sinceHit, flare));
                    material.SetVectorArray(Joint, joints);
                }
                if (count > 0)
                {
                    material.SetVectorArray(Spark, sparks);
                    material.SetVectorArray(SparkColour, colours);
                }
            }
            material.SetVector(SparkCount, new Vector4(count, 0f));
            Blit(Image, 2);
            Drawn++;
            return true;
        }

        // Where the shine is, how strong, and how strong the glint at the tip.
        private Vector4 ShineAt(float t)
        {
            float at = Mathf.Repeat(t, ShineEvery);
            if (at > GlintEnds) return Vector4.zero;
            float run = Mathf.Clamp01(at / ShineRuns), star = Mathf.InverseLerp(ShineRuns * .8f, ShineRuns, at) * Mathf.InverseLerp(GlintEnds, ShineRuns, at);
            return new Vector4(Mathf.Lerp(-.15f, 1.15f, run * run * (3f - 2f * run)), run < 1f ? 1f : 0f, onlyGlow ? 0f : star);
        }

        private static Vector4 RimeAt(float t)
        {
            float at = Mathf.Repeat(t, RimeEvery) / RimeEvery;
            return new Vector4(Mathf.Lerp(-.2f, 2f, at), 1f - Mathf.InverseLerp(.85f, 1f, at));
        }

        // ---------------------------------------------------------------- small things that fly

        private void Add(Vector2 at, float size, float alpha, Color colour, bool star)
        {
            if (count >= MostSparks || alpha < .02f) return;
            // On the picture's own squares: an odd number of them has its middle in one, an even number between two.
            float grain = effect.Grain, middle = Mathf.RoundToInt(2f * size / grain) % 2 == 0 ? 0f : .5f;
            at = new Vector2(Mathf.Round(at.x / grain - middle) + middle, Mathf.Round(at.y / grain - middle) + middle) * grain;
            sparks[count] = new Vector4(at.x, at.y, size, Mathf.Round(Mathf.Clamp01(alpha) * 8f) / 8f);
            colour = colour.linear;
            colours[count++] = new Vector4(colour.r, colour.g, colour.b, star ? 1f : 0f);
        }

        private static float Chance(int a, int b, int c) => SceneLife.Chance(a, b, c);

        private void Fill(float t, float sinceHit, Vector2 down)
        {
            bool fire = effect.Kind == GearGlow.Fire, frost = effect.Kind == GearGlow.Frost, shadow = effect.Kind == GearGlow.Shadow;
            var side = new Vector2(down.y, -down.x);
            float half = effect.Grain * .5f;
            for (int i = 0; i < (fire ? IdleEmbers : frost ? IdleCrystals : shadow ? IdleMotes : 0); i++)
            {
                float life = (fire ? 2.1f : 3.4f) * (.8f + .5f * Chance(i, 1, 0)), turn = t / life + Chance(i, 2, 0);
                int round = Mathf.FloorToInt(turn);
                float u = turn - round, seen = Mathf.Min(1f, Mathf.Min(u * 6f, (1f - u) * 2.5f));
                var (at, across) = effect.Along(0, .06f + .9f * Chance(i, 3, round));
                at += across * ((Chance(i, 4, round) - .5f) * (effect.Width > 60f ? .9f : .7f) * effect.Width);
                float sway = Mathf.Sin(t * (1.6f + Chance(i, 5, 0)) + i * 2.4f);
                if (shadow) Add(at - down * (24f * u) + side * (sway * 5f * u), half, .8f * seen, Color.Lerp(effect.Bright, effect.Colour, u * 1.4f), false);
                else if (fire) Add(at - down * (8f + 34f * u * (1.6f - .6f * u)) + side * (sway * 5f * u), u < .5f && i % 2 == 0 ? half * 2f : half, .95f * seen, Color.Lerp(effect.Bright, effect.Colour, u * 1.7f), false);
                else
                {
                    float twinkle = .45f + .55f * Mathf.Pow(.5f + .5f * Mathf.Sin(t * 3.1f + i * 1.9f), 2f);
                    Add(at + down * (34f * u) + side * (sway * 4f * u), i % 3 == 0 ? half * 3f : half, .95f * seen * twinkle, effect.Bright, i % 3 == 0);
                }
            }
            if (sinceHit < 0f || sinceHit > .8f) return;
            for (int i = 0; i < HitSparks; i++)
            {
                float life = .45f + .35f * Chance(i, 11, 7), u = sinceHit / life;
                if (u >= 1f) continue;
                int line = i % effect.Lines.Length;
                var (at, across) = effect.Along(line, .1f + .88f * Chance(i, 12, 7));
                float angle = Chance(i, 13, 7) * 2f * Mathf.PI, far = 38f * (1f - (1f - u) * (1f - u)) * (.5f + .5f * Chance(i, 14, 7));
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                at += across * ((Chance(i, 15, 7) - .5f) * effect.Width * .6f) + way * far + down * ((fire ? -8f : 8f) * u * u);
                Add(at, frost && i % 3 == 0 ? half * 3f : i % 4 == 0 ? half * 2f : half, Mathf.Min(1f, (1f - u) * 1.8f), Color.Lerp(effect.Bright, effect.Colour, u * 1.3f), frost && i % 3 == 0);
            }
        }

        // ---------------------------------------------------------------- lightning

        // Three arcs jump along the lines at uneven times; the fourth is the string that swings after a hit.
        private Vector4 Jump(float t, float sinceHit, float flare)
        {
            var bright = Vector4.zero;
            int shape = Mathf.FloorToInt(t * 14f);
            for (int i = 0; i < Arcs - 1; i++)
            {
                float slot = .62f + .23f * i;
                int round = Mathf.FloorToInt(t / slot + i * .37f);
                float lasts = .16f + .16f * Chance(round, i, 21), at = (t / slot + i * .37f - round) * slot - (slot - lasts) * Chance(round, i, 22);
                bool jumps = Chance(round, i, 23) < .62f && at >= 0f && at < lasts, hit = flare > .03f;
                if (!jumps && !hit) continue;
                int line = hit ? i % effect.Lines.Length : Chance(round, i, 24) < .7f ? 0 : effect.Lines.Length - 1;
                float u = hit ? 0f : at / lasts, from = hit ? (i == 2 ? .4f : 0f) : .65f * Chance(round, i, 25) + .12f * u, to = hit ? 1f : Mathf.Min(1f, from + .2f + .22f * Chance(round, i, 26));
                bright[i] = Mathf.Max(jumps ? 1f - .65f * u * u : 0f, Mathf.Clamp01(flare * 1.5f));
                for (int j = 0; j < Joints; j++)
                {
                    float share = j / (Joints - 1f);
                    var (place, across) = effect.Along(line, Mathf.Lerp(from, to, share));
                    float off = (Chance(shape * 31 + j, i, round) - .5f) * 2f * (hit ? 13f : 9f) * Mathf.Sqrt(Mathf.Sin(Mathf.PI * share));
                    joints[i * Joints + j] = place + across * off;
                }
            }
            if (effect.Cord.x != effect.Cord.z && flare > .03f)
            {
                Vector2 a = new(effect.Cord.x, effect.Cord.y), b = new(effect.Cord.z, effect.Cord.w), across = Vector2.Perpendicular((b - a).normalized);
                bright.w = Mathf.Clamp01(flare * 1.2f);
                for (int j = 0; j < Joints; j++)
                {
                    float share = j / (Joints - 1f);
                    joints[(Arcs - 1) * Joints + j] = Vector2.Lerp(a, b, share) + across * (9f * flare * Mathf.Sin(sinceHit * 70f) * Mathf.Sin(Mathf.PI * share));
                }
            }
            return bright;
        }

        public void Dispose()
        {
            foreach (var texture in new[] { Image, fields }) { texture.Release(); Remove(texture); }
            Remove(material);
        }

        private static void Remove(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
