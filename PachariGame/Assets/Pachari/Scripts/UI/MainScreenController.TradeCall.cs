using Pachari.Audio;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// "Mira wants to trade", on whatever page the player is: the same kind of call as for a party, in the same place. Open goes
    /// to the trade, Not now tells the friend kindly. It never lies over a fight: there the line under the header says it, and
    /// the call comes when another page is open. It goes away with the request. A second request waits until this one is answered
    /// (the host keeps the line, see TradeSync).
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement tradeCall;
        private Image tradeCallPicture;
        private Label tradeCallTitle;
        private string tradeCallShown; // the request on the screen, null for none
        private string tradeCallHeard; // the last one that knocked
        private bool IsTradeCallOpen => tradeCallShown != null;

        private void SetupTradeCall()
        {
            tradeCall?.RemoveFromHierarchy();
            tradeCallShown = null;
            tradeCall = RaidView.Box("party-call");
            tradeCall.name = "trade-call";
            var head = RaidView.Add(tradeCall, RaidView.Box("party-call__head"));
            tradeCallPicture = RaidView.Add(head, RaidView.Picture("party-call__picture"));
            var body = RaidView.Add(head, RaidView.Box("party-call__body"));
            tradeCallTitle = RaidView.Add(body, RaidView.Text("party-call__title"));
            RaidView.Add(body, RaidView.Text("party-call__note")).text = "Look what they offer. Nothing changes hands until both of you accept.";
            var buttons = RaidView.Add(tradeCall, RaidView.Box("party-call__buttons"));
            buttons.Add(RaidView.MakeButton("Open", OpenTradeCall, "trade-call-open", "button--primary"));
            buttons.Add(RaidView.MakeButton("Not now", RefuseTradeCall, "trade-call-later"));
            SetDisplay(tradeCall, false);
            mainScreen?.Add(tradeCall);
            tradeCall.schedule.Execute(RefreshTradeCall).Every(250); // another page, a fight that began, or an answer
        }

        private void OpenTradeCall()
        {
            CloseEverythingOpen(); // nothing may lie over the trade
            tradeLink?.Reply(true);
            RefreshTradeCall();
        }

        private void RefuseTradeCall()
        {
            tradeLink?.Reply(false);
            RefreshTradeCall();
        }

        private bool WatchesFight =>
            selected != null && IsCombatSkill(selected.Id) && currentSession?.Combat.IsActive == true
            || towerView != null && towerView.Visible && currentSession?.Tower.IsRunning == true
            || currentSession?.Raids.IsFighting == true;

        private void RefreshTradeCall()
        {
            if (tradeCall == null) return;
            if (currentSession != null && tradeLink != null && tradeLink.Stage == TradeStage.Asked && tradeCallHeard != tradeLink.Tid)
            {
                tradeCallHeard = tradeLink.Tid; // also during a fight, where only the line says it
                SoundEffects.PlayCue(Cue.TradeAsked);
            }
            bool show = currentSession != null && tradeLink != null && tradeLink.Stage == TradeStage.Asked && !WatchesFight && !IsShortcutBlocked();
            if (!show)
            {
                tradeCallShown = null;
                SetDisplay(tradeCall, false);
                return;
            }
            // Under the party's call when that is there too.
            if (IsPartyCallOpen && IsShown(partyPopup))
            {
                tradeCall.style.left = partyPopup.layout.xMin;
                tradeCall.style.top = partyPopup.layout.yMax + 8f;
            }
            else PlaceUnderButton(tradeCall, partyRow);
            if (tradeCallShown == tradeLink.Tid) return;
            tradeCallShown = tradeLink.Tid;
            tradeCallTitle.text = $"{tradeLink.PartnerName} wants to trade";
            var (style, level) = PartyClassOf(tradeLink.PartnerId);
            tradeCallPicture.image = Resources.Load<Texture2D>($"Pachari/CampSeats/near_{CampView.CharacterFor(style, level)}");
            SetDisplay(tradeCall, true);
            tradeCall.BringToFront();
        }
    }
}
