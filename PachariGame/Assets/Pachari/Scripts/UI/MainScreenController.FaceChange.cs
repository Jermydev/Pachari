using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// On some pages of the story somebody looks different from one paragraph on (see <see cref="StoryFaces.Changes"/>). The picture must not give away
    /// what stands further down, so it turns when the player has had the time to read so far: "Read on" goes a whole screen at once.
    /// The face stands beside the scrolling words on such a page, never among them.
    /// </summary>
    public partial class MainScreenController
    {
        private const long FaceLook = 100, FaceFade = 900; // milliseconds
        private const float WordsInASecond = 4f, FaceScrolls = 4f; // pixels that count as a new place on the page
        private const float FaceLineIsRead = .3f; // of the height of the window: so far up the paragraph was read already

        private void ChangeFaceOnTheWay(string page, ScrollView texts)
        {
            var change = StoryFaces.Changes.FirstOrDefault(c => c.page == page);
            if (change.page == null || texts == null) return;
            var lines = texts.Query<Label>(className: "book__paragraph").ToList();
            var line = lines.FirstOrDefault(l => l.text.StartsWith(change.from));
            var face = actEnding.Q("face-" + change.person);
            var picture = face?.Q<Image>(className: "story-face__picture");
            var portrait = Resources.Load<Texture2D>("Pachari/Faces/portrait_" + change.portrait);
            if (line == null || picture == null || portrait == null) return;
            if (texts.Contains(face)) texts.parent.Insert(texts.parent.IndexOf(texts), face);

            float place = float.MinValue, since = Time.unscaledTime;
            IVisualElementScheduledItem look = null;
            look = texts.schedule.Execute(() =>
            {
                var view = texts.contentViewport.worldBound;
                if (float.IsNaN(view.height) || view.height <= 0f || float.IsNaN(line.worldBound.height)) return;
                if (Mathf.Abs(texts.scrollOffset.y - place) > FaceScrolls) (place, since) = (texts.scrollOffset.y, Time.unscaledTime);
                int before = lines.TakeWhile(l => l != line).Where(l => l.worldBound.yMax > view.yMin).Sum(l => Words(l.text));
                if (!IsFaceTurnDue(line.worldBound.yMin, view.yMin, view.height, before, Time.unscaledTime - since)) return;
                look.Pause();
                TurnFace(picture, portrait);
            }).Every(FaceLook);

            static int Words(string text) => text.Split(' ').Length;
        }

        /// <summary>The new picture comes up over the old one, so that the face is never gone.</summary>
        private static void TurnFace(Image picture, Texture2D portrait)
        {
            var next = new Image { image = portrait, scaleMode = picture.scaleMode, pickingMode = PickingMode.Ignore };
            next.style.position = Position.Absolute;
            next.style.left = next.style.top = next.style.right = next.style.bottom = 0;
            next.style.opacity = 0f;
            next.style.transitionProperty = new List<StylePropertyName> { new("opacity") };
            next.style.transitionDuration = new List<TimeValue> { new(FaceFade, TimeUnit.Millisecond) };
            picture.Add(next);
            next.schedule.Execute(() => next.style.opacity = 1f).StartingIn(50);
            next.schedule.Execute(() => { picture.image = portrait; next.RemoveFromHierarchy(); }).StartingIn(FaceFade + 150);
        }

        /// <param name="before">Words that stand in the window above the paragraph.</param>
        /// <param name="seconds">How long the page has been standing at this place.</param>
        internal static bool IsFaceTurnDue(float line, float top, float height, int before, float seconds) =>
            line < top + height * .97f && (line <= top + height * FaceLineIsRead || seconds >= before / WordsInASecond);
    }
}
