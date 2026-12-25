using System;
using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// "Larger text" in Settings: only the letters grow, buttons and pictures keep their size. Every font size of the game is a
    /// variable of UI/TextSizes.uss, and one class on the whole panel says which row of them counts. So it costs nothing while
    /// playing, and hover cards and opened lists follow like everything else.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly string[] LargerTextNames = { "Normal", "10% larger", "25% larger", "40% larger" };
        private DropdownField largerTextPicker;

        private void SetUpLargerText(VisualElement root)
        {
            largerTextPicker = root.Q<DropdownField>("settings-larger-text");
            if (largerTextPicker == null) return;
            if (UnityEngine.Application.isMobilePlatform) // the phone has its own layout, full to the edge, with larger letters already
            {
                largerTextPicker.RemoveFromHierarchy();
                largerTextPicker = null;
                return;
            }
            largerTextPicker.choices = LargerTextNames.ToList();
            largerTextPicker.RegisterValueChangedCallback(change =>
            {
                int step = Array.IndexOf(LargerTextNames, change.newValue);
                if (step < 0) return;
                GameSettings.TextPercent = GameSettings.TextPercents[step];
                // The settings above it grow too, and it stays in view, so that one can try the next step.
                if (largerTextPicker.GetFirstAncestorOfType<ScrollView>() is { } list)
                    list.contentContainer.RegisterCallbackOnce<GeometryChangedEvent>(_ => list.ScrollTo(largerTextPicker));
                ApplyLargerText();
            });
        }

        private void LoadLargerText()
        {
            largerTextPicker?.SetValueWithoutNotify(LargerTextNames[Array.IndexOf(GameSettings.TextPercents, GameSettings.TextPercent)]);
            ApplyLargerText();
        }

        // The class stands on the panel, because opened lists hang beside the screen, and on the screen, where the pages make room (UI/LargerText.uss).
        private void ApplyLargerText()
        {
            var screen = GetComponent<UIDocument>()?.rootVisualElement;
            if (screen?.panel == null) return;
            foreach (var root in new[] { screen.panel.visualTree, screen })
            {
                foreach (int percent in GameSettings.TextPercents) root.EnableInClassList("text-" + percent, percent == GameSettings.TextPercent);
                root.EnableInClassList("larger-text", GameSettings.TextPercent > 100);
            }
            // Unity draws a text anew only when its box changes, and a box of fixed size keeps the old letters.
            screen.panel.visualTree.Query<TextElement>().ForEach(text => text.MarkDirtyRepaint());
            if (actionList != null) FitCardsToWidth(actionList); // squares grow with the letters
        }
    }
}
