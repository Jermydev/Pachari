using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The pages on which the player strikes the flint himself (see <see cref="StoryFlints"/>). The text stands there up to that sentence, with the flint below
    /// it, and the rest comes when the third spark has caught. The window's button never leads past the flint unseen: from farther up it goes down page by page.
    /// It leads on for whoever knows the page already, or has not struck for a while. Escape goes on at once.
    /// </summary>
    public partial class MainScreenController
    {
        private const float FlintPatience = 8f, FlintLook = .25f; // seconds
        private const float AfterFlint = 1f; // so long a press of the flint cannot turn the page by mistake
        private const long FlintSound = 260, FlintSlide = 16; // milliseconds

        private FlintStone flint;
        private Action goOnFromFlint;
        private float flintWaited, flintDoneAt = float.MinValue;

        /// <summary>Puts a page into the window; on a page with a flint first only the part before it.</summary>
        private void AddStoryPage(ScrollView texts, string page, string text, bool known, Func<string, VisualElement> write)
        {
            ForgetFlint();
            if (StoryFlints.Before(page, text) is not { } before)
            {
                texts.Add(write(text));
                return;
            }
            var part = write(before);
            var close = actEnding.Q<Button>("act-ending-close");
            var stone = flint = new FlintStone();
            texts.Add(part);
            texts.Add(stone);
            RefreshActButton();
            if (page == StoryFlints.FirstFire) stone.Add(Words("Strike the flint", "flint__words")); // the first time it says what it is
            flintWaited = known ? FlintPatience : 0f;
            stone.Sparked += () => { flintWaited = Mathf.Min(flintWaited, known ? FlintPatience : 0f); WantCue(Cue.SwitchOn); };
            stone.Caught += () =>
            {
                WantCue(Cue.SwitchOn);
                stone.schedule.Execute(() => SoundEffects.PlayCue(Cue.Open)).StartingIn(FlintSound);
            };
            stone.Burning += () => GoOn(true);
            stone.schedule.Execute(() => LookAtFlint(texts, close)).Every((long)(FlintLook * 1000));

            // The space bar strikes as well, wherever the focus is.
            actEnding.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Space || flint != stone || !IsInView(texts, stone)) return;
                stone.Press();
                Swallow(e);
            }, TrickleDown.TrickleDown);

            goOnFromFlint = () => GoOn(false);
            void GoOn(bool struck)
            {
                if (flint != stone) return;
                ForgetFlint();
                flintDoneAt = struck ? Time.unscaledTime : float.MinValue;
                int read = part.Query(className: "act-ending__text").ToList().Count;
                var whole = write(text);
                texts.Remove(stone);
                texts.Insert(texts.IndexOf(part), whole);
                texts.Remove(part);
                RefreshActButton();
                close.style.visibility = StyleKeyword.Null;
                close.Focus();
                var paragraphs = whole.Query(className: "act-ending__text").ToList();
                if (!GameSettings.ScreenEffects) return;
                foreach (var next in paragraphs.Skip(read)) FadeIn(next);
                if (read > 0) SlideTo(texts, paragraphs[read - 1]);
            }
        }

        private void ForgetFlint() => (flint, goOnFromFlint) = (null, null);

        // Without a layout (nothing has a size yet) it counts as seen.
        private static bool IsInView(ScrollView texts, VisualElement element)
        {
            Rect view = texts.contentViewport.worldBound, place = element.worldBound;
            return !(view.height > 0f) || !(place.height > 0f) || place.center.y > view.yMin && place.center.y < view.yMax;
        }

        // Four times a second: the button makes way for the flint as long as there is time to strike it.
        private void LookAtFlint(ScrollView texts, Button close)
        {
            if (flint == null) return;
            bool seen = IsInView(texts, flint);
            if (seen) flintWaited += FlintLook;
            bool wait = seen && (flintWaited < FlintPatience || flint.Burns);
            if (wait == (close.resolvedStyle.visibility == Visibility.Hidden)) return;
            bool focused = close.focusController?.focusedElement is var there && (there == close || there == flint || there == null);
            close.style.visibility = wait ? Visibility.Hidden : StyleKeyword.Null;
            if (focused && wait) flint.Focus();
        }

        private static void FadeIn(VisualElement element)
        {
            element.style.opacity = 0f;
            element.AddToClassList("flint-after");
            element.schedule.Execute(() => element.style.opacity = 1f).StartingIn(50);
        }

        // The line that has just come true moves up, so that what follows has room below it.
        private void SlideTo(ScrollView texts, VisualElement line) =>
            Slide(texts, () => Mathf.Clamp(texts.contentContainer.WorldToLocal(line.worldBound).y - 12f, 0f, Mathf.Max(0f, MostScroll(texts))), 700f, null);

        private IVisualElementScheduledItem textSlide; // only one at a time

        /// <summary>Moves the text down softly, in so many milliseconds, or at once with none. Where to is asked anew each time, because the text may still grow.</summary>
        private void Slide(ScrollView texts, Func<float> to, float duration, Action arrived)
        {
            textSlide?.Pause();
            float from = texts.scrollOffset.y, at = duration > 0f ? 0f : 1f;
            void Move() => texts.scrollOffset = new Vector2(0f, Mathf.Lerp(from, Mathf.Max(from, to()), Mathf.SmoothStep(0f, 1f, at)));
            if (at >= 1f) { Move(); arrived?.Invoke(); return; }
            IVisualElementScheduledItem slide = null;
            slide = textSlide = texts.schedule.Execute(time =>
            {
                at = Mathf.Min(1f, at + time.deltaTime / duration);
                Move();
                if (at < 1f) return;
                slide.Pause();
                arrived?.Invoke();
            }).Every(FlintSlide);
        }
    }
}
