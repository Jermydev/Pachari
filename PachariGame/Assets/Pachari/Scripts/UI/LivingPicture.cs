using System;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// A painted background that moves: flames lick, water runs, plants sway, light breathes (LivingScenes says what, the mask where).
    /// The picture is drawn again into a texture of its own size, each pixel with a colour from a few pixels away, and that texture is
    /// shown over the still one. Without the shader or the mask there is none, and the still picture stays.
    /// Its mask is unpacked beside the game (SceneMaskFile): for the first few hundredths of a second Draw says no and the still picture is seen.
    /// </summary>
    public sealed class LivingPicture : IDisposable
    {
        public const string ShaderFile = "Pachari/Scenes/LivingPicture", MaskFolder = "Pachari/Scenes/";
        /// <summary>The part of the shader for rain and stars.</summary>
        public const string OpenSky = "OPEN_SKY";
        // A small picture is shown twice as large, so it is drawn twice as fine: things in it glide in half pixels.
        private const int SmallPicture = 1000;
        // After an hour the movements begin again: a time that only grows would make them jerk.
        private const float Round = 3600f;

        private static readonly int PieceA = Shader.PropertyToID("_PieceA"), PieceB = Shader.PropertyToID("_PieceB"), PieceC = Shader.PropertyToID("_PieceC");
        private static readonly int Mask = Shader.PropertyToID("_Mask"), Size = Shader.PropertyToID("_Size"), LightA = Shader.PropertyToID("_LightA"), LightB = Shader.PropertyToID("_LightB"), GlowC = Shader.PropertyToID("_GlowC");
        private static readonly int Stars = Shader.PropertyToID("_Stars"), StarA = Shader.PropertyToID("_StarA"), StarB = Shader.PropertyToID("_StarB");
        private static Shader shader;

        private readonly Texture2D picture;
        private Texture2D mask, behind;
        private Task<SceneMaskFile> unpacking;
        private SceneMaskFile unpacked;
        private readonly LivingScene scene;
        private readonly Vector4[] lights = new Vector4[LivingScene.MostLights];
        private readonly Vector4[] places = new Vector4[LivingScene.MostPieces];
        private readonly Vector4[] glows = new Vector4[LivingScene.MostPainted];
        private readonly System.Collections.Generic.List<int> painted = new(); // the lights whose painted glow swings along
        private readonly Vector4[] starsA = new Vector4[SceneStars.Most], starsB = new Vector4[SceneStars.Most];
        private Material material;

        /// <summary>The picture as it looks at this moment; null until its mask is unpacked.</summary>
        public RenderTexture Image { get; private set; }

        /// <summary>False after the graphics card lost its memory (sleep, a new driver): draw it again.</summary>
        public bool IsWhole => Image != null && Image.IsCreated();

        /// <summary>The fires and lamps in it breathe by themselves.</summary>
        public bool HasLights => scene.Lights.Length > 0;

        /// <summary>It is shown instead of the still picture, not over it.</summary>
        public bool HasHoles => scene.HasHoles;

        /// <summary>The living form of a picture; null when it has none, or this PC cannot show it.</summary>
        public static LivingPicture For(Texture2D picture)
        {
            if (picture == null || Application.isMobilePlatform || LivingScenes.For(picture.name) is not { } scene) return null;
            if (shader == null) shader = Resources.Load<Shader>(ShaderFile);
            if (shader == null || !shader.isSupported) return null;
            var file = Resources.Load<TextAsset>(MaskFolder + picture.name);
            if (file == null) return null;
            byte[] packed = file.bytes;
            Resources.UnloadAsset(file);
            return new LivingPicture(picture, packed, scene);
        }

        private LivingPicture(Texture2D picture, byte[] packed, LivingScene scene)
        {
            this.picture = picture;
            this.scene = scene;
            unpacking = Task.Run(() => SceneMaskFile.Unpack(packed));
        }

        /// <summary>For tests and tools: afterwards Draw draws.</summary>
        public void WaitUntilReady()
        {
            unpacking?.Wait();
            if (!IsReady()) IsReady();
        }

        // The other thread has done its work: what is left is to hand it to the graphics card. That takes about 5 ms for a big picture, so it
        // is done in two steps, one each time somebody asks.
        private bool IsReady()
        {
            if (Image != null) return true;
            if (unpacked == null)
            {
                if (unpacking == null || !unpacking.IsCompleted) return false;
                var done = unpacking;
                unpacking = null;
                if (done.IsFaulted) { Debug.LogException(done.Exception); return false; } // the still picture stays
                unpacked = done.Result;
                mask = Numbers(unpacked.MaskSize, unpacked.Mask, true);
                if (scene.Pieces.Length > 0) return false;
            }
            if (scene.Pieces.Length > 0)
            {
                if (unpacked.BehindSize.x == 0) return false;
                behind = Numbers(unpacked.BehindSize, unpacked.Behind, false);
            }
            unpacked.Dispose();
            unpacked = null;
            Prepare();
            return true;
        }

        // Afterwards only the graphics card has it.
        private static Texture2D Numbers(Vector2Int size, NativeArray<byte> pixels, bool linear)
        {
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false, linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void Prepare()
        {
            // A picture with mipmaps is shown smaller than it is: its living form needs them too, or its fine stars would flicker.
            bool isShownSmall = picture.mipmapCount > 1;
            int finer = picture.width < SmallPicture && !isShownSmall && (scene.Pieces.Length > 0 || scene.Stars != null) && !scene.HasHoles ? 2 : 1;
            Image = new RenderTexture(picture.width * finer, picture.height * finer, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = picture.name + " (living)", filterMode = picture.filterMode, wrapMode = TextureWrapMode.Clamp, useMipMap = isShownSmall, autoGenerateMips = isShownSmall, hideFlags = HideFlags.HideAndDontSave };
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture(Mask, mask);
            Vector4[] a = new Vector4[LivingScene.MostZones + 1], b = new Vector4[a.Length], c = new Vector4[a.Length], d = new Vector4[a.Length]; // 0 stands still
            for (int i = 0; i < scene.Zones.Length; i++) (a[i + 1], b[i + 1], c[i + 1], d[i + 1]) = Parts(scene.Zones[i].Stronger(scene.Strength));
            material.SetVectorArray("_ZoneA", a);
            material.SetVectorArray("_ZoneB", b);
            material.SetVectorArray("_ZoneC", c);
            material.SetVectorArray("_ZoneD", d);
            Vector4[] veilA = new Vector4[2], veilB = new Vector4[2], veilC = new Vector4[2];
            for (int i = 0; i < scene.Veils.Length; i++) (veilA[i], veilB[i], veilC[i]) = Parts(scene.Veils[i].Stronger(scene.Strength));
            material.SetVectorArray("_VeilA", veilA);
            material.SetVectorArray("_VeilB", veilB);
            material.SetVectorArray("_VeilC", veilC);
            if (scene.Rain != null || scene.Stars != null) material.EnableKeyword(OpenSky);
            if (scene.Rain is { } rain)
            {
                material.SetVector("_RainA", rain.A);
                material.SetVector("_RainB", new Vector4(rain.B.x, rain.B.y, rain.B.z * scene.Strength, rain.B.w));
                material.SetVector("_RainC", rain.C);
            }
            if (scene.Stars is { } stars) material.SetVector("_StarColour", stars.Colour);
            var colours = new Vector4[LivingScene.MostLights];
            for (int i = 0; i < scene.Lights.Length; i++) { var l = scene.Lights[i]; colours[i] = new Vector4(l.Colour.r, l.Colour.g, l.Colour.b, l.Haze); }
            material.SetVectorArray(LightB, colours);
            Vector4[] pieceA = new Vector4[LivingScene.MostPieces], pieceB = new Vector4[LivingScene.MostPieces];
            for (int i = 0; i < scene.Pieces.Length; i++)
            {
                var piece = scene.Pieces[i];
                pieceA[i] = new Vector4(piece.Root.x, piece.Root.y, piece.Axis.x, piece.Axis.y);
                pieceB[i] = piece.Water > 0f ? new Vector4(3f, piece.Length, piece.Water, piece.Keel) : new Vector4(piece.Turns ? 1f : 2f, piece.Length, piece.Half, piece.Power);
            }
            material.SetVectorArray(PieceA, pieceA);
            material.SetVectorArray(PieceB, pieceB);
            if (behind != null) material.SetTexture("_Behind", behind);
            for (int i = 0; i < scene.Lights.Length && painted.Count < LivingScene.MostPainted; i++) if (scene.Lights[i].Reach > 0f) painted.Add(i);
            Vector4[] glowA = new Vector4[LivingScene.MostPainted], glowB = new Vector4[LivingScene.MostPainted];
            for (int i = 0; i < painted.Count; i++)
            {
                var l = scene.Lights[painted[i]];
                glowA[i] = new Vector4(l.At.x, l.At.y, l.Reach, l.Inner);
                glowB[i] = new Vector4(l.Painted.x, l.Painted.y, l.Painted.z, l.Curve);
            }
            material.SetVectorArray("_GlowA", glowA);
            material.SetVectorArray("_GlowB", glowB);
            var (lightBands, pieceBands) = scene.Reaches(picture.height);
            material.SetVectorArray("_BandA", lightBands);
            material.SetVectorArray("_BandB", pieceBands);
            material.SetVector("_LightCount", new Vector4(scene.Lights.Length, scene.Pieces.Length, scene.HasHoles ? 1f : 0f, painted.Count));
        }

        /// <summary>Draws the picture as it is after so many seconds. False as long as it is not ready: show the still picture then.</summary>
        public bool Draw(float seconds)
        {
            if (picture == null || !IsReady()) return false;
            float t = Mathf.Repeat(seconds, Round);
            material.SetVector(Size, new Vector4(picture.width, picture.height, scene.Cell, t));
            for (int i = 0; i < scene.Lights.Length; i++) lights[i] = scene.LightNow(i, t);
            material.SetVectorArray(LightA, lights);
            for (int i = 0; i < scene.Pieces.Length; i++) places[i] = scene.PieceNow(i, t);
            material.SetVectorArray(PieceC, places);
            if (painted.Count > 0)
            {
                for (int i = 0; i < painted.Count; i++) glows[i] = scene.PlaceNow(painted[i], t);
                material.SetVectorArray(GlowC, glows);
            }
            if (scene.Stars is { } stars)
            {
                int flying = stars.Now(t, starsA, starsB);
                material.SetVector(Stars, new Vector4(flying, stars.Horizon, stars.Mirrored, 0f));
                if (flying > 0)
                {
                    material.SetVectorArray(StarA, starsA);
                    material.SetVectorArray(StarB, starsB);
                }
            }
            var before = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            GL.sRGBWrite = true;
            Graphics.Blit(picture, Image, material);
            GL.sRGBWrite = srgb;
            RenderTexture.active = before;
            return true;
        }

        private static (Vector4, Vector4, Vector4, Vector4) Parts(MoveZone zone) => (zone.A, zone.B, zone.C, zone.D);
        private static (Vector4, Vector4, Vector4) Parts(SceneVeil veil) => (veil.A, veil.B, veil.C);

        public void Dispose()
        {
            if (Image != null) { Image.Release(); Remove(Image); }
            if (material != null) Remove(material);
            if (mask != null) Remove(mask);
            if (behind != null) Remove(behind);
            unpacked?.Dispose();
            unpacked = null;
            // Closed before it was unpacked: whoever finishes it throws it away.
            unpacking?.ContinueWith(done => { if (done.IsFaulted) _ = done.Exception; else done.Result.Dispose(); }, TaskScheduler.Default);
            unpacking = null;
            Image = null;
            material = null;
        }

        private static void Remove(UnityEngine.Object thing)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
