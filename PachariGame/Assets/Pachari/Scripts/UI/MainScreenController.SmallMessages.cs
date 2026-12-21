using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Keeps the small messages at the right side few: news and gained items together never show more than three at once.
    /// The others are counted in one short line, and the Notifications list has them all.
    /// </summary>
    public partial class MainScreenController
    {
        private const int MostSmallMessages = 3, MostNewsBesideItems = 2, MostMessagesKept = 12;
        private Label moreMessages;
        private int moreMessagesCount;

        /// <summary>On the page of a fight or the party the messages lie in the free part of the bottom bar, not over the buttons there.</summary>
        private bool MessagesInBar => itemToastStack != null && itemToastStack.ClassListContains("item-toast-stack--bar");

        private readonly System.Collections.Generic.List<UnityEngine.Rect> noticeAvoids = new();

        /// <summary>The short line under the top bar lies below a beginner tip or the peddler's message that stands there, never behind it.</summary>
        private void PlaceNotice()
        {
            if (statusText == null || phoneLayout || uiRoot?.Q("header") is not { } header || !(statusText.layout.width > 0)) return;
            noticeAvoids.Clear();
            foreach (var box in new[] { guideBox, merchantToast })
                if (box?.panel != null && IsShown(box) && box.worldBound.width > 1f) noticeAvoids.Add(OnPanel(box));
            var line = OnPanel(statusText);
            line.y = OnPanel(header).yMax - 20f; // it hangs from the edge of the bar
            float top = GuidePlacement.LineTop(line, noticeAvoids);
            if (UnityEngine.Mathf.Abs(statusText.layout.y - top) > .5f) statusText.style.top = top;
        }

        // Called from Update, after the old ones went. The latest are shown.
        private void FoldSmallMessages()
        {
            int items = itemToastOrder.Count, news = 0;
            bool hasNews = contentToastStack?.panel != null;
            if (hasNews) for (int i = 0; i < contentToastStack.childCount; i++) if (contentToastStack[i] != moreMessages) news++;
            if (items + news == 0 && moreMessagesCount == 0) return;
            int newsRoom = items > 0 ? MostNewsBesideItems : MostSmallMessages, hidden = 0, shown = 0;
            if (hasNews)
                for (int i = contentToastStack.childCount - 1; i >= 0; i--)
                {
                    if (contentToastStack[i] == moreMessages) continue;
                    bool show = shown < newsRoom;
                    SetDisplay(contentToastStack[i], show);
                    if (show) shown++; else hidden++;
                }
            // Where the pop-ups lie over the end of the bottom bar there is room for one.
            int most = itemToastStack != null && itemToastStack.ClassListContains("item-toast-stack--header") ? shown + 1 : MostSmallMessages;
            for (int i = items - 1; i >= 0; i--)
            {
                bool show = shown < most;
                SetDisplay(itemToastOrder[i].Root, show);
                if (show) shown++; else hidden++;
            }
            TellMore(hidden, news > 0 ? contentToastStack : itemToastStack);
        }

        private void TellMore(int hidden, VisualElement stack)
        {
            if (moreMessages == null)
            {
                moreMessages = Words("", "more-messages");
                moreMessages.pickingMode = PickingMode.Ignore;
            }
            if (hidden == 0 || stack == null) moreMessages.RemoveFromHierarchy();
            else if (moreMessages.parent != stack) { moreMessages.RemoveFromHierarchy(); stack.Insert(0, moreMessages); }
            if (hidden == moreMessagesCount) return;
            moreMessagesCount = hidden;
            moreMessages.text = $"and {hidden} more";
        }
    }
}
