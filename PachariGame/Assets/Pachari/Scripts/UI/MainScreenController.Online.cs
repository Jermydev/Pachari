using System.Collections.Generic;
using Pachari.Camp;
using Pachari.Online;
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

        private void SetupOnlineUi(VisualElement root)
        {
            campHostButton = root.Q<Button>("camp-host");
            campInviteButton = root.Q<Button>("camp-invite");
            campOnlineLabel = root.Q<Label>("camp-online");
            if (campHostButton != null) campHostButton.clicked += OnCampHostClicked;
            if (campInviteButton != null) campInviteButton.clicked += () => OnlineServices.Lobby.OpenInviteDialog();
            OnlineServices.Registered += BindLobby;
            BindLobby();
        }

        private void BindLobby()
        {
            if (boundLobby != null)
            {
                boundLobby.Changed -= OnLobbyChanged;
                boundLobby.MessageReceived -= OnLobbyMessage;
            }
            boundLobby = OnlineServices.Lobby;
            boundLobby.Changed += OnLobbyChanged;
            boundLobby.MessageReceived += OnLobbyMessage;
            OnLobbyChanged();
        }

        private void UnbindLobby()
        {
            OnlineServices.Registered -= BindLobby;
            if (boundLobby == null) return;
            boundLobby.Changed -= OnLobbyChanged;
            boundLobby.MessageReceived -= OnLobbyMessage;
            boundLobby = null;
        }

        private void OnLobbyChanged()
        {
            RefreshOnlineUi();
            RefreshCamp();
        }

        private void OnLobbyMessage(ulong from, string text) => Debug.Log($"Camp message from {from}: {text}");

        private void OnCampHostClicked()
        {
            var lobby = OnlineServices.Lobby;
            if (lobby.State == LobbyState.InLobby) lobby.Leave();
            else if (lobby.State == LobbyState.Idle) lobby.Host(localName);
        }

        private void RefreshOnlineUi()
        {
            var lobby = OnlineServices.Lobby;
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

        /// <summary>The players at the fire while in a lobby, host first; null when not in one.</summary>
        private List<CampMember> LobbyCampMembers()
        {
            var lobby = OnlineServices.Lobby;
            if (lobby.State != LobbyState.InLobby || lobby.Members.Count == 0) return null;
            var list = new List<CampMember>();
            foreach (var member in lobby.Members) list.Add(new CampMember(member.Name, member.IsLocal));
            return list;
        }

        /// <summary>A profile was opened: others in the lobby see its name.</summary>
        private void OnOnlineSessionStarted() => OnlineServices.Lobby.SetProfileName(localName);

        /// <summary>The profile was closed: the camp goes with it (design: the host's lobby closes when they get off).</summary>
        private void OnOnlineSessionEnded() => OnlineServices.Lobby.Leave();
    }
}
