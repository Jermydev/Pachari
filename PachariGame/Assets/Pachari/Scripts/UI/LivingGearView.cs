using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Shows the picture of a weapon or a piece of armor, and lets it live when it is a special one (GearEffects). Give it a size and put it
    /// anywhere, also into something that is turned or mirrored: it finds out by itself where down is. The light reaches a little over its edge.
    /// Not on the screen, window behind another one, or "Background motion" off: then it is the still picture and costs nothing.
    /// </summary>
    public sealed class LivingGearView : VisualElement
    {
        private const long StepMs = 33, LookMs = 250;

        private readonly VisualElement image;
        private readonly IVisualElementScheduledItem step;
        private Texture2D picture;
        private LivingGear living;
        private float time, last, hitAt = -LivingGear.NoHit;

        /// <summary>Something moves now.</summary>
        public bool IsMoving { get; private set; }

        public LivingGearView() : this(null) { }

        public LivingGearView(Texture2D picture)
        {
            AddToClassList("living-gear");
            pickingMode = PickingMode.Ignore;
            image = new VisualElement { pickingMode = PickingMode.Ignore, name = "living-gear-light" };
            image.style.position = Position.Absolute;
            image.style.display = DisplayStyle.None;
            Add(image);
            step = schedule.Execute(Step).Every(StepMs);
            step.Pause();
            schedule.Execute(Look).Every(LookMs);
            RegisterCallback<AttachToPanelEvent>(_ => Look());
            RegisterCallback<DetachFromPanelEvent>(_ => Look());
            Picture = picture;
        }

        public Texture2D Picture
        {
            get => picture;
            set
            {
                if (picture == value) return;
                Still();
                picture = value;
                // Two of them side by side do not shine in step.
                time = 0f;
                if (picture != null) foreach (char c in picture.name) time = Mathf.Repeat(time * 1.7f + c * .37f, 60f);
                hitAt = -LivingGear.NoHit;
                style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.Null);
                Look();
            }
        }

        /// <summary>It hits something: a legendary one flares for half a second.</summary>
        public void Hit() => hitAt = time;

        /// <summary>Looks again at once whether it may move.</summary>
        public void Look()
        {
            bool seen = panel != null && picture != null && SceneLife.IsWanted && GearEffects.For(picture.name) != null && LivelyTouches.IsShown(this);
            if (!seen) Still();
            else if (living == null || !living.IsWhole) Live();
            bool move = seen && living != null && !GameSettings.InBackground;
            if (move == IsMoving) return;
            IsMoving = move;
            if (move) { last = Time.unscaledTime; step.Resume(); }
            else step.Pause();
        }

        private void Live()
        {
            Still();
            living = LivingGear.For(picture);
            if (living == null) return;
            float high = LivingGear.Margin / LivingGear.Tall * 100f, wide = high * picture.height / picture.width;
            image.style.left = image.style.right = Length.Percent(-wide);
            image.style.top = image.style.bottom = Length.Percent(-high);
            living.Draw(time, time - hitAt, Down());
            image.style.backgroundImage = Background.FromRenderTexture(living.Image);
            image.style.display = DisplayStyle.Flex;
            style.unityBackgroundImageTintColor = Color.clear; // the still one must not show through its soft edge
        }

        private void Still()
        {
            if (living == null) return;
            image.style.display = DisplayStyle.None;
            image.style.backgroundImage = StyleKeyword.Null;
            style.unityBackgroundImageTintColor = StyleKeyword.Null;
            living.Dispose();
            living = null;
        }

        // Where the screen's down is for the picture, whatever turns or mirrors it.
        private Vector2 Down()
        {
            var turned = worldTransform.inverse.MultiplyVector(Vector3.up);
            return new Vector2(turned.x, turned.y);
        }

        private void Step()
        {
            float now = Time.unscaledTime;
            time += Mathf.Min(now - last, .2f);
            last = now;
            living?.Draw(time, time - hitAt, Down());
        }
    }
}
