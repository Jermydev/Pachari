using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A wooden panel that lies over a picture and folds away to a small plaque with a click on its title, so the
    /// picture can be seen. It remembers for next time whether it was folded.
    /// </summary>
    public sealed class FoldPanel : VisualElement
    {
        private const string KeyStart = "Pachari.Folded.";
        private readonly string key;
        private readonly Button head;
        private readonly Label title, arrow;

        /// <summary>What folds away: add the contents here.</summary>
        public VisualElement Body { get; } = new();

        /// <summary>The words on the title, for example with a count while there is one.</summary>
        public string Title { set => title.text = value; }

        /// <param name="key">The name it remembers its state under.</param>
        public FoldPanel(string key, string title)
        {
            this.key = KeyStart + key;
            name = key + "-panel";
            AddToClassList("fold-panel");
            head = new Button(() => Folded = !Folded) { name = key + "-fold" };
            head.AddToClassList("fold-panel__head");
            this.title = new Label(title) { pickingMode = PickingMode.Ignore };
            this.title.AddToClassList("fold-panel__title");
            arrow = new Label { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("fold-panel__arrow");
            head.Add(this.title);
            head.Add(arrow);
            Body.AddToClassList("fold-panel__body");
            Add(head);
            Add(Body);
            Show(PlayerPrefs.GetInt(this.key, 0) == 1);
        }

        public bool Folded
        {
            get => ClassListContains("fold-panel--folded");
            set
            {
                if (value == Folded) return;
                PlayerPrefs.SetInt(key, value ? 1 : 0);
                Show(value);
            }
        }

        /// <summary>Folds or opens without a click. Once the player did it by hand, their choice stays.</summary>
        public void FoldByItself(bool folded)
        {
            if (folded != Folded && !PlayerPrefs.HasKey(key)) Show(folded);
        }

        private void Show(bool folded)
        {
            EnableInClassList("fold-panel--folded", folded);
            Body.style.display = folded ? DisplayStyle.None : DisplayStyle.Flex;
            arrow.text = folded ? "+" : "\u2013";
            head.tooltip = folded ? "Show this" : "Fold this away";
        }
    }
}
