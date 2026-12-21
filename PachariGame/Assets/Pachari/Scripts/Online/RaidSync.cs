using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Online
{
    /// <summary>
    /// Carries the raids between the players in the lobby, as "raid.board:{...}" and the like. The host sends its board
    /// when something changed, at most every <see cref="FightSeconds"/>, and now and then for anyone who missed it. A
    /// guest in a fight reports their damage as often. Guests only listen to the host.
    /// </summary>
    public sealed class RaidSync : IDisposable
    {
        public const float FightSeconds = 1f;
        public const float RepeatSeconds = 5f;
        private const string Prefix = "raid.";

        private ILobbyService lobby;
        private Raids raids;
        private bool unsent, wasDown;
        private float sinceSent, sinceReport;

        public RaidSync(ILobbyService lobby) => Bind(lobby);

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
            SetRaids(null);
            Unbind();
        }

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            raids?.SetCamp(false, 0, 0, null);
        }

        /// <summary>The open profile's raids; null when none is open.</summary>
        public void SetRaids(Raids value)
        {
            if (raids == value) return;
            if (raids != null)
            {
                raids.Changed -= OnRaidsChanged;
                raids.FightOver -= SendBoard;
                raids.SetCamp(false, 0, 0, null);
                raids.Send = null;
            }
            raids = value;
            if (raids == null) return;
            raids.Send = SendTo;
            raids.Changed += OnRaidsChanged;
            raids.FightOver += SendBoard;
            OnLobbyChanged();
        }

        private void OnRaidsChanged() => unsent = true;

        private void SendTo(ulong id, string kind, object message)
        {
            if (lobby == null || lobby.State != LobbyState.InLobby) return;
            string text = Prefix + kind + ":" + JsonUtility.ToJson(message);
            if (id == 0) lobby.SendToAll(text); else lobby.SendTo(id, text);
        }

        private void OnLobbyChanged()
        {
            if (raids == null) return;
            var everyone = new List<(ulong, string)>();
            ulong local = 0;
            if (lobby != null && lobby.State == LobbyState.InLobby)
                foreach (var member in lobby.Members)
                {
                    everyone.Add((member.Id, member.Name));
                    if (member.IsLocal) local = member.Id;
                }
            raids.SetCamp(lobby != null && lobby.IsHost, local, everyone.Count > 0 ? HostId : 0, everyone);
        }

        public void Tick(float deltaSeconds)
        {
            if (raids == null || lobby == null || !raids.InCamp) return;
            if (raids.IsHost)
            {
                sinceSent += deltaSeconds;
                if (sinceSent >= (unsent || raids.IsFightOn ? FightSeconds : RepeatSeconds)) SendBoard();
                return;
            }
            var report = raids.Report();
            if (report == null) { sinceReport = FightSeconds; wasDown = false; return; }
            sinceReport += deltaSeconds;
            bool fell = report.health <= 0 && !wasDown; // at once: the host counts who still stands
            wasDown = report.health <= 0;
            if (sinceReport < FightSeconds && !fell) return;
            sinceReport = 0;
            SendTo(HostId, "hit", report);
        }

        /// <summary>As the host: everyone gets the board now. Also the moment a fight ends, because the host may be gone a frame later.</summary>
        private void SendBoard()
        {
            if (!raids.IsHost) return;
            sinceSent = 0;
            unsent = false;
            foreach (ulong id in raids.Members.Keys)
                if (id.ToString() != raids.LocalKey) SendTo(id, "board", raids.Board.For(id.ToString()));
        }

        private ulong HostId
        {
            get
            {
                foreach (var member in lobby.Members) if (member.IsHost) return member.Id;
                return 0;
            }
        }

        private void OnMessage(ulong from, string text)
        {
            if (raids == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal)) return;
            int colon = text.IndexOf(':');
            if (colon < 0) return;
            string kind = text.Substring(Prefix.Length, colon - Prefix.Length), json = text.Substring(colon + 1);
            bool fromHost = from == HostId;
            try
            {
                switch (kind)
                {
                    case "board": if (fromHost) raids.HearBoard(JsonUtility.FromJson<RaidBoard>(json)); break;
                    case "gave": if (fromHost) raids.HearGave(JsonUtility.FromJson<RaidGiftMessage>(json)); break;
                    case "ready": raids.HearReady(from, JsonUtility.FromJson<RaidReadyMessage>(json)); break;
                    case "gear": raids.HearGear(from, JsonUtility.FromJson<RaidReadyMessage>(json)); break;
                    case "giant": raids.HearGiant(from, JsonUtility.FromJson<RaidReadyMessage>(json)); break;
                    case "hit": raids.HearReport(from, JsonUtility.FromJson<RaidReport>(json)); break;
                    case "give": raids.HearGift(from, JsonUtility.FromJson<RaidGiftMessage>(json)); break;
                    case "dungeon": raids.HearDungeon(from, JsonUtility.FromJson<DungeonReadyMessage>(json)); break;
                    case "role": raids.HearRole(from, JsonUtility.FromJson<RaidRoleMessage>(json)); break;
                    case "paid": raids.HearPaid(from, JsonUtility.FromJson<RaidPaidMessage>(json)); break;
                }
            }
            catch (ArgumentException) { } // not a message this version understands
        }
    }
}
