using System.Collections.Generic;
using System.Linq;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The camp screen's online side: host or leave a camp lobby, invite Steam friends, and a
    /// line saying where things stand. The seats show the lobby's members while in one.
    /// Works the same with no online service (Android, Steam closed): the buttons are disabled
    /// and the line says why.
    /// </summary>
    public partial class MainScreenController
    {
        private Button campHostButton, campInviteButton;
        private Label campOnlineLabel;
        private ILobbyService boundLobby;
        private CampSync campLink;
        private bool speedBonusesDirty;

        private void SetupOnlineUi(VisualElement root)
        {
            campHostButton = root.Q<Button>("camp-host");
            campInviteButton = root.Q<Button>("camp-invite");
            campOnlineLabel = root.Q<Label>("camp-online");
            if (campOnlineLabel != null) campOnlineLabel.enableRichText = false; // it names the host
            SetupCampGoals(root);
            SetupCampTrade(root);
            SetupRaids(root);
            SetupTower(root);
            SetupGearSets(root);
            SetupFights(root);
            SetupGear(root);
            SetupLevelGoals(root);
            SetupCardMarks(root);
            SetupSkillParty(root);
            SetupPetGift(root);
            SetupActEnding(root);
            SetupShortcuts(root);
            SetupCampChat(root);
            ArrangeCamp(root);
            SetupWorkingTogether(root);
            SetupRequests(root);
            SetupTrophies(root);
            SetupFriendCards(root);
            SetupMoments(root);
            SetupTradeCall();
            if (campHostButton != null) campHostButton.clicked += OnCampHostClicked;
            if (campInviteButton != null) campInviteButton.clicked += () => OnlineServices.Lobby.OpenInviteDialog();
            OnlineServices.Registered += BindLobby;
            campLink = game != null ? game.Camp : null;
            if (campLink != null) campLink.Changed += OnCampPlayersChanged;
            BindLobby();
        }

        private void BindLobby()
        {
            if (boundLobby != null)
                boundLobby.Changed -= OnLobbyChanged;
            boundLobby = OnlineServices.Lobby;
            boundLobby.Changed += OnLobbyChanged;
            OnLobbyChanged();
        }

        private void UnbindLobby()
        {
            UnbindRequests();
            UnbindFriendCards();
            UnbindMoments();
            OnlineServices.Registered -= BindLobby;
            if (campLink != null) campLink.Changed -= OnCampPlayersChanged;
            campLink = null;
            if (boundLobby == null) return;
            boundLobby.Changed -= OnLobbyChanged;
            boundLobby = null;
        }

        private void OnLobbyChanged()
        {
            tradeDirty = true;
            chatDirty = true;
            RefreshOnlineUi();
            RefreshCamp();
        }

        private void OnCampHostClicked()
        {
            var lobby = OnlineServices.Lobby;
            if (lobby.State == LobbyState.InLobby)
            {
                game?.Trade?.BeforeLeaving();
                lobby.Leave();
            }
            else if (lobby.State == LobbyState.Idle) lobby.Host(localName);
        }

        private void RefreshOnlineUi()
        {
            RefreshTestParty();
            var lobby = OnlineServices.Lobby;
            // Alone it is only a title. It opens when a friend is there, when an invitation was taken and the camp of the friend opens, and when something went wrong.
            campHostPanel?.FoldByItself(!AnyCampmates && lobby.State != LobbyState.Joining && !lobby.IsTrouble);
            TellLobbyTrouble(lobby);
            if (campOnlineLabel != null) campOnlineLabel.text = lobby.Status;
            if (campHostButton != null)
            {
                campHostButton.text = lobby.State switch
                {
                    LobbyState.InLobby => lobby.IsHost ? "Close camp" : "Leave camp",
                    LobbyState.Creating => "Opening...",
                    LobbyState.Joining => "Joining...",
                    _ => "Host camp",
                };
                campHostButton.EnableInClassList("button--primary", lobby.State != LobbyState.InLobby); // closing the camp is not the thing to do next
                campHostButton.SetEnabled(lobby.State == LobbyState.Idle || lobby.State == LobbyState.InLobby);
                campHostButton.tooltip = lobby.State == LobbyState.Offline ? lobby.Status
                    : "Open your camp to Steam friends (up to 4 players). It closes when you leave.";
            }
            if (campInviteButton != null)
            {
                campInviteButton.text = "Invite friends";
                campInviteButton.SetEnabled(lobby.State == LobbyState.InLobby);
                campInviteButton.tooltip = lobby.State == LobbyState.InLobby
                    ? "Opens Steam's invite window"
                    : "Host a camp first, then invite Steam friends to it";
            }
        }

        private string lobbyTroubleTold;

        // The player may be on any page, or have folded the box by hand: each trouble is said once.
        private void TellLobbyTrouble(ILobbyService lobby)
        {
            string trouble = lobby.IsTrouble ? lobby.Status : null;
            if (trouble == lobbyTroubleTold || trouble != null && currentSession == null) return;
            lobbyTroubleTold = trouble;
            if (trouble != null) ShowNotice(trouble);
        }

        /// <summary>The players at the fire while in a lobby, in seat order; null when not in one.</summary>
        private List<CampMember> LobbyCampMembers()
        {
            if (campLink == null || campLink.Players.Count == 0) return null;
            var list = new List<CampMember>();
            foreach (var player in campLink.Players)
            {
                string activity = player.IsLocal ? "" : WorkText(player.SkillId, player.Level > 0 ? player.Level : player.SkillId == player.Style ? player.ClassLevel : 0);
                list.Add(player.IsLocal
                    ? LocalCampMember(player.Name, player.Seat)
                    : new CampMember(player.Name, false, player.Seat, activity, player.Style, player.ClassLevel, player.Look, player.Title, TogetherAtTheFire(player.SkillId), player.Id, player.Pet));
            }
            return list;
        }

        private string LocalCampStyle => currentSession?.CampStyle ?? "melee";

        private int LocalCampLevel(string style) => currentSession?.Skills.GetLevel(style) ?? XpTable.MinLevel;

        /// <summary>What a player does, for the sign at their seat: "Mining 42". Without a number when their level is not known.</summary>
        private string WorkText(string skillId, int level)
        {
            string skill = SkillName(skillId);
            return skill.Length == 0 || level <= 0 ? skill : $"{skill} {level}";
        }

        private string LocalWorkText()
        {
            string id = currentSession?.ActiveSkillId;
            return string.IsNullOrEmpty(id) ? "" : WorkText(id, currentSession.Skills.GetLevel(id));
        }

        private CampMember LocalCampMember(string name, int seat)
        {
            string style = LocalCampStyle;
            return new CampMember(name, true, seat, LocalWorkText(), style, LocalCampLevel(style), currentSession?.Wardrobe.Look, currentSession?.Titles.Shown, TogetherAtTheFire(campLink == null || campLink.Players.Count < 2 ? "" : currentSession?.ActiveSkillId),
                pet: currentSession?.Companions.CampText);
        }

        private string SkillName(string skillId) =>
            string.IsNullOrEmpty(skillId) || database == null ? "" : database.Get(skillId)?.DisplayName ?? "";

        /// <summary>Someone joined, left, moved seat or started another skill: redraw the fire and the tags.</summary>
        private void OnCampPlayersChanged()
        {
            RefreshCamp();
            foreach (var row in rows.Values) RefreshCampTags(row);
            RefreshCombatMates();
            RefreshWorkingTogether();
            RefreshMates(); // the host's list can move a seat, and its colour with it
        }

        private void OnCampBonusesChanged() => speedBonusesDirty = true;

        /// <summary>Action times shown on screen follow the working-together and skill surge speed bonuses.</summary>
        private void UpdateActionTimes()
        {
            if (!speedBonusesDirty) return;
            speedBonusesDirty = false;
            if (runner == null) return;
            RefreshCards();
            RefreshCraftingPanels();
            QueueForecastRefresh();
            if (hoveredSkill != null && rows.TryGetValue(hoveredSkill.Id, out var row)) UpdateSkillHoverTooltip(hoveredSkill, row.Root);
        }

        /// <summary>Shows P1 to P4, in their colours, on the skill each player is training. Hidden while alone.</summary>
        private void RefreshCampTags(SkillRow row)
        {
            if (row?.CampTags == null) return;
            FillCampTags(row.CampTags, id => id == row.Skill.Id);
            PlaceCampTags(row);
            row.Root.EnableInClassList("skill-row--camp", row.CampTags.childCount > 0);
        }

        private void FillCampTags(VisualElement tags, System.Func<string, bool> isHere)
        {
            tags.Clear();
            if (campLink != null && campLink.Players.Count >= 2)
                foreach (var player in campLink.Players)
                {
                    if (!isHere(player.SkillId)) continue;
                    var tag = new Label(CampSeats.Tag(player.Seat)) { pickingMode = PickingMode.Ignore }; // who it is stands on the skill's hover card
                    tag.AddToClassList("skill-row__camp-tag");
                    tag.style.backgroundColor = CampSeats.Color(player.Seat);
                    tags.Add(tag);
                }
            SetDisplay(tags, tags.childCount > 0);
            tags.EnableInClassList("skill-row__camp--many", tags.childCount > 1);
        }

        // One tag stands before the level. Two and more, or one beside "1 ready", lie over the end of the XP bar.
        private static void PlaceCampTags(SkillRow row) => row.CampTags?.EnableInClassList("skill-row__camp--many",
            row.CampTags.childCount > 1 || row.Name?.parent?.Q("cauldron-mark") is { } ready && ready.style.display != DisplayStyle.None);

        /// <summary>For the skill's hover card: which campmates train it and what that does for you.</summary>
        private string CampLineFor(SkillDefinition skill)
        {
            if (campLink == null || currentSession == null || skill == null) return "";
            var names = new List<string>();
            foreach (var player in campLink.Players)
                if (!player.IsLocal && player.SkillId == skill.Id) names.Add($"{CampSeats.Tag(player.Seat)} {player.Name}");
            // Alone on it: the tag on the skill is the player's own.
            if (names.Count == 0) return campLink.Players.Count >= 2 && campLink.Players.FirstOrDefault(p => p.IsLocal && p.SkillId == skill.Id) is { } me ? $"Training now: {CampSeats.Tag(me.Seat)}, that is you" : "";
            string who = string.Join(", ", names);
            if (!CampTraining.IsShared(skill.Id)) return $"Training now: {who}";
            string active = currentSession.ActiveSkillId;
            if (active == skill.Id) return $"Working with {who}: +{currentSession.Camp.XpBonusFor(skill.Id)}% XP" + (currentSession.Camp.SpeedBonusFor(skill.Id) > 0 ? $" and {CampTraining.TogetherSpeedPercent}% faster" : "");
            if (active.Length == 0 || active == "farming") return $"Training now: {who}. Start a skill to learn from them.";
            var items = currentSession.Camp.SharedItems(skill.Id);
            return items.Count == 0 ? $"Training now: {who}"
                : $"Learning from {who}: " + string.Join(", ", items.ConvertAll(i => $"+{i.xp:N0} XP every {ActionTime(i.seconds)}"));
        }

        /// <summary>A profile was opened: others in the lobby see its name.</summary>
        private void OnOnlineSessionStarted() => OnlineServices.Lobby.SetProfileName(localName);

        /// <summary>The profile was closed: the camp goes with it (design: the host's lobby closes when they get off).</summary>
        private void OnOnlineSessionEnded() => OnlineServices.Lobby.Leave();
    }
}
