using System;
using System.Collections.Generic;
using Pachari.Game;

namespace Pachari.Online
{
    /// <summary>
    /// Carries the camp goals between players in the lobby. Everyone tells the host what they did
    /// today ("goals:day:120,0,33"), and the host tells everyone where the camp stands
    /// ("campgoals:day:450/600/0,..."). Sent when something changed, at most every
    /// <see cref="SendSeconds"/>, and repeated now and then for anyone who missed it.
    /// </summary>
    public sealed class CampGoalSync : IDisposable
    {
        public const float SendSeconds = 2f;
        public const float RepeatSeconds = 10f;
        private const string OwnPrefix = "goals:";
        private const string CampPrefix = "campgoals:";

        private ILobbyService lobby;
        private CampGoals goals;
        private bool unsent;
        private float sinceSent;

        public CampGoalSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose()
        {
            SetGoals(null);
            Unbind();
        }

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            goals?.SetCamp(false, null);
        }

        /// <summary>The open profile's goals; null when none is open.</summary>
        public void SetGoals(CampGoals value)
        {
            if (goals == value) return;
            if (goals != null)
            {
                goals.Changed -= OnGoalsChanged;
                goals.SetCamp(false, null);
            }
            goals = value;
            if (goals == null) return;
            goals.Changed += OnGoalsChanged;
            OnLobbyChanged();
        }

        private void OnGoalsChanged() => unsent = true;

        private void OnLobbyChanged()
        {
            if (goals == null) return;
            var campmates = new HashSet<ulong>();
            if (lobby != null && lobby.State == LobbyState.InLobby)
                foreach (var member in lobby.Members) if (!member.IsLocal) campmates.Add(member.Id);
            goals.SetCamp(lobby != null && lobby.IsHost, campmates);
        }

        public void Tick(float deltaSeconds)
        {
            if (goals == null || lobby == null || !goals.InCamp) return;
            sinceSent += deltaSeconds;
            if (sinceSent < (unsent ? SendSeconds : RepeatSeconds)) return;
            sinceSent = 0f;
            unsent = false;
            if (goals.IsHost) lobby.SendToAll(CampPrefix + goals.CampMessage());
            else
                foreach (var member in lobby.Members)
                    if (member.IsHost) lobby.SendTo(member.Id, OwnPrefix + goals.OwnMessage());
        }

        private void OnMessage(ulong from, string text)
        {
            if (goals == null || text == null) return;
            if (text.StartsWith(OwnPrefix, StringComparison.Ordinal)) goals.HearOwn(from, text.Substring(OwnPrefix.Length));
            else if (text.StartsWith(CampPrefix, StringComparison.Ordinal) && IsHost(from)) goals.HearCamp(text.Substring(CampPrefix.Length));
        }

        private bool IsHost(ulong id)
        {
            foreach (var member in lobby.Members) if (member.Id == id) return member.IsHost;
            return false;
        }
    }
}
