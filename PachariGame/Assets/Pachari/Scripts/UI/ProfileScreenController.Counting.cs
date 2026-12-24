using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The loading picture: shown while a long time away is counted up. It lies over everything, and no click, key or controller gets past it.
    /// </summary>
    public partial class ProfileScreenController
    {
        internal const string CountingLine = "Counting up what happened while you were away";

        private VisualElement counting, countingFill;
        private IVisualElementScheduledItem countingTick;

        private void ShowCounting()
        {
            if (counting == null)
            {
                counting = new VisualElement { name = "counting", focusable = true };
                counting.AddToClassList("screen");
                counting.AddToClassList("profile-screen");
                counting.AddToClassList("counting");
                foreach (string part in new[] { "backdrop", "shade", "frame" })
                {
                    var layer = new VisualElement { pickingMode = PickingMode.Ignore };
                    layer.AddToClassList("profile-screen__" + part);
                    counting.Add(layer);
                }
                var box = new VisualElement { pickingMode = PickingMode.Ignore };
                box.AddToClassList("counting__box");
                var line = new Label(CountingLine) { pickingMode = PickingMode.Ignore };
                line.AddToClassList("counting__line");
                var bar = new VisualElement { name = "counting-bar", pickingMode = PickingMode.Ignore };
                bar.AddToClassList("bar");
                bar.AddToClassList("counting__bar");
                countingFill = new VisualElement { name = "counting-fill", pickingMode = PickingMode.Ignore };
                countingFill.AddToClassList("bar__fill");
                bar.Add(countingFill);
                box.Add(line);
                box.Add(bar);
                counting.Add(box);
                countingTick = counting.schedule.Execute(MoveCountingBar).Every(0);
            }
            profileScreen.parent.Add(counting); // again each time, so it is above everything
            counting.style.display = DisplayStyle.Flex;
            profileScreen.style.display = DisplayStyle.None;
            fx?.Hide();
            MoveCountingBar();
            countingTick.Resume();
            counting.Focus(); // so that Enter does not press Play a second time
        }

        private void MoveCountingBar() => countingFill.style.width = Length.Percent(game.CountedPart * 100);

        private void HideCounting()
        {
            if (counting == null) return;
            countingTick.Pause();
            counting.RemoveFromHierarchy();
        }
    }
}
