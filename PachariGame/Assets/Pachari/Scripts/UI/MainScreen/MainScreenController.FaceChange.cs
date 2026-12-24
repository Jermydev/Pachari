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
        private const float WordsInASecond = 4f; // an unhurried reader: rather a little late than too early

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

            var words = lines.Select(l => l.text.Split(' ').Length).ToList();
            int wanted = words.Take(lines.IndexOf(line)).Sum();
            float read = 0f, looked = Time.unscaledTime;
            IVisualElementScheduledItem look = null;
            look = texts.schedule.Execute(() =>
            {
                var view = texts.contentViewport.worldBound;
                if (float.IsNaN(view.height) || view.height <= 0f || float.IsNaN(line.worldBound.height)) return;
                int WordsUpTo(float y) => lines.TakeWhile(l => l.worldBound.yMax <= y).Select((_, at) => words[at]).Sum();
                read = ReadSoFar(read, Time.unscaledTime - looked, WordsUpTo(view.yMin), WordsUpTo(view.yMax));
                looked = Time.unscaledTime;
                if (read < wanted || line.worldBound.yMin > view.yMax) return;
                look.Pause();
                TurnFace(picture, portrait);
            }).Every(FaceLook);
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

        /// <summary>How many words of the page the player can have read by now: they go on at an even pace, but not beyond what is on the screen, and what was scrolled away is read.</summary>
        internal static float ReadSoFar(float read, float seconds, int scrolledAway, int inSight) =>
            Mathf.Max(scrolledAway, read, Mathf.Min(read + seconds * WordsInASecond, inSight));
    }
}
