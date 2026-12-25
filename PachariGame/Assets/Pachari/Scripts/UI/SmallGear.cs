using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The special pieces in a bank, a list or a window to choose from: small, and many at once. All of them on one screen share one texture, each kind of piece
    /// has one place in it, and only those that are really seen are drawn, one after the other, so many times a second. A square then only shows its place:
    /// nothing of the page is built again while it lives. What comes loose stays inside the place, a few points around the picture, and lies under the words of the square.
    /// </summary>
    internal sealed class SmallGear
    {
        /// <summary>How often a second each kind is drawn, how often a square looks whether it is seen, and how long a kind stays ready that nobody sees.</summary>
        internal const float Rate = 15f, LookEvery = .2f, KeptFor = 5f;
        /// <summary>Lower than this a picture is only a sign beside words, and stays still. Higher than its file it is not drawn.</summary>
        internal const float Lowest = 30f;
        private const int Highest = 128, Across = 8, FewestRows = 2, FlowAtOnce = 12, NewAtOnce = 2;

        private static readonly ConditionalWeakTable<IPanel, SmallGear> Everywhere = new();
        public static SmallGear On(IPanel panel) => Everywhere.GetValue(panel, p => new SmallGear(p));

        /// <summary>How often a place was drawn, for all windows together.</summary>
        public static int Drawn { get; private set; }

        internal sealed class Place
        {
            public Texture2D Picture;
            public GearEffect Effect;
            public LivingGear Living;
            public GearAir Loose;
            public int Index;
            public bool IsReady;
            public float DrawnAt = float.MinValue, SeenAt, Offset;
            public Rect Uv;
        }

        private readonly IPanel panel;
        private readonly List<SmallGearView> views = new();
        private readonly List<Place> places = new();
        private readonly Dictionary<Texture2D, Place> byPicture = new();
        private readonly IVisualElementScheduledItem tick;
        private RenderTexture sheet;
        private int high, room, rows, nextView, nextPlace;
        private float wantedHigh, last = -1f, looks;

        /// <summary>The one texture of all places; null while nothing lives.</summary>
        internal RenderTexture Sheet => sheet;
        internal int Places => places.Count;
        /// <summary>Around a picture, as a share of its height.</summary>
        internal float Room => high > 0 ? room / (float)high : 0f;

        private SmallGear(IPanel panel)
        {
            this.panel = panel;
            tick = panel.visualTree.schedule.Execute(() => Tick(Time.unscaledTime)).Every(0);
            tick.Pause();
        }

        public void Add(SmallGearView view)
        {
            if (views.Contains(view)) return;
            views.Add(view);
            tick.Resume();
        }

        public void Remove(SmallGearView view)
        {
            views.Remove(view);
            view.Show(null);
            if (views.Count == 0) { Clear(); tick.Pause(); }
        }

        private static bool IsWanted => SceneLife.IsWanted && !GameSettings.InBackground;

        /// <summary>One frame: some squares look whether they are seen, and some places are drawn.</summary>
        internal void Tick(float now)
        {
            float passed = last < 0f ? LookEvery : Mathf.Clamp(now - last, 0f, LookEvery);
            last = now;
            if (!IsWanted)
            {
                // Behind another window the last picture stays; switched off, it is the still one again.
                if (!SceneLife.IsWanted && places.Count > 0) Clear();
                return;
            }
            looks += views.Count * passed / LookEvery;
            for (; looks >= 1f && views.Count > 0; looks--)
            {
                if (nextView >= views.Count) { nextView = 0; Fit(); }
                Look(views[nextView++], now);
            }
            for (int i = places.Count - 1; i >= 0; i--) if (now - places[i].SeenAt > KeptFor) Drop(places[i]);
            if (places.Count == 0) { if (sheet != null) Clear(); return; }
            Draw(now, passed);
        }

        private void Look(SmallGearView view, float now)
        {
            float tall = view.TallOnScreen();
            if (tall < Lowest) { if (tall > 0f) view.Show(null); return; } // out of sight it keeps what it has: it comes back while one scrolls
            wantedHigh = Mathf.Max(wantedHigh, tall);
            if (high == 0) high = HighFor(tall);
            if (!byPicture.TryGetValue(view.Picture, out var place)) place = Take(view.Picture);
            if (place == null) return;
            place.SeenAt = now;
            view.Show(place);
        }

        private static int HighFor(float tall) => Mathf.Clamp(Mathf.RoundToInt(tall), Mathf.RoundToInt(Lowest), Highest);

        // The places are as high as the highest square that is seen, so it is as sharp as the still picture.
        private void Fit()
        {
            int wanted = wantedHigh > 0f ? HighFor(wantedHigh) : high;
            wantedHigh = 0f;
            if (high == 0 || wanted <= high && wanted > high * .7f) return;
            Clear();
            high = wanted;
        }

        private Place Take(Texture2D picture)
        {
            if (GearEffects.For(picture) is not { } effect || LivingGear.Small(picture, effect, high) is not { } living) return null;
            var place = new Place { Picture = picture, Effect = effect, Living = living, Loose = GearAir.Small(effect, living.Grain) };
            foreach (char c in effect.Item) place.Offset = Mathf.Repeat(place.Offset * 1.7f + c * .37f, 60f); // two of them side by side do not shine in step
            while (places.Exists(p => p.Index == place.Index)) place.Index++;
            if (rows > 0) place.Uv = Where(place.Index); // a larger texture, if it needs one, moves them all
            places.Add(place);
            byPicture[picture] = place;
            room = living.Room;
            return place;
        }

        private void Drop(Place place)
        {
            places.Remove(place);
            byPicture.Remove(place.Picture);
            foreach (var view in views) if (view.Place == place) view.Show(null);
            place.Living.Dispose();
        }

        private void Clear()
        {
            foreach (var view in views) view.Show(null);
            foreach (var place in places) place.Living.Dispose();
            places.Clear();
            byPicture.Clear();
            if (sheet != null) { sheet.Release(); LivingGear.Remove(sheet); sheet = null; }
            high = rows = 0;
            looks = 0f;
        }

        private void Draw(float now, float passed)
        {
            int needed = FewestRows, most = 0;
            foreach (var place in places) most = Mathf.Max(most, place.Index + 1);
            while (needed * Across < most) needed *= 2;
            bool isNew = sheet == null || !sheet.IsCreated() || needed > rows;
            if (isNew) MakeSheet(Mathf.Max(needed, rows));

            // As many in each frame as it takes for every place to have its turn, so no frame has all of them.
            int turns = isNew ? places.Count : Mathf.Min(places.Count, Mathf.CeilToInt(places.Count * passed * Rate)), fresh = NewAtOnce;
            bool begun = false;
            var before = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            for (int i = 0; i < places.Count && turns > 0; i++)
            {
                var place = places[nextPlace++ % places.Count];
                if (now - place.SeenAt > 2f * LookEvery && place.IsReady && !isNew) continue; // nobody sees it now
                if (!isNew && now - place.DrawnAt < .8f / Rate) continue;
                if (!place.IsReady && (fresh-- <= 0 || !place.Living.Prepare(FlowAtOnce))) continue;
                turns--;
                float time = Mathf.Repeat(now, 3600f) + place.Offset;
                if (!place.Living.Set(time, isNew || !place.IsReady)) { place.DrawnAt = now; continue; }
                if (!begun)
                {
                    begun = true;
                    Graphics.SetRenderTarget(sheet);
                    GL.sRGBWrite = true;
                    GL.PushMatrix();
                    GL.LoadOrtho();
                }
                place.Living.DrawInto(place.Uv);
                if (place.Loose != null)
                {
                    place.Loose.Move(time, -LivingGear.NoHit, Matrix4x4.identity, Vector2.up);
                    place.Loose.DrawInto(place.Uv, place.Living);
                }
                Drawn++;
                place.DrawnAt = now;
                if (place.IsReady) continue;
                place.IsReady = true;
                foreach (var view in views) if (view.Place == place) view.Show(place);
            }
            if (nextPlace >= places.Count) nextPlace %= places.Count;
            if (begun) GL.PopMatrix();
            GL.sRGBWrite = srgb;
            RenderTexture.active = before;
        }

        private Rect Where(int index) => new(index % Across / (float)Across, index / Across / (float)rows, 1f / Across, 1f / rows);

        private void MakeSheet(int newRows)
        {
            if (sheet != null) { sheet.Release(); LivingGear.Remove(sheet); }
            rows = newRows;
            int cell = high + 2 * room;
            sheet = new RenderTexture(Across * cell, rows * cell, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "small gear", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            sheet.Create();
            foreach (var place in places) place.Uv = Where(place.Index);
            foreach (var view in views) view.MarkDirtyRepaint();
        }
    }

    /// <summary>The living part of one small picture, over an Image that shows the still one. See SmallGear; GearPicture.ShowSmall makes it.</summary>
    internal sealed class SmallGearView : VisualElement
    {
        private readonly Image image;
        private Texture2D picture;
        private SmallGear home;
        private ScrollView list;
        private SmallGear.Place painted; // what is over the still picture now

        /// <summary>The kind it shows now; null while the still picture is seen.</summary>
        internal SmallGear.Place Place { get; private set; }
        /// <summary>It lives now, and the still picture under it is not seen.</summary>
        public bool IsLiving => Place is { IsReady: true };

        public SmallGearView(Image image)
        {
            this.image = image;
            AddToClassList("living-gear");
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            generateVisualContent += Paint;
            RegisterCallback<AttachToPanelEvent>(_ => Join());
            RegisterCallback<DetachFromPanelEvent>(_ => Leave());
        }

        /// <summary>A special piece, or null.</summary>
        public Texture2D Picture
        {
            get => picture;
            set
            {
                if (picture == value) return;
                Leave();
                picture = value;
                if (panel != null) Join();
            }
        }

        private void Join()
        {
            if (picture == null || home != null) return;
            list = GetFirstAncestorOfType<ScrollView>();
            home = SmallGear.On(panel);
            home.Add(this);
        }

        private void Leave()
        {
            var left = home;
            home = null;
            left?.Remove(this);
            Show(null);
        }

        internal void Show(SmallGear.Place place)
        {
            Place = place;
            var now = IsLiving ? place : null;
            if (now == painted) return;
            painted = now;
            image.tintColor = now != null ? Color.clear : Color.white;
            MarkDirtyRepaint();
        }

        /// <summary>How many points of the screen the picture is high; 0 when nobody sees it.</summary>
        internal float TallOnScreen()
        {
            if (panel == null || !LivelyTouches.IsShown(this)) return 0f;
            var box = worldBound;
            if (!(box.width > 0f) || !(box.height > 0f) || !box.Overlaps(panel.visualTree.worldBound) || list != null && !box.Overlaps(list.contentViewport.worldBound)) return 0f;
            return Drawn().height * (box.height / layout.height) * scaledPixelsPerPoint;
        }

        // Where the picture lies in its Image: as large as it fits.
        private Rect Drawn()
        {
            var all = image.contentRect;
            all.position -= new Vector2(layout.x, layout.y);
            float shape = picture.width / (float)picture.height, high = Mathf.Min(all.height, all.width / shape);
            return new Rect(all.center - new Vector2(high * shape, high) * .5f, new Vector2(high * shape, high));
        }

        private void Paint(MeshGenerationContext context)
        {
            if (!IsLiving || home?.Sheet == null || picture == null) return;
            var box = Drawn();
            float room = home.Room * box.height;
            var uv = Place.Uv;
            context.AllocateTempMesh(4, 6, out var corners, out var order);
            void Corner(int i, float x, float y, float u, float v) => corners[i] = new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = Color.white, uv = new Vector2(u, v) };
            Corner(0, box.xMin - room, box.yMax + room, uv.xMin, uv.yMin);
            Corner(1, box.xMin - room, box.yMin - room, uv.xMin, uv.yMax);
            Corner(2, box.xMax + room, box.yMin - room, uv.xMax, uv.yMax);
            Corner(3, box.xMax + room, box.yMax + room, uv.xMax, uv.yMin);
            order[0] = 0; order[1] = 1; order[2] = 2; order[3] = 0; order[4] = 2; order[5] = 3;
            context.DrawMesh(corners, order, home.Sheet, TextureOptions.PremultipliedAlpha);
        }
    }
}
