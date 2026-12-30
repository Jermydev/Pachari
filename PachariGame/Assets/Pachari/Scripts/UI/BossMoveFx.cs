using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The moves of a boss on the screen: a warning with its name that fills up, a red exclamation point over the enemy when the blow gets
    /// through, and what follows, made in code over the pictures that are there: the boss lunges, the ground shakes, fire or frost rolls over
    /// the player. "Fight effects" off leaves only the first two. Nothing runs while no boss is on.
    /// </summary>
    public sealed class BossMoveFx
    {
        private const int Puffs = 14;
        private const long FrameMs = 30;

        private readonly VisualElement scene, foe, layer, veil, warning, fill;
        private readonly Label words, alert;
        private readonly Image sign;
        private readonly VisualElement[] puffs = new VisualElement[Puffs];
        private readonly IVisualElementScheduledItem timer;
        private readonly Func<(BossMove move, double seconds)> coming;
        private BossMove shown, playing;
        private int shownTenths = -1;
        private float age, length;
        internal const long HeldMs = 1200, AlertMs = 1200;
        private readonly IVisualElementScheduledItem heldTimer, alertTimer;
        private Rect barAt; // where the bar was while it was seen: the exclamation point stands beside its place
        private bool isHeldShown;
        private double lastFrame;
        private readonly System.Random dice = new(7);
        private const long PopAfterMs = 30;
        private readonly IVisualElementScheduledItem popTimer;
        private readonly Func<bool> isOpen;
        /// <summary>Words that can stand over the bar with the seconds, which keeps under them.</summary>
        internal VisualElement Above
        {
            set
            {
                above = value;
                above.RegisterCallback<GeometryChangedEvent>(_ => { PlaceBar(); PlaceAlert(); });
            }
        }
        private VisualElement above;

        /// <summary>A heavy blow is on its way and the player stands in the attack stance: now is the time to change it.</summary>
        public bool IsToAnswer => shown != null && isOpen?.Invoke() == true;

        /// <summary>The sound of a heavy blow that lands.</summary>
        internal Action Call = SoundEffects.PlayHeavyBlowWarning;

        /// <param name="scene">The picture area of the fight.</param>
        /// <param name="foe">The boss's picture, which lunges.</param>
        /// <param name="coming">The move that is on its way; null when there is none.</param>
        /// <param name="isOpen">The player stands in the attack stance: the whole blow gets through.</param>
        public BossMoveFx(VisualElement scene, VisualElement foe, Func<(BossMove move, double seconds)> coming, Func<bool> isOpen)
        {
            this.scene = scene; this.foe = foe; this.coming = coming; this.isOpen = isOpen;
            layer = Box("move-fx");
            veil = Box("move-fx__veil");
            layer.Add(veil);
            for (int i = 0; i < Puffs; i++) { layer.Add(puffs[i] = Box("move-fx__puff")); puffs[i].style.display = DisplayStyle.None; }
            veil.style.opacity = 0;
            scene.Add(layer);
            warning = Box("move-warning");
            warning.name = "boss-warning";
            fill = Box("move-warning__fill");
            words = new Label { pickingMode = PickingMode.Ignore };
            words.AddToClassList("move-warning__text");
            warning.Add(fill);
            warning.Add(words);
            warning.Add(sign = Signs.Picture(null, "move-warning__sign"));
            warning.style.display = DisplayStyle.None;
            scene.Add(warning);
            alert = new Label("!") { name = "heavy-blow-alert", pickingMode = PickingMode.Ignore };
            alert.AddToClassList("move-alert");
            alert.style.display = DisplayStyle.None;
            alert.RegisterCallback<GeometryChangedEvent>(_ => PlaceAlert());
            warning.RegisterCallback<GeometryChangedEvent>(_ => PlaceAlert());
            foe.RegisterCallback<GeometryChangedEvent>(_ => PlaceAlert());
            scene.Add(alert);
            popTimer = layer.schedule.Execute(() => alert.RemoveFromClassList("move-alert--small"));
            popTimer.Pause();
            heldTimer = layer.schedule.Execute(HideHeld);
            heldTimer.Pause();
            alertTimer = layer.schedule.Execute(() => alert.style.display = DisplayStyle.None);
            alertTimer.Pause();
            timer = layer.schedule.Execute(Frame).Every(FrameMs);
            timer.Pause();
        }

        // The words on the bar are nearly white.
        private static readonly Color Words = new Color32(255, 250, 232, 255);
        internal const float LeastContrast = 4.5f;

        /// <summary>The colour of a move, but so dark that the words on it can be read: frost and light are nearly white themselves.</summary>
        internal static Color UnderWords(Color colour)
        {
            colour = new Color(colour.r * .75f, colour.g * .75f, colour.b * .75f, 1f);
            while (Contrast(Words, colour) < LeastContrast) colour = new Color(colour.r * .95f, colour.g * .95f, colour.b * .95f, 1f);
            return colour;
        }

        /// <summary>From 1 (the same) to 21 (black on white), as the rules for readable pages count it.</summary>
        internal static float Contrast(Color one, Color other)
        {
            float a = Brightness(one), b = Brightness(other);
            return (Mathf.Max(a, b) + .05f) / (Mathf.Min(a, b) + .05f);
        }

        private static float Brightness(Color colour) => .2126f * Mathf.GammaToLinearSpace(colour.r) + .7152f * Mathf.GammaToLinearSpace(colour.g) + .0722f * Mathf.GammaToLinearSpace(colour.b);

        private static VisualElement Box(string style)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(style);
            return box;
        }

        /// <summary>The bar says for a moment that the heavy blow was withstood.</summary>
        public void Withstood(bool struckBack)
        {
            if (!LivelyTouches.IsShown(scene)) return;
            isHeldShown = true;
            shown = null;
            shownTenths = -1;
            fill.style.backgroundColor = UnderWords(struckBack ? new Color(.96f, .67f, .16f) : new Color(.33f, .61f, .32f));
            fill.style.width = Length.Percent(100f);
            words.text = GuardRules.Shout(struckBack);
            ShowSign(null);
            warning.style.display = DisplayStyle.Flex;
            warning.BringToFront();
            heldTimer.ExecuteLater(HeldMs);
        }

        private void ShowSign(Texture2D picture)
        {
            sign.image = picture;
            warning.EnableInClassList("move-warning--signed", picture != null);
        }

        private void HideHeld()
        {
            if (!isHeldShown) return;
            isHeldShown = false;
            if (shown == null) warning.style.display = DisplayStyle.None;
        }

        /// <summary>A heavy blow got through: for a moment an exclamation point over the enemy, in one jump, or at once without "Fight effects", and its sound.</summary>
        public void Alert()
        {
            if (!LivelyTouches.IsShown(scene)) return;
            if (IsCalled(isOpen(), !GameSettings.InBackground)) Call();
            alert.EnableInClassList("move-alert--small", GameSettings.FightEffects);
            alert.style.display = DisplayStyle.Flex;
            alert.BringToFront();
            PlaceAlert();
            if (GameSettings.FightEffects) popTimer.ExecuteLater(PopAfterMs);
            alertTimer.ExecuteLater(AlertMs);
        }

        // The bar stands under the words over the fight, also when large text makes them longer. A phone has its own places.
        private void PlaceBar()
        {
            bool isUnderWords = above != null && LivelyTouches.IsShown(above) && !float.IsNaN(above.layout.yMax) && IsOnComputer;
            warning.style.top = isUnderWords ? above.layout.yMax + 4 : StyleKeyword.Null;
        }

        private bool IsOnComputer
        {
            get
            {
                for (var e = scene; e != null; e = e.parent) if (e.ClassListContains("computer")) return true;
                return false;
            }
        }

        // Over the middle of the enemy: beside the bar with the seconds, and under it where the bar reaches further than that.
        private void PlaceAlert()
        {
            if (warning.style.display == DisplayStyle.Flex && warning.layout.width > 0) barAt = warning.layout;
            Rect at = foe.layout, bar = barAt, own = alert.layout;
            if (alert.style.display == DisplayStyle.None || float.IsNaN(at.width + own.width) || own.width <= 0) return;
            float left = at.center.x - own.width / 2, beside = Mathf.Max(left, bar.xMax + 4);
            bool fits = beside + own.width / 2 <= at.center.x + at.width * .2f;
            alert.style.left = fits ? beside : left;
            alert.style.top = bar.width <= 0 ? StyleKeyword.Null : fits ? bar.yMin : bar.yMax + 2;
        }

        /// <summary>Whether the sound of a heavy blow is heard: only by someone who takes it whole and sees the fight. The other stances have a sound of their own.</summary>
        internal static bool IsCalled(bool isOpen, bool isInFront) => isOpen && isInFront;

        /// <summary>Shows how far the next move is. Called from the loop that draws the fight.</summary>
        public void Warn()
        {
            var (move, seconds) = coming();
            if (isHeldShown && move == null) return;
            isHeldShown = false;
            int tenths = move == null ? -1 : (int)Math.Ceiling(seconds * 10);
            if (move == shown && tenths == shownTenths) return;
            if (move == null) { if (shown != null) warning.style.display = DisplayStyle.None; shown = null; shownTenths = -1; return; }
            if (shown != move)
            {
                var (colour, _) = ColoursOf(move.Look);
                fill.style.backgroundColor = UnderWords(colour);
                ShowSign(Signs.Of(move));
                warning.style.display = DisplayStyle.Flex;
                warning.BringToFront();
            }
            if (shown != move || (tenths + 9) / 10 != (shownTenths + 9) / 10) words.text = $"{move.Name} in {Math.Max(1, (tenths + 9) / 10)} s";
            shown = move;
            shownTenths = tenths;
            PlaceBar();
            PlaceAlert();
            fill.style.width = Length.Percent(100f * Mathf.Clamp01(1f - (float)(seconds / BossMoves.WarnSeconds)));
        }

        /// <summary>The fight is over or another one is on.</summary>
        public void Stop()
        {
            warning.style.display = alert.style.display = DisplayStyle.None;
            isHeldShown = false;
            shown = null;
            shownTenths = -1;
            End();
        }

        /// <summary>The move lands.</summary>
        /// <param name="bossId">Whose move it is: some bosses have a voice of their own.</param>
        public void Land(BossMove move, string bossId = null)
        {
            if (move == null || !LivelyTouches.IsShown(scene)) return;
            if (!move.IsOfStrong) SoundEffects.PlayBoss(bossId, BossSound.Move); // hours of hunting stay quiet
            if (!GameSettings.FightEffects) return;
            End();
            playing = move;
            age = 0;
            lastFrame = Time.realtimeSinceStartupAsDouble;
            length = move.Kind == MoveKind.Cloud ? BossMoves.CloudSeconds + .6f : move.Kind == MoveKind.Harden ? 1.6f : 1.1f;
            var (first, second) = ColoursOf(move.Look);
            var over = move.Look == MoveLook.Night ? new Color(.02f, .01f, .08f) : first;
            bool soft = veil.resolvedStyle.backgroundImage.texture != null; // on a computer it has no edge (Painted.uss)
            veil.style.unityBackgroundImageTintColor = over;
            veil.style.backgroundColor = soft ? StyleKeyword.Null : over;
            for (int i = 0; i < Puffs; i++)
            {
                var puff = puffs[i];
                puff.style.backgroundColor = i % 3 == 0 ? second : first;
                bool round = move.Look is MoveLook.Fire or MoveLook.Poison or MoveLook.Frost or MoveLook.Water or MoveLook.Sand or MoveLook.Night or MoveLook.Quake;
                float size = round ? 34 + dice.Next(46) : 14 + dice.Next(22);
                puff.style.width = puff.style.height = size;
                float corner = round ? size / 2 : move.Look is MoveLook.Stars or MoveLook.Light ? size / 4 : 2;
                puff.style.borderTopLeftRadius = puff.style.borderTopRightRadius = puff.style.borderBottomLeftRadius = puff.style.borderBottomRightRadius = corner;
                puff.style.rotate = new Rotate(round ? 0 : 45);
                puff.style.opacity = 0;
                puff.style.display = DisplayStyle.Flex;
                puff.userData = new Vector4(dice.Next(1000) / 1000f, dice.Next(1000) / 1000f, dice.Next(1000) / 1000f, i / (float)Puffs);
            }
            timer.Resume();
        }

        private void End()
        {
            timer.Pause();
            if (playing == null) return;
            playing = null;
            veil.style.opacity = 0;
            foreach (var puff in puffs) puff.style.display = DisplayStyle.None;
            foe.style.marginRight = StyleKeyword.Null;
            if (GameSettings.ScreenEffects) scene.style.translate = StyleKeyword.Null;
        }

        private void Frame()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            age += Mathf.Min(.1f, (float)(now - lastFrame));
            lastFrame = now;
            if (playing == null || age >= length) { End(); return; }
            float part = age / length;

            // The boss comes at the player and goes back: once for a hard blow, three times for a flurry.
            float lunge = playing.Kind switch
            {
                MoveKind.Crush => Bump(age, .55f), MoveKind.Flurry => Mathf.Abs(Mathf.Sin(Mathf.Min(1f, age / .75f) * Mathf.PI * 3)) * .6f, _ => Bump(age, .4f) * .25f
            };
            foe.style.marginRight = lunge <= .001f ? StyleKeyword.Null : new StyleLength(lunge * scene.layout.width * .2f); // its place is set elsewhere

            // The whole scene shakes for hard moves.
            if (GameSettings.ScreenEffects && !playing.IsOfStrong && playing.Kind is MoveKind.Crush or MoveKind.Daze)
            {
                float force = Mathf.Max(0, 1 - age / .5f) * (playing.Kind == MoveKind.Crush ? 9 : 5);
                scene.style.translate = new Translate(Mathf.Sin(age * 70) * force, Mathf.Cos(age * 55) * force * .6f);
            }

            float flash = playing.Look == MoveLook.Night ? .62f * Bump(age, length) : playing.Kind == MoveKind.Cloud ? .1f * (1 - part) : .3f * Mathf.Max(0, 1 - age / .35f);
            veil.style.opacity = playing.IsOfStrong ? 0 : flash; // hunting goes on for hours: no flash over the whole picture there
            for (int i = 0; i < Puffs; i++) MovePuff(puffs[i], (Vector4)puffs[i].userData);
        }

        private static float Bump(float at, float length) => at >= length ? 0 : Mathf.Sin(at / length * Mathf.PI);

        // dice: three random numbers and the puff's place in the row, all from 0 to 1.
        private void MovePuff(VisualElement puff, Vector4 dice)
        {
            float x, y, show;
            if (playing.Kind == MoveKind.Cloud)
            {
                // It rolls over the player's side and drifts there while it hurts.
                float turn = Mathf.Repeat(age * (.28f + .12f * dice.z) + dice.w, 1f);
                x = 4 + 42 * dice.x + 5 * Mathf.Sin(age * 1.6f + dice.y * 6);
                y = 88 - 62 * turn;
                show = Mathf.Sin(turn * Mathf.PI) * Mathf.Clamp01(age * 4) * Mathf.Clamp01((length - age) * 2) * .5f;
            }
            else if (playing.Kind == MoveKind.Harden)
            {
                // Pieces close around the boss.
                float angle = dice.w * Mathf.PI * 2, far = Mathf.Lerp(34, 13, Mathf.Clamp01(age / .5f));
                x = 74 + Mathf.Cos(angle) * far * .7f;
                y = 55 + Mathf.Sin(angle) * far;
                show = Mathf.Clamp01(age * 5) * Mathf.Clamp01((length - age) * 2) * .85f;
            }
            else if (playing.Look is MoveLook.Stone or MoveLook.Stars or MoveLook.Gears or MoveLook.Light or MoveLook.Water)
            {
                // They come down on the player.
                float fall = Mathf.Clamp01((age - dice.x * .35f) / .45f);
                x = 8 + 40 * dice.y + (1 - fall) * 14;
                y = Mathf.Lerp(-8, 86 - 10 * dice.z, fall * fall);
                show = fall <= 0 ? 0 : Mathf.Clamp01((length - age) * 3) * .9f;
            }
            else
            {
                // Dust and sparks fly up where the blow lands.
                float up = Mathf.Clamp01(age / .8f);
                x = 26 + (dice.x - .5f) * 60 * up;
                y = 88 - Mathf.Sin(up * Mathf.PI * .8f) * (16 + 26 * dice.y);
                show = Mathf.Clamp01((1 - up) * 1.6f) * .6f;
            }
            puff.style.left = Length.Percent(x);
            puff.style.top = Length.Percent(y);
            puff.style.opacity = show;
        }

        public static (Color first, Color second) ColoursOf(MoveLook look) => look switch
        {
            MoveLook.Fire => (new Color(1f, .45f, .12f), new Color(1f, .8f, .3f)),
            MoveLook.Poison => (new Color(.45f, .62f, .16f), new Color(.75f, .85f, .35f)),
            MoveLook.Frost => (new Color(.55f, .82f, 1f), new Color(.95f, .99f, 1f)),
            MoveLook.Water => (new Color(.2f, .5f, .85f), new Color(.65f, .88f, .98f)),
            MoveLook.Sand => (new Color(.82f, .66f, .36f), new Color(.96f, .86f, .6f)),
            MoveLook.Night => (new Color(.32f, .2f, .6f), new Color(.6f, .45f, .95f)),
            MoveLook.Stars => (new Color(.72f, .62f, 1f), new Color(1f, .96f, .75f)),
            MoveLook.Light => (new Color(1f, .9f, .55f), new Color(1f, 1f, .92f)),
            MoveLook.Thorns => (new Color(.35f, .5f, .2f), new Color(.6f, .42f, .24f)),
            MoveLook.Stone => (new Color(.6f, .56f, .5f), new Color(.8f, .76f, .7f)),
            MoveLook.Gears => (new Color(.85f, .62f, .25f), new Color(.98f, .86f, .5f)),
            _ => (new Color(.72f, .58f, .42f), new Color(.9f, .8f, .66f)),
        };
    }
}
