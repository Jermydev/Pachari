using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Shows the picture of a weapon or a piece of armor, and lets it live when it is a special one (GearEffects). Give it a size and put it
    /// anywhere, also into something that is turned or mirrored: it finds out by itself where down is. The light reaches a little over its edge.
    /// Shown large it takes the large picture (LargeGear), which is in memory only as long.
    /// Not on the screen, window behind another one, or "Background motion" off: then it is the still picture and costs nothing.
    /// </summary>
    public sealed class LivingGearView : VisualElement
    {
        private const long StepMs = 33, LookMs = 250;
        /// <summary>So many passes for the way of a running light at a time: no moment is long, and after less than half a second it is there.</summary>
        internal const int FlowAtOnce = 12;

        private readonly VisualElement image, front;
        private readonly IVisualElementScheduledItem step, follow;
        private Texture2D picture, large;
        private LivingGear living;
        private GearAir loose;
        private bool appeared;
        private bool isIn; // in a window; while it is being taken out its panel is still there
        private Matrix4x4 drawnAt;
        private float time, last, hitAt = -LivingGear.NoHit;

        /// <summary>Something moves now.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>What does not move with the weapon: embers and mist stay behind in it when the weapon swings. The parent when nothing is said; for a weapon in a hand, the stage the figure stands on.</summary>
        public VisualElement Air { get; set; }

        public LivingGearView() : this(null) { }

        public LivingGearView(Texture2D picture)
        {
            AddToClassList("living-gear");
            pickingMode = PickingMode.Ignore;
            image = Layer("living-gear-light");
            front = Layer("living-gear-front");
            front.style.left = front.style.right = front.style.top = front.style.bottom = 0;
            generateVisualContent += context =>
            {
                loose?.DrawVeil(context, FromAir());
                loose?.DrawTrail(context, FromAir());
                loose?.DrawWisps(context, FromAir(), false);
            };
            front.generateVisualContent += context =>
            {
                loose?.DrawWisps(context, FromAir(), true);
                loose?.DrawSquares(context, FromAir());
            };
            step = schedule.Execute(Step).Every(StepMs);
            step.Pause();
            follow = schedule.Execute(Follow).Every(0);
            follow.Pause();
            schedule.Execute(Look).Every(LookMs);
            RegisterCallback<AttachToPanelEvent>(_ => { isIn = true; Look(); });
            RegisterCallback<DetachFromPanelEvent>(_ => { isIn = false; Look(); });
            RegisterCallback<GeometryChangedEvent>(_ => Look());
            Picture = picture;
        }

        private VisualElement Layer(string layer)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore, name = layer };
            element.style.position = Position.Absolute;
            element.style.display = DisplayStyle.None;
            Add(element);
            return element;
        }

        public Texture2D Picture
        {
            get => picture;
            set
            {
                if (picture == value) return;
                Still();
                Take(false);
                picture = value;
                // Two of them side by side do not shine in step.
                time = 0f;
                if (picture != null) foreach (char c in picture.name) time = Mathf.Repeat(time * 1.7f + c * .37f, 60f);
                hitAt = -LivingGear.NoHit;
                Show();
                Look();
            }
        }

        private Texture2D Shown => large != null ? large : picture;

        private void Show() => style.backgroundImage = picture != null ? new StyleBackground(Shown) : new StyleBackground(StyleKeyword.Null);

        /// <summary>It hits something: a legendary one flares for half a second.</summary>
        public void Hit() => hitAt = time;

        /// <summary>Looks again at once whether it may move.</summary>
        public void Look()
        {
            bool special = isIn && picture != null && GearEffects.For(picture.name) != null && LivelyTouches.IsShown(this);
            Fit(special);
            bool seen = special && SceneLife.IsWanted;
            if (!seen) Still();
            else if (living == null || !living.IsWhole) Live();
            bool move = seen && living != null && !GameSettings.InBackground;
            if (move == IsMoving) return;
            IsMoving = move;
            if (move) { last = Time.unscaledTime; step.Resume(); if (loose != null) follow.Resume(); }
            else { step.Pause(); follow.Pause(); }
        }

        // The large picture as soon as the small one would be drawn larger than it is. A little room between the two, so it does not go to and fro.
        private void Fit(bool special)
        {
            float high = special ? contentRect.height * ((Vector2)worldTransform.MultiplyVector(Vector3.up)).magnitude * scaledPixelsPerPoint : 0f;
            bool wanted = high > (picture != null ? picture.height : 0f) * (large != null ? .95f : 1.05f); // false as long as it has no size
            if (wanted == (large != null)) return;
            var before = Shown;
            Take(wanted);
            if (Shown == before) return;
            Still();
            Show();
        }

        private void Take(bool wanted)
        {
            if (wanted) large = LargeGear.Take(picture);
            else if (large != null) { LargeGear.GiveBack(large); large = null; }
        }

        private void Live()
        {
            Still();
            living = LivingGear.For(Shown);
            if (living == null) return;
            if (living.Prepare(FlowAtOnce)) Appear();
        }

        // Until now it was the still picture.
        private void Appear()
        {
            appeared = true;
            if (!Application.isMobilePlatform) loose = GearAir.For(GearEffects.For(picture.name));
            float high = LivingGear.Margin / LivingGear.Tall * 100f, wide = high * picture.height / picture.width;
            image.style.left = image.style.right = Length.Percent(-wide);
            image.style.top = image.style.bottom = Length.Percent(-high);
            Draw();
            image.style.backgroundImage = Background.FromRenderTexture(living.Image);
            image.style.display = front.style.display = DisplayStyle.Flex;
            style.unityBackgroundImageTintColor = Color.clear; // the still one must not show through its soft edge
            if (IsMoving && loose != null) follow.Resume();
        }

        private void Still()
        {
            if (living == null) return;
            image.style.display = front.style.display = DisplayStyle.None;
            image.style.backgroundImage = StyleKeyword.Null;
            style.unityBackgroundImageTintColor = StyleKeyword.Null;
            living.Dispose();
            living = null;
            loose = null;
            appeared = false;
            MarkDirtyRepaint();
        }

        // Where the screen's down is for an element, whatever turns or mirrors it.
        private static Vector2 Down(VisualElement element) => element.worldTransform.inverse.MultiplyVector(Vector3.up);

        private VisualElement Around => Air ?? parent ?? this;

        // From a place in this element to the same place in the air, and back.
        private Matrix4x4 ToAir() => Around.worldTransform.inverse * worldTransform;
        private Matrix4x4 FromAir() => worldTransform.inverse * Around.worldTransform;

        internal void Step()
        {
            if (living != null && !appeared)
            {
                last = Time.unscaledTime;
                if (living.Prepare(FlowAtOnce)) Appear();
                return;
            }
            float now = Time.unscaledTime;
            time += Mathf.Min(now - last, .2f);
            last = now;
            Draw();
        }

        private void Draw()
        {
            if (living == null) return;
            living.Draw(time, time - hitAt, Down(this));
            float high = contentRect.height;
            if (loose == null || !(high > 0f)) return; // not laid out yet
            loose.Move(time, hitAt, ToAir() * Matrix4x4.Scale(new Vector3(high / LivingGear.Tall, high / LivingGear.Tall, 1f)), Down(Around));
            Repaint();
        }

        // While the weapon swings, what is loose is drawn again in every frame, or it would be pulled along until the next step.
        private void Follow()
        {
            if (loose != null && ToAir() != drawnAt) Repaint();
        }

        private void Repaint()
        {
            drawnAt = ToAir();
            MarkDirtyRepaint();
            front.MarkDirtyRepaint();
        }
    }

    /// <summary>
    /// The pictures of the special pieces in full size (Resources/Pachari/Gear, the same files as in Art/Icons). The ordinary item pictures are all in
    /// memory the whole time and therefore small; one of these is loaded when a piece is shown large, and gone when the last one of it is closed.
    /// </summary>
    internal static class LargeGear
    {
        public const string Folder = "Pachari/Gear/";
        private static readonly Dictionary<Texture2D, int> Users = new();

        /// <summary>How many are in memory.</summary>
        public static int Loaded => Users.Count;

        /// <summary>Null when there is none that is larger.</summary>
        public static Texture2D Take(Texture2D small)
        {
            var large = Resources.Load<Texture2D>(Folder + small.name);
            if (large == null || large.height <= small.height) return null;
            Users[large] = Users.TryGetValue(large, out int users) ? users + 1 : 1;
            return large;
        }

        public static void GiveBack(Texture2D large)
        {
            if (!Users.TryGetValue(large, out int users)) return;
            if (users > 1) { Users[large] = users - 1; return; }
            Users.Remove(large);
            Resources.UnloadAsset(large);
        }
    }
}
