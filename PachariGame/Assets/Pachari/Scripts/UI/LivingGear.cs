using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// A weapon or a piece of armor whose light is alive (GearEffects says how). It is drawn again into a texture a little larger than its picture,
    /// so that flames and lightning have room, and everything in it follows from the time alone. "Down" is given with every drawing: so flames climb
    /// also when a hand turns the weapon. What comes loose from it is GearAir's. Where it glows is found once, from the painted colours; there is no file besides the picture.
    /// </summary>
    public sealed class LivingGear : IDisposable
    {
        public const string ShaderFile = "Pachari/Scenes/LivingGear";
        /// <summary>Height of every picture and the room around it, in the units of GearEffect.</summary>
        public const float Tall = 256f, Margin = 24f;
        public const float NoHit = 100f;
        private const int MostLines = 24, Reach = 2;
        private const float Round = 3600f;

        private static readonly int Size = Shader.PropertyToID("_Size"), Kind = Shader.PropertyToID("_Kind"), DownIs = Shader.PropertyToID("_Down"), Now = Shader.PropertyToID("_Now"),
            Joint = Shader.PropertyToID("_Joint"), Arc = Shader.PropertyToID("_Arc"), Star = Shader.PropertyToID("_Star"), Leaf = Shader.PropertyToID("_Leaf");
        private static Shader shader;

        private readonly Texture2D picture;
        private readonly GearEffect effect;
        private readonly bool onlyGlow;
        private readonly Material material;
        private readonly RenderTexture fields;
        private RenderTexture flow, nextFlow; // the way of a running light, and the one that is made from it
        private int flowLeft;                 // passes until it is known
        private const float QuietInAList = .6f; // how strong the light around a rare one is there, beside a legendary one

        private readonly float width, margin = Margin;
        private readonly bool isSmall;

        /// <summary>For a small one: the size of its painted squares, and how many points of free room are around it.</summary>
        internal float Grain { get; }
        internal int Room { get; }
        private readonly GearTimes times;
        private bool isCalm; // it was drawn without any light, and nothing changes until the next one

        /// <summary>The piece as it looks at this moment, with room around it.</summary>
        public RenderTexture Image { get; }

        /// <summary>False after the graphics card lost its memory: make a new one.</summary>
        public bool IsWhole => (Image == null || Image.IsCreated()) && fields.IsCreated() && (flow == null || flow.IsCreated()) && (nextFlow == null || nextFlow.IsCreated());

        /// <summary>How often anything was really drawn.</summary>
        public static int Drawn { get; private set; }

        /// <summary>How often any part of a way for the light was drawn.</summary>
        public static int FlowDrawn { get; private set; }

        /// <summary>The living form of a picture; null when it is an ordinary one, or this device cannot show it. On phones only its light lives.</summary>
        public static LivingGear For(Texture2D picture) => For(picture, Application.isMobilePlatform);

        internal static LivingGear For(Texture2D picture, bool onlyGlow)
        {
            if (picture == null || GearEffects.For(picture.name) is not { } effect) return null;
            return For(picture, effect, onlyGlow);
        }

        private static LivingGear For(Texture2D picture, GearEffect effect, bool onlyGlow)
        {
            if (shader == null) shader = Resources.Load<Shader>(ShaderFile);
            if (effect.Kind == GearGlow.Light && !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)) return null;
            return shader == null || !shader.isSupported ? null : new LivingGear(picture, effect, onlyGlow);
        }

        /// <summary>For a list: so many points high, and drawn into a place of a texture that many share (SmallGear). Its squares are never smaller than a point.</summary>
        internal static LivingGear Small(Texture2D picture, GearEffect effect, int high)
        {
            if (shader == null) shader = Resources.Load<Shader>(ShaderFile);
            if (effect.Kind == GearGlow.Light && !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)) return null;
            return shader == null || !shader.isSupported ? null : new LivingGear(picture, effect, false, high);
        }

        // The shader is one small program for each of these (its keywords).
        private static string ProgramOf(GearEffect effect) => effect.HasRoots ? "ROOTS" : effect.Kind.ToString().ToUpperInvariant();

        /// <summary>
        /// Draws every kind of light once, tiny and one step at a time, for the title screen. The first time on a PC the graphics card needs a moment
        /// for each program: otherwise the first card of a special piece would stand still for that long.
        /// </summary>
        internal static IEnumerator ReadyAhead()
        {
            if (Application.isMobilePlatform || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            var kinds = GearEffects.Everyone.GroupBy(ProgramOf).Select(k => k.First()).ToList();
            yield return null;
            if (shader == null) shader = Resources.Load<Shader>(ShaderFile);
            yield return null;
            var tiny = new Texture2D(4, 4) { hideFlags = HideFlags.HideAndDontSave };
            foreach (var kind in kinds)
            {
                using var gear = For(tiny, kind, false);
                yield return null;
                gear?.Draw(0f, NoHit, Vector2.up);
                yield return null;
            }
            Remove(tiny);
        }

        private LivingGear(Texture2D picture, GearEffect effect, bool onlyGlow, int small = 0)
        {
            isSmall = small > 0;
            int high = isSmall ? small : picture.height, wide = isSmall ? Mathf.RoundToInt(small * picture.width / (float)picture.height) : picture.width;
            this.picture = picture;
            this.effect = effect;
            this.onlyGlow = onlyGlow;
            times = new GearTimes(effect, onlyGlow, isSmall);
            width = Tall * picture.width / picture.height;
            Room = Mathf.RoundToInt(Margin * high / Tall);
            Grain = isSmall ? Mathf.Max(effect.Grain, Tall / high) : effect.Grain;
            if (isSmall) margin = Room * Tall / high; // to the point
            else
            {
                Image = Texture(wide + 2 * Room, high + 2 * Room, RenderTextureReadWrite.sRGB);
                Image.name = picture.name + " (living)";
                Image.filterMode = picture.filterMode;
                Image.useMipMap = Image.autoGenerateMips = true; // it is often shown much smaller than it was painted
                Image.Create();
            }
            fields = Texture(wide + 2 * Room, high + 2 * Room, RenderTextureReadWrite.Linear);
            fields.filterMode = FilterMode.Point;
            fields.Create();

            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.EnableKeyword(ProgramOf(effect));
            material.SetVector(Size, new Vector4(width, Tall, margin, 0f));
            material.SetVector("_Colour", effect.Colour.linear);
            material.SetVector("_Bright", effect.Bright.linear);
            material.SetVector("_Key", effect.Key); // compared as the eye sees it
            material.SetVector("_Way", new Vector4(effect.From.x, effect.From.y, effect.To.x, effect.To.y));
            material.SetVector("_Cord", effect.Cord);
            material.SetVector("_More", new Vector4(effect.Climb, effect.OnlyKey ? 1f : 0f, isSmall ? 1f : 0f, isSmall ? Mathf.Max(0f, Mathf.Log(picture.height / (float)high, 2f)) : 0f));
            // Fire climbs from whatever is nearly half alive, and it may not climb from a haft.
            if (isSmall) material.SetVector("_Small", new Vector4((effect.IsBig ? 1f : QuietInAList) * effect.Small, Grain, effect.Kind == GearGlow.Fire ? .4f : Mathf.Clamp01(.4f * effect.Small)));
            material.SetVector(DownIs, new Vector4(0f, 1f, 0f, effect.Width));
            var lines = new Vector4[MostLines];
            int made = 0;
            foreach (var line in effect.Lines) for (int i = 1; i < line.Length && made < MostLines; i++) lines[made++] = new Vector4(line[i - 1].x, line[i - 1].y, line[i].x, line[i].y);
            material.SetVectorArray("_Line", lines);
            material.SetVector("_LineCount", new Vector4(made, effect.OnlyAlongLines ? 1f : 0f));

            var rough = RenderTexture.GetTemporary(fields.descriptor);
            rough.filterMode = FilterMode.Point;
            Blit(rough, 0);
            material.SetTexture("_Fields", rough);
            Blit(fields, 1);
            material.SetTexture("_Fields", fields);
            RenderTexture.ReleaseTemporary(rough);
            if (effect.Kind == GearGlow.Light) StartFlow();
        }

        // How far the light has to run from its wells to every place, when it is three times as fast along what is painted for it as beside it.
        // Each pass carries it two squares further, so the longest way of any picture is found. That takes about 150 of them: Prepare does a few at a time.
        private void StartFlow()
        {
            var wells = new Vector4[8];
            for (int i = 0; i < Mathf.Min(wells.Length, effect.Wells.Length); i++) wells[i] = effect.Wells[i];
            material.SetVectorArray("_Well", wells);
            material.SetVector("_Reach", new Vector4(effect.Wells.Length, (Tall + 2f * margin) / fields.height));
            RenderTexture Fresh() => new(fields.width, fields.height, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave, name = "gear flow" };
            (flow, nextFlow) = (Fresh(), Fresh());
            Blit(flow, 3);
            flowLeft = (fields.height + Reach - 1) / Reach;
        }

        /// <summary>Works out so many more steps of the way its light runs. True when everything is known and it can be shown; at once for all pieces without such a light.</summary>
        public bool Prepare(int steps)
        {
            for (; flowLeft > 0 && steps > 0; flowLeft--, steps--)
            {
                material.SetTexture("_Flow", flow);
                Blit(nextFlow, 4);
                (flow, nextFlow) = (nextFlow, flow);
                FlowDrawn++;
            }
            if (flowLeft > 0) return false;
            if (nextFlow == null) return true;
            nextFlow.Release();
            Remove(nextFlow);
            nextFlow = null;
            material.SetTexture("_Flow", flow);
            return true;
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

        /// <summary>Draws it as it is after so many seconds, so long after a hit, with "down" as the picture sees it. False when nothing had to be drawn.</summary>
        public bool Draw(float seconds, float sinceHit, Vector2 down)
        {
            if (picture == null) return false;
            Prepare(int.MaxValue);
            if (!Set(seconds, false, sinceHit, down)) return false;
            Blit(Image, 2);
            Drawn++;
            return true;
        }

        /// <summary>Tells the shader about this moment. False when nothing has to be drawn again.</summary>
        internal bool Set(float seconds, bool always) => Set(seconds, always, NoHit, Vector2.up);

        private bool Set(float seconds, bool always, float sinceHit, Vector2 down)
        {
            if (picture == null) return false;
            float t = Mathf.Repeat(seconds, Round), flare = effect.IsBig ? GearTimes.Flare(sinceHit) : 0f;
            var now = times.At(t);
            bool calm = !isSmall && effect.Kind == GearGlow.Shine && now.y <= 0f && times.Stars[0].w <= 0f;
            if (calm && isCalm && !always) return false;
            isCalm = calm;

            down = down.sqrMagnitude > .0001f ? down.normalized : Vector2.up; // the picture's y runs downwards
            material.SetVector(Size, new Vector4(width, Tall, margin, t));
            material.SetVector(Kind, new Vector4(0f, Grain, effect.Strength, flare));
            material.SetVector(DownIs, new Vector4(down.x, down.y, onlyGlow ? 0f : 1f, effect.Width));
            material.SetVector(Now, now);
            if (!onlyGlow && effect.Kind == GearGlow.Storm)
            {
                material.SetVector(Arc, times.Jump(t, sinceHit, flare));
                material.SetVectorArray(Joint, times.Joints);
            }
            else if (!onlyGlow && effect.HasRoots)
            {
                times.Grow(t);
                material.SetVectorArray(Joint, times.Joints);
                material.SetVectorArray(Leaf, times.Leaves);
            }
            material.SetVectorArray(Star, times.Stars);
            return true;
        }

        /// <summary>Draws a small one into its place of the texture that is set now, by GL.LoadOrtho.</summary>
        internal void DrawInto(Rect place)
        {
            material.mainTexture = picture;
            material.SetPass(2);
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(place.xMin, place.yMin, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(place.xMin, place.yMax, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(place.xMax, place.yMax, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(place.xMax, place.yMin, 0f);
            GL.End();
        }

        /// <summary>The size of its drawing with the room around it, and that room, in the units of GearEffect.</summary>
        internal (Vector2 whole, float room) Drawing => (new Vector2(width + 2f * margin, Tall + 2f * margin), margin);

        public void Dispose()
        {
            foreach (var texture in new[] { Image, fields, flow, nextFlow }) if (texture != null) { texture.Release(); Remove(texture); }
            Remove(material);
        }

        internal static void Remove(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
