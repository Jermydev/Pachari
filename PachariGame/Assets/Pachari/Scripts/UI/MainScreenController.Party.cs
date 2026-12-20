using Pachari.Game;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The Party button in the top bar, and the pop-up when friends call. The button is dark with fewer than two players in
    /// the camp: pressing it then only says why, in red. Which call counts is decided by <see cref="PartyCalls"/>.
    /// </summary>
    public partial class MainScreenController
    {
        private const string NeedsParty = "You need a friend for this. Invite one on the Camp page.";
        private const float PartyLookSeconds = .25f, GlowSeconds = .7f;

        private VisualElement partyRow, partyPopup;
        private Label partyRowCount, partyRefusal, partyPopupTitle, partyPopupNote;
        private Image partyPopupPicture;
        private readonly PartyCalls partyCalls = new();
        private IVisualElementScheduledItem partyRefusalHide;
        private string partyPopupBoss, partyNoticeBoss;
        private float partyTimer;
        private bool hadParty;

        /// <summary>The Party screen has something for the player: friends in the camp, a fight, or a result not yet closed.</summary>
        private bool CanOpenParty => boundRaids != null && (boundRaids.InCamp || boundRaids.IsFighting || boundRaids.Result != null);

        private VisualElement CreatePartyRow()
        {
            partyRow = CreateNavRow("P", "badge--party", "Party", Resources.Load<Texture2D>("Pachari/Party/nav_party"), out partyRowCount);
            partyRow.AddToClassList("nav-half");
            partyRow.AddToClassList("nav-party");
            partyRow.RegisterCallback<ClickEvent>(_ => OpenParty());
            RefreshPartyRow();
            return partyRow;
        }

        /// <summary>Opens the Party screen where the player left it, or says in red why it stays closed.</summary>
        private bool OpenParty()
        {
            if (!CanOpenParty) { RefuseParty(); return false; }
            // An open call is why they press the button, so they land on its page.
            if (partyCalls.Current is { } call) return OpenParty(call.Boss.IsDungeon, call.Boss.Id);
            ShowParty();
            return true;
        }

        /// <summary>Opens it at the dungeons or the raids, and there at one boss.</summary>
        private bool OpenParty(bool dungeons, string bossId = null, VisualElement button = null)
        {
            if (!CanOpenParty) { RefuseParty(button); return false; }
            raidView?.ShowPage(dungeons);
            ShowParty();
            if (!dungeons && bossId != null) raidView?.LookAt(bossId);
            return true;
        }

        private void ShowParty()
        {
            if (raidView == null) return;
            ClearNavSelection();
            partyRow?.AddToClassList("skill-row--selected");
            SetDisplay(partyRefusal, false);
            raidView.Visible = true;
            itemToastStack?.AddToClassList("item-toast-stack--party");
        }

        /// <param name="button">What was pressed; the top bar's button when left out.</param>
        private void RefuseParty(VisualElement button = null)
        {
            if (partyRefusal == null) return;
            PlaceUnderButton(partyRefusal, button ?? partyRow);
            SetDisplay(partyRefusal, true);
            partyRefusal.BringToFront();
            partyRefusalHide?.Pause();
            partyRefusalHide = partyRefusal.schedule.Execute(() => SetDisplay(partyRefusal, false)).StartingIn(3500);
        }

        private void InviteToCamp() => OnlineServices.Lobby.OpenInviteDialog();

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
            partyRefusal?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            partyPopup?.RemoveFromHierarchy();
            partyRefusal = RaidView.Text("party-refusal");
            partyRefusal.name = "party-refusal";
            partyRefusal.text = NeedsParty;
            partyRefusal.pickingMode = PickingMode.Ignore;
            SetDisplay(partyRefusal, false);
            uiRoot?.Add(partyRefusal); // over the window to choose a fight as well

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
            hadParty = false;
            HidePartyCall();
            SetDisplay(partyRefusal, false);
            RefreshPartyRow();
        }

        private void JoinPartyCall()
        {
            if (boundRaids == null || partyCalls.Current is not { } call) { HidePartyCall(); return; }
            partyCalls.Join(boundRaids);
            HidePartyCall();
            OpenParty(call.Boss.IsDungeon, call.Boss.Id); // there they see who else comes, or why it did not work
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

            // The last friend left while the screen was open: there is nothing to do here any more. A fight goes on, and a
            // result stays until it has been read.
            if (raidView != null && raidView.Visible && !CanOpenParty)
            {
                ShowCamp();
                if (hadParty) RefuseParty();
            }
            hadParty = boundRaids.InCamp;

            var call = partyCalls.Current;
            // On the page itself they already see who is ready, and the buttons to answer are there.
            if (call is { Kind: PartyCallKind.Ready } && raidView != null && raidView.Visible && raidView.ShowsDungeons == call.Boss.IsDungeon) partyCalls.Answer(call.Boss.Id);
            RefreshPartyRow();
            RefreshPartyCall(call);
        }

        private void RefreshPartyRow()
        {
            if (partyRow == null) return;
            bool open = CanOpenParty;
            var call = open ? partyCalls.Current : null;
            partyRow.EnableInClassList("nav-party--locked", !open);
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
            bool watchesFight = selected != null && IsCombatSkill(selected.Id) && currentSession?.Combat.IsActive == true;
            if (!wanted) partyNoticeBoss = null;
            else if (watchesFight && partyNoticeBoss != call.Boss.Id)
            {
                // Nothing lies over their fight: one line now, the pop-up when they look at another page.
                partyNoticeBoss = call.Boss.Id;
                ShowNotice(PlainNames(call.Title), listed: false);
            }
            if (!wanted || watchesFight || IsShortcutBlocked()) { if (IsPartyCallOpen) HidePartyCall(); return; }

            partyPopupTitle.text = call.Title;
            partyPopupNote.text = call.Note;
            if (partyPopupBoss == call.Boss.Id) return;
            partyPopupBoss = call.Boss.Id;
            partyPopupPicture.image = RaidView.PictureOf(call.Boss);
            PlaceUnderButton(partyPopup, partyRow);
            SetDisplay(partyPopup, true);
            partyPopup.BringToFront();
        }

        // Both hang under the button they belong to, so it is clear what they are about.
        private static void PlaceUnderButton(VisualElement box, VisualElement button)
        {
            if (button?.panel == null || box?.parent == null) return;
            var at = box.parent.WorldToLocal(new Vector2(button.worldBound.xMin, button.worldBound.yMax));
            box.style.left = at.x;
            box.style.top = at.y + 8f;
        }
    }
}
