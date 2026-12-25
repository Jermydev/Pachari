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
        private const string WaitingMessage = "small-message--waits";
        private const float BarEdge = 16f;
        private readonly System.Collections.Generic.List<VisualElement> barMessages = new();
        private readonly System.Collections.Generic.List<float> barWidths = new();
        private float barRoom, barRight;
        private bool barTaken; // the width and the place of the messages are those of the bar

        /// <summary>On the page of a fight, the party, the quests, the town, the bank or the shop the messages lie in the free part of the bottom bar, not over the buttons there.</summary>
        private bool MessagesInBar => itemToastStack != null && itemToastStack.ClassListContains("item-toast-stack--bar");

        /// <summary>For a page with buttons down to its lower right corner: a message there would take the click that was meant for one of them.</summary>
        private void MessagesOffThePage()
        {
            itemToastStack?.AddToClassList(phoneLayout ? "item-toast-stack--header" : "item-toast-stack--bar");
            PlaceContentToasts();
        }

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
            var home = news > 0 ? contentToastStack : itemToastStack;
            if (MessagesInBar) { TellMore(FoldInBar(hasNews), home); return; }
            LeaveBar();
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
            TellMore(hidden, home);
        }

        // In the bottom bar: the newest ones that fit beside the text there. The others wait out of sight but keep their size,
        // which tells whether they fit. Returns how many wait.
        private int FoldInBar(bool hasNews)
        {
            barTaken = true;
            KnowMessages(hasNews);
            barWidths.Clear();
            int fresh = 0;
            for (int i = barMessages.Count - 1; i >= 0; i--)
                if (barMessages[i].layout.width > 1f) barWidths.Add(barMessages[i].layout.width); else fresh++; // no size before its first frame
            int show = BarMessages.Fitting(barWidths, barRoom), sized = 0;
            for (int i = barMessages.Count - 1; i >= 0; i--)
            {
                bool shown = barMessages[i].layout.width > 1f && sized++ < show;
                SetDisplay(barMessages[i], true);
                barMessages[i].EnableInClassList(WaitingMessage, !shown);
            }
            if (barRoom > 0f)
            {
                itemToastStack.style.width = barRoom;
                itemToastStack.style.right = barRight;
            }
            return barMessages.Count - fresh - show;
        }

        // All messages of the two stacks, the oldest first.
        private void KnowMessages(bool hasNews)
        {
            barMessages.RemoveAll(message => message.parent == null || message.parent != contentToastStack && message.parent != itemToastStack);
            if (hasNews)
                for (int i = 0; i < contentToastStack.childCount; i++)
                    if (contentToastStack[i] != moreMessages && !barMessages.Contains(contentToastStack[i])) barMessages.Add(contentToastStack[i]);
            foreach (var toast in itemToastOrder) if (!barMessages.Contains(toast.Root)) barMessages.Add(toast.Root);
        }

        private void LeaveBar()
        {
            if (!barTaken) return; // not by the messages: all of them can end in one moment
            barTaken = false;
            foreach (var message in barMessages) message.RemoveFromClassList(WaitingMessage);
            barMessages.Clear();
            itemToastStack.style.width = StyleKeyword.Null;
            itemToastStack.style.right = StyleKeyword.Null;
        }

        // Called with the text at the left (NowBar): how much of the bar is for that and how much for the messages.
        private void ShareBar()
        {
            var left = IsShown(nowText) ? nowText : resourceChangeRow;
            var bar = OnPanel(resourceChangeBar);
            if (!MessagesInBar || left == null || !(bar.width > 0f) || !(OnPanel(left).width > 0f))
            {
                KeepFree(StyleKeyword.Null);
                return;
            }
            float start = OnPanel(left).x, end = bar.xMax - BarEdge;
            foreach (var button in new VisualElement[] { nowGo, stopAfterButton, stopAfterWords })
                if (IsShown(button) && OnPanel(button).width > 0f) end = UnityEngine.Mathf.Min(end, OnPanel(button).x - BarMessages.Gap);
            float width = end - start;
            KeepFree(width - BarMessages.TextRoom(width));
            float text = left != nowText ? RowWidth(start)
                : nowText.MeasureTextSize(nowText.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            barRoom = BarMessages.MessageRoom(width, text);
            barRight = OnPanel(itemToastStack.parent).xMax - end;
        }

        // The line of what was gained, up to its last thing.
        private float RowWidth(float start) => resourceChangeItems == null || resourceChangeItems.childCount == 0 ? 0f
            : OnPanel(resourceChangeItems[resourceChangeItems.childCount - 1]).xMax - start;

        // Free inside the text, not beside it: the buttons after it stay where they are.
        private void KeepFree(StyleLength room)
        {
            nowText.style.paddingRight = room;
            if (resourceChangeRow != null) resourceChangeRow.style.paddingRight = room;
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
