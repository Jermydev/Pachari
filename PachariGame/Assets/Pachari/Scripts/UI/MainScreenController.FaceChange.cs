using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// On some pages of the story somebody looks different from one paragraph on (see <see cref="StoryFaces.Changes"/>): the picture turns when the
    /// player has scrolled so far, not before. A face that stands beside the words walks along with them on such a page, or nobody would see it.
    /// </summary>
    public partial class MainScreenController
    {
        private const long FaceLook = 100, FaceFade = 350; // milliseconds
        private const float FaceTurnsAt = .62f; // of the height of the window: so far down the paragraph is being read
        private const float FaceTurnsWithoutScrolling = 20f; // seconds, when the whole page fits on the screen

        private void ChangeFaceOnTheWay(string page, ScrollView texts)
        {
            var change = StoryFaces.Changes.FirstOrDefault(c => c.page == page);
            if (change.page == null || texts == null) return;
            var line = texts.Query<Label>().ToList().FirstOrDefault(l => l.text.StartsWith(change.from));
            var face = actEnding.Q("face-" + change.person);
            var picture = face?.Q<Image>(className: "story-face__picture");
            var portrait = Resources.Load<Texture2D>("Pachari/Faces/portrait_" + change.portrait);
            if (line == null || picture == null || portrait == null) return;
            bool walks = texts.Contains(face), turned = false;
            float opened = Time.unscaledTime;
            picture.style.transitionProperty = new[] { new StylePropertyName("opacity") }.ToList();
            picture.style.transitionDuration = new[] { new TimeValue(FaceFade, TimeUnit.Millisecond) }.ToList();
            texts.schedule.Execute(() =>
            {
                var view = texts.contentViewport.worldBound;
                if (float.IsNaN(view.height) || view.height <= 0f || float.IsNaN(line.worldBound.height)) return;
                float scrolled = texts.verticalScroller.value, most = texts.verticalScroller.highValue;
                if (walks) face.style.top = Mathf.Clamp(scrolled - face.parent.layout.y, 0f, Mathf.Max(0f, face.parent.layout.height - face.layout.height));
                if (turned || !IsFaceTurnDue(line.worldBound.yMin, view.yMin, view.height, scrolled, most, Time.unscaledTime - opened)) return;
                turned = true;
                picture.style.opacity = 0f;
                picture.schedule.Execute(() => { picture.image = portrait; picture.style.opacity = 1f; }).StartingIn(FaceFade);
            }).Every(FaceLook);
        }

        /// <summary>The paragraph has come up into the part of the window that is being read, or the page is at its end.</summary>
        internal static bool IsFaceTurnDue(float line, float top, float height, float scrolled, float most, float seconds) =>
            most <= 1f ? seconds >= FaceTurnsWithoutScrolling : line <= top + height * FaceTurnsAt || scrolled >= most - 1f;
    }
}
