using Pachari.Game;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The Party button in the top bar, and the pop-up when friends call. Alone the page can be read, and nothing on it can
    /// be started (RaidView). Which call counts is decided by <see cref="PartyCalls"/>.
    /// </summary>
    public partial class MainScreenController
    {
        private const float PartyLookSeconds = .25f, GlowSeconds = .7f;

        private VisualElement partyRow, partyPopup;
        private Label partyRowCount, partyPopupTitle, partyPopupNote;
        private Image partyPopupPicture;
        private readonly PartyCalls partyCalls = new();
        private string partyPopupBoss, partyNoticeBoss;
        private float partyTimer;

        private VisualElement CreatePartyRow()
        {
            partyRow = CreateNavRow("P", "badge--party", "Party", Resources.Load<Texture2D>("Pachari/Party/nav_party"), out partyRowCount);
            partyRow.AddToClassList("nav-half");
            partyRow.AddToClassList("nav-party");
            partyRow.RegisterCallback<ClickEvent>(_ => OpenParty());
            RefreshPartyRow();
            return partyRow;
        }

        /// <summary>Opens the Party screen where the player left it.</summary>
        private void OpenParty()
        {
            // An open call is why they press the button, so they land on its page.
            if (partyCalls.Current is { } call) OpenParty(call.Boss.IsDungeon, call.Boss.Id);
            else ShowParty();
        }

        /// <summary>Opens it at the dungeons or the raids, and there at one boss.</summary>
        private void OpenParty(bool dungeons, string bossId = null)
        {
            raidView?.ShowPage(dungeons);
            ShowParty();
            if (!dungeons && bossId != null) raidView?.LookAt(bossId);
        }

        private void ShowParty()
        {
            if (raidView == null) return;
            ClearNavSelection();
            partyRow?.AddToClassList("skill-row--selected");
            raidView.Visible = true;
            // In the free part of the bottom bar: over the page they would lie on the buttons for style and role.
            itemToastStack?.AddToClassList(phoneLayout ? "item-toast-stack--party" : "item-toast-stack--bar");
            PlaceContentToasts();
        }

        private void InviteToCamp()
        {
            string anotherWay = OnlineServices.Lobby.InviteAnotherWay;
            if (anotherWay.Length > 0) ShowNotice(anotherWay); else OnlineServices.Lobby.OpenInviteDialog();
        }

        private (string style, int level) PartyClassOf(ulong id)
        {
            if (campLink != null)
                foreach (var player in campLink.Players)
                    if (player.Id == id) return (player.Style, player.ClassLevel);
            return ("melee", 0);
        }

        // Calls from the party --------------------------------------------------------------------

        private void SetupPartyCalls()
        {
            partyPopup?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            partyPopup = RaidView.Box("party-call");
            partyPopup.name = "party-call";
            var head = RaidView.Add(partyPopup, RaidView.Box("party-call__head"));
            partyPopupPicture = RaidView.Add(head, RaidView.Picture("party-call__picture"));
            var body = RaidView.Add(head, RaidView.Box("party-call__body"));
            partyPopupTitle = RaidView.Add(body, RaidView.Text("party-call__title"));
            partyPopupNote = RaidView.Add(body, RaidView.Text("party-call__note"));
            var buttons = RaidView.Add(partyPopup, RaidView.Box("party-call__buttons"));
            buttons.Add(RaidView.MakeButton("Join", JoinPartyCall, "party-call-join", "button--primary"));
            buttons.Add(RaidView.MakeButton("Not now", RefusePartyCall, "party-call-later"));
            SetDisplay(partyPopup, false);
            mainScreen?.Add(partyPopup);
        }

        private void ForgetPartyCalls()
        {
            partyCalls.Tick(null, 0);
            partyNoticeBoss = null;
            HidePartyCall();
            RefreshPartyRow();
        }

        private void JoinPartyCall()
        {
            if (boundRaids == null || partyCalls.Current is not { } call) { HidePartyCall(); return; }
            partyCalls.Join(boundRaids);
            HidePartyCall();
            OpenParty(call.Boss.IsDungeon, call.Boss.Id); // there they see who else comes, or why it did not work
            if (pad?.Active == true) pad.GoInside(PageNow());
        }

        private void RefusePartyCall()
        {
            partyCalls.Answer(partyPopupBoss);
            HidePartyCall();
        }

        private bool IsPartyCallOpen => partyPopupBoss != null;

        private void HidePartyCall()
        {
            partyPopupBoss = null;
            SetDisplay(partyPopup, false);
        }

        private void TickParty(float deltaSeconds)
        {
            partyTimer += deltaSeconds;
            if (boundRaids == null || partyTimer < PartyLookSeconds) return;
            partyCalls.Tick(boundRaids, partyTimer);
            partyTimer = 0;

            var call = partyCalls.Current;
            // On the page itself they already see who is ready, and the buttons to answer are there.
            if (call is { Kind: PartyCallKind.Ready } && raidView != null && raidView.Visible && raidView.ShowsDungeons == call.Boss.IsDungeon) partyCalls.Answer(call.Boss.Id);
            RefreshPartyRow();
            RefreshPartyCall(call);
        }

        private void RefreshPartyRow()
        {
            if (partyRow == null) return;
            var call = partyCalls.Current;
            // Without "Screen effects" the light stays on instead of going up and down.
            bool calling = call != null && partyCalls.IsNew;
            partyRow.EnableInClassList("nav-party--calling", calling && (!GameSettings.ScreenEffects || Mathf.FloorToInt(Time.unscaledTime / GlowSeconds) % 2 == 0));
            partyRowCount.text = boundRaids?.IsFighting == true ? "Fighting" : call == null ? "" : call.Kind == PartyCallKind.Invite ? "Invite" : "Ready?";
            partyRowCount.EnableInClassList("nav-tile__count--ready", partyRowCount.text.Length > 0);
        }

        private void RefreshPartyCall(PartyCall call)
        {
            if (partyPopup == null) return;
            bool wanted = call != null && partyCalls.IsNew;
            DeskParty(wanted ? call : null);
            if (!wanted) partyNoticeBoss = null;
            else if (WatchesFight && partyNoticeBoss != call.Boss.Id)
            {
                // Nothing lies over their fight: one line now, the pop-up when they look at another page.
                partyNoticeBoss = call.Boss.Id;
                ShowNotice(PlainNames(call.Title), listed: false);
            }
            if (!wanted || WatchesFight || IsShortcutBlocked()) { if (IsPartyCallOpen) HidePartyCall(); return; }

            partyPopupTitle.text = call.Title;
            partyPopupNote.text = call.Note;
            PlaceCall(partyPopup); // they may have gone to another page
            if (partyPopupBoss == call.Boss.Id) return;
            partyPopupBoss = call.Boss.Id;
            partyPopupPicture.image = RaidView.PictureOf(call.Boss);
            SetDisplay(partyPopup, true);
            partyPopup.BringToFront();
        }

        private void PlaceCall(VisualElement box)
        {
            if (partyRow?.panel == null || box?.parent == null) return;
            var place = CallPlacement.Place(partyRow.worldBound, raidView != null && raidView.Visible ? raidView.RewardsArea : default);
            var at = box.parent.WorldToLocal(place.position);
            box.style.left = at.x;
            box.style.top = at.y;
            box.style.width = place.width;
        }
    }
}
