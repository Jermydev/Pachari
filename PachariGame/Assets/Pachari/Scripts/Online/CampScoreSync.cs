using System;
using System.Collections.Generic;
using Pachari.Game;

namespace Pachari.Online
{
    /// <summary>
    /// Carries the camp scoreboard between players in the lobby: "score:..." from each guest to the host, and
    /// "scores:..." with the whole board from the host to everyone. Sent when something changed, at most every
    /// <see cref="SendSeconds"/>, and repeated now and then for anyone who missed it.
    /// </summary>
    public sealed class CampScoreSync : IDisposable
    {
        public const float SendSeconds = 5f;
        public const float RepeatSeconds = 20f;
        private const string OwnPrefix = "score:";
        private const string CampPrefix = "scores:";

        private ILobbyService lobby;
        private CampScores scores;
        private bool unsent;
        private float sinceSent;

        public CampScoreSync(ILobbyService lobby) => Bind(lobby);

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
            SetScores(null);
            Unbind();
        }

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            scores?.SetCamp(false, null);
        }

        /// <summary>The open profile's scoreboard; null when none is open.</summary>
        public void SetScores(CampScores value)
        {
            if (scores == value) return;
            if (scores != null)
            {
                scores.Changed -= OnScoresChanged;
                scores.SetCamp(false, null);
            }
            scores = value;
            if (scores == null) return;
            scores.Changed += OnScoresChanged;
            OnLobbyChanged();
        }

        private void OnScoresChanged() => unsent = true;

        private void OnLobbyChanged()
        {
            if (scores == null) return;
            if (lobby == null || lobby.State != LobbyState.InLobby)
            {
                scores.SetCamp(false, null);
                return;
            }
            var others = new Dictionary<ulong, string>();
            LobbyMember me = default;
            foreach (var member in lobby.Members)
                if (member.IsLocal) me = member; else others[member.Id] = member.Name;
            scores.SetCamp(lobby.IsHost, others, me.Id, me.Name);
        }

        public void Tick(float deltaSeconds)
        {
            if (scores == null || lobby == null || !scores.InCamp) return;
            sinceSent += deltaSeconds;
            if (sinceSent < (unsent ? SendSeconds : RepeatSeconds)) return;
            sinceSent = 0f;
            unsent = false;
            if (scores.IsHost) lobby.SendToAll(CampPrefix + scores.CampMessage());
            else if (scores.OwnMessage() is { } own)
                foreach (var member in lobby.Members)
                    if (member.IsHost) lobby.SendTo(member.Id, OwnPrefix + own);
        }

        private void OnMessage(ulong from, string text)
        {
            if (scores == null || text == null) return;
            if (text.StartsWith(OwnPrefix, StringComparison.Ordinal)) scores.HearOwn(from, text.Substring(OwnPrefix.Length));
            else if (text.StartsWith(CampPrefix, StringComparison.Ordinal) && IsHost(from)) scores.HearCamp(text.Substring(CampPrefix.Length));
        }

        private bool IsHost(ulong id)
        {
            foreach (var member in lobby.Members) if (member.Id == id) return member.IsHost;
            return false;
        }
    }
}
