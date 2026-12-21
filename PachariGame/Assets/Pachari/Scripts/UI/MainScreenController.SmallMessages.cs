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

        /// <summary>On the page of a fight the messages lie in the free part of the bottom bar, not over the enemy's rule and drops.</summary>
        private bool MessagesInBar => itemToastStack != null && itemToastStack.ClassListContains("item-toast-stack--bar");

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
