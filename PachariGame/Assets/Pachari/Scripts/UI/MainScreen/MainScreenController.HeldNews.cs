using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Small news wait while a window lies over them, so none is over before it can be read. Their time begins again when the
    /// window is closed. Also clears what a page still says about the profile before this one.
    /// </summary>
    public partial class MainScreenController
    {
        private const int MostHeldNews = 12, MostNewsAtOnce = 3, MostHeldNotices = 3;
        private const float NoticeSeconds = 3.5f;
        private readonly List<VisualElement> heldNews = new();
        private readonly List<string> heldNotices = new();
        private float nextNoticeAt;
        private string noticeNow; // the line in statusText, as long as it may still be read

        // Called from Update. A card that is taken off the screen keeps its timers, and they start anew when it is put back.
        private void TickHeldNews()
        {
            // A window came by itself over a line that had only just begun, as the companion after act 1.
            if (noticeNow != null && LiesUnderAWindow && statusText?.ClassListContains(NoticeShown) == true)
            {
                statusText.RemoveFromClassList(NoticeShown);
                noticeHide?.Pause();
                HoldNotice(noticeNow);
            }
            int shown = contentToastStack?.panel != null ? contentToastStack.childCount : 0;
            if (shown == 0 && heldNews.Count == 0 && heldNotices.Count == 0) return;
            if (IsWindowOpen() || WindowComes)
            {
                for (int i = 0; i < shown; i++)
                    if (contentToastStack[i].ClassListContains("content-toast")) heldNews.Add(contentToastStack[i]);
                foreach (var card in heldNews) card.RemoveFromHierarchy();
                if (heldNews.Count > MostHeldNews) heldNews.RemoveRange(0, heldNews.Count - MostHeldNews);
                return;
            }
            // The oldest first, and no more at once than can be read. The others follow as these go.
            for (; heldNews.Count > 0 && shown < MostNewsAtOnce; shown++)
            {
                contentToastStack?.Add(heldNews[0]);
                heldNews.RemoveAt(0);
            }
            if (heldNotices.Count == 0 || Time.unscaledTime < nextNoticeAt) return;
            string next = heldNotices[0];
            heldNotices.RemoveAt(0);
            nextNoticeAt = Time.unscaledTime + NoticeSeconds;
            ShowNotice(next, listed: false);
        }

        private const string NoticeShown = "status-notice--shown";

        // Only windows that open by themselves count: in the others a line is the answer to a click. The prologue comes a moment after the first quest.
        private bool LiesUnderAWindow => IsActEndingOpen || IsPetGiftOpen || WindowComes || currentSession?.Fire.PrologueWaits == true
            || welcomeModal?.style.display == DisplayStyle.Flex || gearMoment?.style.display == DisplayStyle.Flex;

        // The end of an act, and then the companion, open within half a second (see SetupActEnding and SetupPetGift): no reward flashes up before them.
        private bool WindowComes => currentSession != null && (currentSession.Quests.ActNews > 0 || currentSession.Companions.FreeNews) && !MustPetGiftWait;

        private bool HoldNotice(string message)
        {
            if (!LiesUnderAWindow) return false;
            heldNotices.Remove(message);
            heldNotices.Add(message);
            if (heldNotices.Count > MostHeldNotices) heldNotices.RemoveAt(0);
            return true;
        }

        /// <summary>Another profile is open: nothing on the screen may still speak of the last one.</summary>
        private void ForgetLastProfile()
        {
            heldNews.Clear();
            heldNotices.Clear();
            for (int i = (contentToastStack?.childCount ?? 0) - 1; i >= 0; i--)
                if (contentToastStack[i].ClassListContains("content-toast")) contentToastStack.RemoveAt(i);
            statusText?.RemoveFromClassList(NoticeShown);
            noticeNow = null;
            if (shopStatus != null) shopStatus.text = "";
            ForgetShop();
            bigBuyAsked = null;
            triedLookId = null;
            fishingAreaId = fishingPreviewRodId = null;
            ForgetAreas();
            selectedCraftingRecipe = null;
            selectedCraftingRecipeIds.Clear();
            willLastAction = null;
            forecastActionBySkill.Clear();
            lastPlaceBySkill.Clear();
            boardTab = BoardTab.Story;
            questViewMode = Pachari.Game.QuestJournalView.Active;
        }
    }
}
