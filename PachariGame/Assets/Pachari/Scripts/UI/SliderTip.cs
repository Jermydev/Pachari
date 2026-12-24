using System;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A small sign above the handle of a slider that says what it stands at. It is there while the handle is held, goes along with it, and shows for a moment
    /// when keys or a controller move the slider.
    /// </summary>
    internal sealed class SliderTip
    {
        private const long AfterKeys = 1200, AfterMouse = 250;
        private readonly Slider slider;
        private readonly Func<float, string> words;
        private readonly Label sign;
        private readonly IVisualElementScheduledItem hide;

        /// <summary>The mouse holds the handle now.</summary>
        public bool IsHeld { get; private set; }

        /// <param name="released">When the mouse lets go, and at once for every step of the keys.</param>
        public static SliderTip On(Slider slider, Func<float, string> words, Action<float> released = null) => slider == null ? null : new SliderTip(slider, words, released);

        /// <summary>"35%", and which end is which.</summary>
        public static string Percent(float value) => (int)Math.Round(value * 100f) switch { <= 0 => "0%  off", >= 100 => "100%  max", var percent => $"{percent}%" };

        private SliderTip(Slider slider, Func<float, string> words, Action<float> released)
        {
            (this.slider, this.words) = (slider, words);
            slider.pageSize = 0; // a click anywhere brings the handle there
            slider.fill = true;
            var handle = slider.Q("unity-dragger");
            handle.Q("slider-tip")?.RemoveFromHierarchy();
            var place = new VisualElement { name = "slider-tip", pickingMode = PickingMode.Ignore };
            place.AddToClassList("slider-tip");
            sign = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            sign.AddToClassList("slider-tip__text");
            place.Add(sign);
            handle.Add(place);
            hide = slider.schedule.Execute(() => { if (!IsHeld) slider.RemoveFromClassList("slider--told"); });
            hide.Pause();

            slider.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) { IsHeld = true; Show(); } }, TrickleDown.TrickleDown);
            void LetGo()
            {
                if (!IsHeld) return;
                IsHeld = false;
                hide.ExecuteLater(AfterMouse);
                released?.Invoke(slider.value);
            }
            slider.RegisterCallback<PointerUpEvent>(_ => LetGo());
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => LetGo(), TrickleDown.TrickleDown);
            slider.RegisterValueChangedCallback(e =>
            {
                if (e.target != slider) return;
                Show();
                if (IsHeld) return;
                hide.ExecuteLater(AfterKeys);
                released?.Invoke(e.newValue);
            });
        }

        private void Show()
        {
            sign.text = words(slider.value);
            slider.AddToClassList("slider--told");
        }
    }
}
