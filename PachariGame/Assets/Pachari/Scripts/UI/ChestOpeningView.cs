using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A chest from the front that opens: it draws a <see cref="ChestPlan"/>. The window with the finds is made by whoever opens it, with one line for each find.
    /// Only pictures are moved, turned, scaled and faded, so nothing is laid out again while it plays. A click jumps to the end.
    /// </summary>
    internal sealed class ChestOpeningView : VisualElement
    {
        /// <summary>One line of the window: the picture of the find in it, and the words that come after the picture has landed.</summary>
        public sealed class Line
        {
            public Texture2D Picture;
            public int Rank;
            public VisualElement Slot, Words;
        }

        private const float Wide = 544f, High = 889f, ChestLeft = 22f, ChestTop = 351f, Chest = 500f, SparkSize = 14f;
        private const float LongestStep = 50f; // a slow moment, as when the pictures are loaded, does not swallow a part of it

        private readonly VisualElement back, stage, behind, dim, front, old, air;
        private readonly Cover cover;
        private readonly VisualElement glow, rays, flash, keyhole, plate, keylight;
        private readonly Image closed;
        private Piece halfBody, halfLid, halfFront, openBody, openLid, openFront;
        private ChestPictures look;
        private ChestPlan plan;
        private VisualElement window, buttons;
        private IReadOnlyList<Line> lines = Array.Empty<Line>();
        private Flying[] flying = Array.Empty<Flying>();
        private Spark[] sparks = Array.Empty<Spark>();
        private IVisualElementScheduledItem clock;
        private float time, stoppedAt;
        private bool isShort, waits, toldLid, toldBest;

        /// <summary>It still plays: a click or a button only jumps to the end.</summary>
        public bool IsPlaying { get; private set; }
        /// <summary>The time it has stood still, so that the click that stops it does not close it as well.</summary>
        public float Rested => IsPlaying ? 0f : Time.realtimeSinceStartup - stoppedAt;
        /// <summary>The lid begins to open, and the best find stands large in the air: for the sounds.</summary>
        public Action LidOpens, BestIsSeen;

        private sealed class Flying { public Image Behind, Front; public VisualElement Halo, Ring; }
        private struct Spark { public VisualElement Dot; public ChestPlan.Sparks Of; public int Number; }

        // A part of a picture between two heights, that can be stretched from one of them.
        private sealed class Piece
        {
            public VisualElement Root, Picture;
        }

        // While it plays the mouse meets only this: no card of a find that is not out yet, and a click anywhere jumps to the end.
        // Only the two buttons lie free, or a controller finds nothing it can press: they jump to the end as well.
        private sealed class Cover : VisualElement
        {
            public VisualElement Free;
            public override bool ContainsPoint(Vector2 at) => base.ContainsPoint(at) && (Free == null || !Free.worldBound.Contains(this.LocalToWorld(at)));
        }

        public ChestOpeningView()
        {
            name = "chest-opening";
            AddToClassList("chest-opening");
            back = Field();
            stage = Part(back, "chest-opening__stage");
            stage.style.transformOrigin = new TransformOrigin(Wide / 2f, 815f, 0f);
            Stretch(stage);
            glow = Part(stage); Square(glow, -28f, 260f, 600f); glow.style.backgroundImage = Light(LightOf.Chest);
            rays = Part(stage); Square(rays, -128f, -30f, 800f); rays.style.backgroundImage = Light(LightOf.Rays);
            behind = new VisualElement();
            closed = new Image { scaleMode = ScaleMode.StretchToFill };
            Square(closed, ChestLeft, ChestTop, Chest);
            keyhole = new VisualElement { style = { overflow = Overflow.Hidden } };
            plate = Part(keyhole);
            keylight = new VisualElement();
            keylight.style.backgroundImage = Light(LightOf.Key);
            flash = Part(back); Stretch(flash); flash.style.backgroundImage = Light(LightOf.Flash); flash.style.top = -165f; flash.style.height = 1450f; flash.style.left = -453f; flash.style.width = 1450f;
            dim = Part(this, "chest-opening__dim");
            Stretch(dim);
            front = Field();
            old = Part(front);
            Stretch(old); // the window that goes keeps its place in it
            air = Part(front);
            cover = new Cover();
            Add(cover);
            Stretch(cover);
            RegisterCallback<GeometryChangedEvent>(_ => Fit());
            foreach (var moved in new[] { stage, glow, rays, closed, keyhole, keylight, flash }) moved.usageHints = UsageHints.DynamicTransform;
        }

        /// <summary>
        /// Shows this chest from the start. <paramref name="made"/> is its window, with one line for each find, the best one first, and its buttons.
        /// With <paramref name="quick"/> the window that is there fades away and everything goes faster.
        /// </summary>
        public void Show(ChestPictures pictures, VisualElement made, VisualElement madeButtons, IReadOnlyList<Line> madeLines, bool quick)
        {
            old.Clear();
            air.Clear();
            if (window != null)
            {
                window.RemoveFromHierarchy();
                if (quick) { old.Add(window); window.pickingMode = PickingMode.Ignore; Seen(old, 1f); }
            }
            isShort = quick && window != null;
            (look, window, buttons, lines) = (pictures, made, madeButtons, madeLines);
            cover.Free = buttons;
            front.Insert(1, window); // over the old one, and what flies is over it
            BuildChest();
            clock?.Pause();
            plan = null;
            IsPlaying = GameSettings.ScreenEffects;
            ElementDisplay.SetDisplay(cover, IsPlaying);
            if (!IsPlaying) { ShowEnd(); return; }
            BuildAir();
            time = 0f;
            toldLid = toldBest = false;
            waits = true; // for the lines of the window to be laid out: the finds fly to them
            Clear(window, 0f);
            Clear(buttons, 0f);
            foreach (var line in lines) { Clear(line.Slot, 0f); Clear(line.Words, 0f); }
            // The first picture comes before anything has a time: no light may be seen in it. In a hurry the old chest still stands in its own.
            foreach (var light in isShort ? new[] { rays, flash, keylight } : new[] { glow, rays, flash, keylight, dim }) Seen(light, 0f);
            ShowStep(isShort ? 3 : 0);
            clock = schedule.Execute(Tick).Every(8);
        }

        /// <summary>Jumps to the last moment.</summary>
        public void Finish()
        {
            if (!IsPlaying) return;
            if (!toldLid) { toldLid = true; LidOpens?.Invoke(); }
            if (!toldBest) { toldBest = true; BestIsSeen?.Invoke(); }
            ShowEnd();
        }

        // ---- What it is made of ----

        private void BuildChest()
        {
            closed.image = look.Closed;
            closed.style.transformOrigin = Origin(.5f, look.Feet, Chest, Chest);
            foreach (var piece in new[] { halfBody, openBody, halfLid, openLid, halfFront, openFront }) piece?.Root.RemoveFromHierarchy();
            halfBody = Cut(look.Half, look.Hinge, 1f, look.Feet);
            openBody = Cut(look.Open, look.Hinge, 1f, look.Feet);
            halfLid = Cut(look.Half, 0f, look.Hinge, look.Hinge);
            openLid = Cut(look.Open, 0f, look.Hinge, look.Hinge);
            halfFront = Cut(look.Half, look.Rim, 1f, look.Feet);
            openFront = Cut(look.Open, look.Rim, 1f, look.Feet);
            foreach (var part in new VisualElement[] { halfBody.Root, openBody.Root, halfLid.Root, openLid.Root, behind, closed, halfFront.Root, openFront.Root, keyhole, keylight })
            {
                part.pickingMode = PickingMode.Ignore;
                stage.Add(part);
            }
            float x = ChestLeft + look.Lock.x * Chest, y = ChestTop + look.Lock.y * Chest;
            float turns = look.Turns * Chest;
            Square(keyhole, x - turns / 2f, y - turns / 2f, turns);
            Round(keyhole, turns / 2f);
            Square(plate, ChestLeft - x + turns / 2f, ChestTop - y + turns / 2f, Chest);
            Square(keylight, x - 50f, y - 50f, 100f);
        }

        // The body and the lid share a line of a point, so that no gap opens between them.
        private Piece Cut(Texture2D picture, float from, float to, float fixedAt)
        {
            var root = new VisualElement { usageHints = UsageHints.DynamicTransform };
            float top = Mathf.Max(0f, from * Chest - 1f), high = to * Chest - top;
            root.style.position = Position.Absolute;
            root.style.overflow = Overflow.Hidden;
            (root.style.left, root.style.top, root.style.width, root.style.height) = (ChestLeft, ChestTop + top, Chest, high);
            root.style.transformOrigin = new TransformOrigin(Chest / 2f, fixedAt * Chest - top, 0f);
            var inside = Part(root);
            Square(inside, 0f, -top, Chest);
            Fill(inside, picture);
            return new Piece { Root = root, Picture = inside };
        }

        private void BuildAir()
        {
            behind.Clear();
            behind.pickingMode = PickingMode.Ignore;
            int n = Mathf.Min(lines.Count, ChestPlan.MostFlying);
            flying = new Flying[n];
            // The light of all of them lies under all of them.
            for (int i = 0; i < n; i++)
            {
                int rank = lines[n - 1 - i].Rank;
                flying[i] = new Flying();
                if (rank == 0) continue;
                var halo = flying[i].Halo = Moved(air);
                Square(halo, ChestPlan.MiddleX - 180f, ChestPlan.MiddleY - 180f, 360f);
                halo.style.backgroundImage = Light((LightOf)rank);
                Seen(halo, 0f);
                if (rank == 1) continue;
                var ring = flying[i].Ring = Moved(air);
                Square(ring, ChestPlan.MiddleX - 120f, ChestPlan.MiddleY - 120f, 240f);
                Round(ring, 120f);
                Seen(ring, 0f);
                ring.style.borderLeftWidth = ring.style.borderRightWidth = ring.style.borderTopWidth = ring.style.borderBottomWidth = 5f;
                ring.style.borderLeftColor = ring.style.borderRightColor = ring.style.borderTopColor = ring.style.borderBottomColor = (Color)(rank == 2 ? new Color32(134, 194, 255, 255) : new Color32(255, 204, 92, 255));
            }
            for (int i = 0; i < n; i++)
            {
                flying[i].Behind = Find(behind, lines[n - 1 - i].Picture);
                flying[i].Front = Find(air, lines[n - 1 - i].Picture);
            }
        }

        private static Image Find(VisualElement parent, Texture2D picture)
        {
            var find = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            const float size = ChestPlan.FindSize;
            Square(find, ChestPlan.MiddleX - size / 2f, ChestPlan.MiddleY - size / 2f, size);
            parent.Add(find);
            Seen(find, 0f);
            return find;
        }

        private void BuildSparks()
        {
            var made = new List<Spark>();
            foreach (var burst in plan.AllSparks)
                for (int i = 0; i < burst.Count; i++)
                {
                    var dot = Moved(air);
                    Square(dot, -SparkSize / 2f, -SparkSize / 2f, SparkSize);
                    dot.style.backgroundImage = Light(LightOf.SparkOfUncommon + burst.Rank - 1);
                    Seen(dot, 0f);
                    made.Add(new Spark { Dot = dot, Of = burst, Number = i });
                }
            sparks = made.ToArray();
        }

        // Where the pictures of the lines are, once the window is laid out. One that has to be scrolled to is met at the edge of the list.
        private List<ChestPlan.Place> PlacesOfLines()
        {
            var places = new List<ChestPlan.Place>();
            var list = window.Q<ScrollView>();
            float lowest = list != null ? In(list.contentViewport).yMax : High;
            foreach (var line in lines.Take(ChestPlan.MostFlying))
            {
                var box = In(line.Slot);
                places.Add(new ChestPlan.Place(box.center.x, Mathf.Min(box.center.y, lowest), Mathf.Max(1f, box.width)));
            }
            return places;

            // Its place on the field as it is laid out, without the scale the window has at this moment.
            Rect In(VisualElement part)
            {
                Vector2 corner = Vector2.zero;
                for (var e = part; e != null && e != front; e = e.hierarchy.parent) corner += e.layout.position;
                return new Rect(corner, part.layout.size);
            }
        }

        // ---- Playing ----

        private void Tick(TimerState clockNow)
        {
            if (panel == null || window == null || !IsPlaying) return;
            if (waits)
            {
                if (!(window.layout.width > 0f) || lines.Count > 0 && !(lines[0].Slot.layout.width > 0f)) return;
                waits = false;
                plan = new ChestPlan(lines.Take(ChestPlan.MostFlying).Select(l => l.Rank).Reverse().ToArray(), isShort, PlacesOfLines());
                BuildSparks();
            }
            else time += Mathf.Min(LongestStep, clockNow.deltaTime);
            if (time >= plan.End) { ShowEnd(); return; }
            Draw();
            if (!toldLid && time >= plan.LidAt) { toldLid = true; LidOpens?.Invoke(); }
            if (!toldBest && time >= plan.BestAt) { toldBest = true; BestIsSeen?.Invoke(); }
        }

        private float Of(ChestPart part, ChestValue value) => plan.Read(part, value, time);

        private void Draw()
        {
            stage.style.rotate = new Rotate(Of(ChestPart.Stage, ChestValue.Turn));
            // In a hurry the old open chest stays until the new one is there.
            bool was = isShort && time < 90f;
            int step = was ? 3 : Of(ChestPart.Open, ChestValue.Alpha) >= 1f ? 3 : Of(ChestPart.Half, ChestValue.Alpha) >= 1f ? 2 : 1;
            float body = was ? 1f : Of(ChestPart.Body, ChestValue.High);
            ShowStep(step);
            if (step == 1)
            {
                float size = Of(ChestPart.Closed, ChestValue.Scale);
                Seen(closed, Of(ChestPart.Closed, ChestValue.Alpha));
                closed.style.scale = new Scale(new Vector2(size, size * body));
            }
            else
            {
                var (rear, lid, wall) = step == 2 ? (halfBody, halfLid, halfFront) : (openBody, openLid, openFront);
                // The inside of a chest is dark at first. A stone or a log has no straight front wall: there the dark part would end in a line across it.
                float light = was || look.Stretch < 1f ? 1f : Of(ChestPart.Light, ChestValue.Alpha);
                rear.Root.style.scale = wall.Root.style.scale = new Scale(new Vector2(1f, body));
                lid.Root.style.scale = new Scale(new Vector2(1f, was ? 1f : 1f + (Of(step == 2 ? ChestPart.HalfLid : ChestPart.OpenLid, ChestValue.High) - 1f) * look.Stretch));
                lid.Root.style.translate = new Translate(0f, (1f - body) * (look.Feet - look.Hinge) * Chest); // the hinge goes down with the body
                rear.Picture.style.unityBackgroundImageTintColor = lid.Picture.style.unityBackgroundImageTintColor = new Color(light, light, light);
            }
            DrawLock(step, body);
            Sized(keylight, Of(ChestPart.KeyLight, ChestValue.Alpha), Of(ChestPart.KeyLight, ChestValue.Scale));
            Sized(glow, Of(ChestPart.Glow, ChestValue.Alpha), Of(ChestPart.Glow, ChestValue.Scale));
            Sized(rays, Of(ChestPart.Rays, ChestValue.Alpha), Of(ChestPart.Rays, ChestValue.Scale));
            rays.style.rotate = new Rotate(time * .018f);
            if (isShort) Sized(old, Of(ChestPart.Old, ChestValue.Alpha), Of(ChestPart.Old, ChestValue.Scale));
            Seen(flash, Of(ChestPart.Flash, ChestValue.Alpha));
            Seen(dim, Of(ChestPart.Dim, ChestValue.Alpha));
            Clear(window, Of(ChestPart.Window, ChestValue.Alpha));
            window.style.scale = new Scale(Vector2.one * Of(ChestPart.Window, ChestValue.Scale));
            window.style.translate = new Translate(0f, Of(ChestPart.Window, ChestValue.Y));
            Clear(buttons, Of(ChestPart.Buttons, ChestValue.Alpha));

            for (int i = 0; i < flying.Length; i++)
            {
                var find = flying[i];
                float x = plan.Read(ChestPart.Item, i, ChestValue.X, time), y = plan.Read(ChestPart.Item, i, ChestValue.Y, time), size = plan.Read(ChestPart.Item, i, ChestValue.Scale, time);
                float seen = plan.Read(ChestPart.Item, i, ChestValue.Alpha, time);
                bool isOut = plan.Read(ChestPart.Item, i, ChestValue.Front, time) >= 1f;
                Seen(isOut ? find.Behind : find.Front, 0f);
                var one = isOut ? find.Front : find.Behind;
                Sized(one, seen, size);
                one.style.translate = new Translate(x, y);
                one.style.rotate = new Rotate(plan.Read(ChestPart.Item, i, ChestValue.Turn, time));
                if (find.Halo != null)
                {
                    Sized(find.Halo, plan.Read(ChestPart.Halo, i, ChestValue.Alpha, time), plan.Read(ChestPart.Halo, i, ChestValue.Scale, time));
                    find.Halo.style.translate = new Translate(x, y);
                }
                if (find.Ring == null) continue;
                float ring = plan.Read(ChestPart.Ring, i, ChestValue.Scale, time);
                Sized(find.Ring, ring > .001f && time >= RingFrom(i) ? plan.Read(ChestPart.Ring, i, ChestValue.Alpha, time) : 0f, ring);
                find.Ring.style.translate = new Translate(x, y);
            }
            for (int row = 0; row < lines.Count; row++)
            {
                bool flies = row < flying.Length;
                Clear(lines[row].Slot, !flies || plan.Read(ChestPart.Row, row, ChestValue.Front, time) >= 1f ? 1f : 0f);
                Clear(lines[row].Words, flies ? plan.Read(ChestPart.Row, row, ChestValue.Alpha, time) : 1f);
                if (flies) lines[row].Words.style.translate = new Translate(plan.Read(ChestPart.Row, row, ChestValue.X, time), 0f);
            }
            foreach (var spark in sparks) DrawSpark(spark);
        }

        // The piece of the lock that turns is cut out of the picture that is shown. It lies on the front wall, which stands at the same place in all three,
        // so it turns back by itself while the lid goes up and does not jump when the pictures change.
        private void DrawLock(int step, float body)
        {
            float turn = Of(ChestPart.Keyhole, ChestValue.Turn);
            bool isSeen = look.Turns > 0f && turn != 0f;
            Seen(keyhole, isSeen ? 1f : 0f);
            if (!isSeen) return;
            Fill(plate, step switch { 1 => look.Closed, 2 => look.Half, _ => look.Open });
            keyhole.style.translate = new Translate(0f, (1f - body) * (look.Feet - look.Lock.y) * Chest);
            keyhole.style.rotate = new Rotate(turn);
        }

        private float RingFrom(int find)
        {
            foreach (var burst in plan.AllSparks) if (burst.Find == find) return burst.At;
            return float.MaxValue;
        }

        // They fly out, slow down and sink a little.
        private void DrawSpark(Spark spark)
        {
            int i = spark.Number;
            float own = i * .618f % 1f, u = (time - spark.Of.At) / (480f + 420f * own);
            if (u <= 0f || u >= 1f) { Seen(spark.Dot, 0f); return; }
            float left = 1f - u, angle = i * 2.399963f + spark.Of.Find, far = spark.Of.Far * (.45f + .55f * (i * .377f % 1f)) * (1f - left * left * left);
            Sized(spark.Dot, Mathf.Min(1f, left * 1.6f), (.6f + .8f * own) * (spark.Of.Rank < 2 ? .8f : 1f));
            spark.Dot.style.translate = new Translate(ChestPlan.MiddleX + plan.X[spark.Of.Find] + Mathf.Cos(angle) * far, ChestPlan.MiddleY + plan.Y[spark.Of.Find] + Mathf.Sin(angle) * far + 90f * u * u);
        }

        // The last moment. It also stands here when nothing was played before it.
        private void ShowEnd()
        {
            clock?.Pause();
            IsPlaying = false;
            waits = false;
            stoppedAt = Time.realtimeSinceStartup;
            old.Clear();
            air.Clear();
            behind.Clear();
            (flying, sparks) = (Array.Empty<Flying>(), Array.Empty<Spark>());
            int best = lines.Count > 0 ? lines.Max(l => l.Rank) : 0;
            stage.style.rotate = new Rotate(0f);
            ShowStep(3);
            openBody.Root.style.scale = openFront.Root.style.scale = openLid.Root.style.scale = new Scale(Vector2.one);
            openLid.Root.style.translate = new Translate(0f, 0f);
            openBody.Picture.style.unityBackgroundImageTintColor = openLid.Picture.style.unityBackgroundImageTintColor = Color.white;
            Seen(keyhole, 0f);
            Seen(keylight, 0f);
            Seen(flash, 0f);
            Sized(glow, best switch { 0 => .6f, 1 => .68f, 2 => .8f, _ => 1f }, best switch { 0 => .92f, 1 => 1f, 2 => 1.08f, _ => 1.25f });
            Sized(rays, best == 3 ? .35f : 0f, 1f);
            Seen(dim, .38f);
            Clear(window, 1f);
            window.style.scale = new Scale(Vector2.one);
            window.style.translate = new Translate(0f, 0f);
            Clear(buttons, 1f);
            ElementDisplay.SetDisplay(cover, false);
            foreach (var line in lines)
            {
                Clear(line.Slot, 1f);
                Clear(line.Words, 1f);
                line.Words.style.translate = new Translate(0f, 0f);
            }
        }

        // 0 nothing yet, 1 closed, 2 the lid is half up, 3 open.
        private void ShowStep(int step)
        {
            if (step != 1) Seen(closed, 0f);
            if (step == 0) Seen(keyhole, 0f);
            foreach (var (piece, at) in new[] { (halfBody, 2), (halfLid, 2), (halfFront, 2), (openBody, 3), (openLid, 3), (openFront, 3) }) Seen(piece.Root, step == at ? 1f : 0f);
        }

        // As large as the window has room for, never larger than it was drawn.
        private void Fit()
        {
            float room = layout.height;
            if (!(room > 0f)) return;
            var size = new Scale(Vector2.one * Mathf.Min(1.1f, (room - 24f) / High));
            back.style.scale = front.style.scale = size;
        }

        // ---- Small helpers ----

        private VisualElement Field()
        {
            var field = Part(this, "chest-opening__field");
            field.style.position = Position.Absolute;
            field.style.left = field.style.top = Length.Percent(50f);
            (field.style.width, field.style.height, field.style.marginLeft, field.style.marginTop) = (Wide, High, -Wide / 2f, -High / 2f);
            return field;
        }

        private static VisualElement Part(VisualElement parent, string style = null)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            if (style != null) part.AddToClassList(style);
            parent.Add(part);
            return part;
        }

        private static VisualElement Moved(VisualElement parent)
        {
            var part = Part(parent);
            part.usageHints = UsageHints.DynamicTransform;
            return part;
        }

        private static void Stretch(VisualElement part)
        {
            part.style.position = Position.Absolute;
            part.style.left = part.style.top = 0f;
            part.style.width = part.style.height = Length.Percent(100f);
        }

        private static void Square(VisualElement part, float left, float top, float size)
        {
            part.style.position = Position.Absolute;
            (part.style.left, part.style.top, part.style.width, part.style.height) = (left, top, size, size);
        }

        private static void Round(VisualElement part, float radius) =>
            part.style.borderTopLeftRadius = part.style.borderTopRightRadius = part.style.borderBottomLeftRadius = part.style.borderBottomRightRadius = radius;

        private static void Fill(VisualElement part, Texture2D picture)
        {
            part.style.backgroundImage = picture;
            part.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
        }

        private static TransformOrigin Origin(float x, float y, float width, float height) => new(x * width, y * height, 0f);

        // The window and what is in it can be reached with the keyboard and a controller from the start: the first press jumps to the end.
        private static void Clear(VisualElement part, float alpha) { if (part.style.opacity != alpha) part.style.opacity = alpha; }

        private static void Seen(VisualElement part, float alpha)
        {
            var shown = alpha > 0f ? Visibility.Visible : Visibility.Hidden;
            if (part.style.visibility != shown) part.style.visibility = shown;
            if (part.style.opacity != alpha) part.style.opacity = alpha;
        }

        private static void Sized(VisualElement part, float alpha, float size)
        {
            Seen(part, alpha);
            if (alpha > 0f) part.style.scale = new Scale(new Vector2(size, size));
        }

        // ---- The lights, drawn once ----

        // The numbers 1 to 3 are the rank of a find.
        private enum LightOf { Chest, Uncommon, Rare, Legendary, SparkOfUncommon, SparkOfRare, SparkOfLegendary, Key, Flash, Rays }

        private static readonly Dictionary<LightOf, Texture2D> lights = new();

        private static Texture2D Light(LightOf kind)
        {
            if (lights.TryGetValue(kind, out var made) && made != null) return made;
            int size = kind == LightOf.Rays ? 256 : kind >= LightOf.SparkOfUncommon && kind <= LightOf.SparkOfLegendary ? 32 : 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true) { name = "chest light " + kind, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var at = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
                    var color = kind == LightOf.Rays ? RayAt(at) : Shade(at.magnitude, Stops(kind));
                    pixels[y * size + x] = kind is LightOf.Chest or LightOf.Flash or LightOf.Rays ? Soft(color) : color;
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return lights[kind] = texture;
        }

        // How far from the middle, color and strength.
        private static (float at, float r, float g, float b, float a)[] Stops(LightOf kind) => kind switch
        {
            LightOf.Chest => new[] { (0f, 255f, 191f, 90f, .6f), (.54f, 255f, 154f, 48f, .27f), (.96f, 255f, 138f, 32f, 0f) },
            LightOf.Uncommon => new[] { (0f, 190f, 245f, 170f, .85f), (.48f, 104f, 178f, 98f, .45f), (.9f, 104f, 178f, 98f, 0f) },
            LightOf.Rare => new[] { (0f, 160f, 212f, 255f, .8f), (.48f, 88f, 156f, 232f, .45f), (.93f, 88f, 156f, 232f, 0f) },
            LightOf.Legendary => new[] { (0f, 255f, 240f, 184f, .93f), (.45f, 255f, 190f, 62f, .68f), (.96f, 255f, 170f, 40f, 0f) },
            LightOf.SparkOfUncommon => new[] { (0f, 255f, 255f, 255f, 1f), (.45f, 160f, 230f, 150f, 1f), (.98f, 104f, 178f, 98f, 0f) },
            LightOf.SparkOfRare => new[] { (0f, 255f, 255f, 255f, 1f), (.42f, 156f, 207f, 255f, 1f), (.98f, 77f, 155f, 255f, 0f) },
            LightOf.SparkOfLegendary => new[] { (0f, 255f, 255f, 255f, 1f), (.42f, 255f, 217f, 138f, 1f), (.98f, 255f, 176f, 48f, 0f) },
            LightOf.Key => new[] { (0f, 255f, 233f, 168f, 1f), (.31f, 255f, 194f, 77f, .53f), (.92f, 255f, 154f, 32f, 0f) },
            _ => new[] { (0f, 255f, 242f, 200f, 1f), (.4f, 255f, 207f, 112f, .67f), (.85f, 255f, 181f, 64f, 0f) },
        };

        private static Color Shade(float far, (float at, float r, float g, float b, float a)[] stops)
        {
            int i = 1;
            while (i < stops.Length - 1 && far > stops[i].at) i++;
            var (from, to) = (stops[i - 1], stops[i]);
            float t = Mathf.Clamp01((far - from.at) / (to.at - from.at));
            return Strong(Mathf.Lerp(from.r, to.r, t), Mathf.Lerp(from.g, to.g, t), Mathf.Lerp(from.b, to.b, t), Mathf.Lerp(from.a, to.a, t));
        }

        private static Color RayAt(Vector2 at)
        {
            float far = at.magnitude * 400f, angle = Mathf.Repeat(Mathf.Atan2(at.x, at.y) * Mathf.Rad2Deg, 40f);
            float ring = far < 79f ? Mathf.InverseLerp(23f, 79f, far) : Mathf.InverseLerp(373f, 79f, far);
            float ray = angle < 7f ? .33f : angle < 11f ? Mathf.Lerp(.33f, 0f, (angle - 7f) / 4f) : angle < 20f ? 0f : angle < 24f ? Mathf.Lerp(0f, .2f, (angle - 20f) / 4f)
                : angle < 27f ? .2f : angle < 31f ? Mathf.Lerp(.2f, 0f, (angle - 27f) / 4f) : 0f;
            return Strong(255f, 222f, 134f, ring * ray);
        }

        // The large lights fade out on nearly black ground. The screen knows only 256 steps of "half clear", and in linear light the first of
        // them is bright enough to end the glow in a hard round edge. A darker color with more of it gives the same light in far finer steps.
        private static Color Soft(Color color)
        {
            if (color.a <= 0f) return Color.clear;
            float more = Mathf.Max(color.a, Mathf.Min(Mathf.Sqrt(color.a), .25f)), less = color.a / more;
            return new Color(color.r * less, color.g * less, color.b * less, more);
        }

        // The game mixes in linear light, where something half clear looks brighter than it was chosen.
        private static Color Strong(float r, float g, float b, float a)
        {
            var color = new Color(r / 255f, g / 255f, b / 255f);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            color.a = Mathf.Pow(Mathf.Clamp01(a), 1.8f);
            return color;
        }
    }
}
