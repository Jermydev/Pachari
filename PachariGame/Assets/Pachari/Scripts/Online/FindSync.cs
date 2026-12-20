using System;
using System.Collections.Generic;

namespace Pachari.Online
{
    /// <summary>
    /// Tells the camp that somebody found a legendary piece of gear ("find:got|itemId"). As with chat, everyone tells the host,
    /// and only the host tells the others ("find:news|who|itemId"), so nobody can speak for someone else. The host takes one
    /// find every few seconds from each player.
    /// </summary>
    public sealed class FindSync : IDisposable
    {
        private const string Prefix = "find:";
        public const float SecondsBetween = 5f;

        private ILobbyService lobby;
        private readonly Dictionary<ulong, float> last = new();
        private float clock;

        /// <summary>The name of a legendary item, or null for anything else: made up ids are not passed on.</summary>
        public Func<string, string> NameOfLegendary { get; set; }
        /// <summary>Somebody in the camp found one: who, and the line to show.</summary>
        public event Action<ulong, string> Found;

        public FindSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Dispose();
            lobby = service;
            if (lobby != null) lobby.MessageReceived += OnMessage;
        }

        public void Dispose()
        {
            if (lobby != null) lobby.MessageReceived -= OnMessage;
            lobby = null;
            last.Clear();
        }

        public void Tick(float deltaSeconds) => clock += deltaSeconds;

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;

        /// <summary>This player found one. Nothing happens when they are alone.</summary>
        public void Tell(string itemId)
        {
            if (!InCamp || NameOfLegendary?.Invoke(itemId) == null) return;
            foreach (var member in lobby.Members)
                if (lobby.IsHost ? member.IsLocal : member.IsHost)
                {
                    if (lobby.IsHost) HostReceive(member.Id, itemId);
                    else lobby.SendTo(member.Id, Prefix + "got|" + itemId);
                    return;
                }
        }

        private void OnMessage(ulong from, string text)
        {
            if (!InCamp || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal)) return;
            var parts = text.Substring(Prefix.Length).Split('|');
            if (lobby.IsHost) { if (parts.Length == 2 && parts[0] == "got") HostReceive(from, parts[1]); }
            else if (parts.Length == 3 && parts[0] == "news" && IsHost(from) && ulong.TryParse(parts[1], out ulong who)) Show(who, parts[2]);
        }

        private bool IsHost(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return m.IsHost; return false; }

        private void HostReceive(ulong from, string itemId)
        {
            bool member = false;
            foreach (var m in lobby.Members) member |= m.Id == from;
            if (!member || NameOfLegendary?.Invoke(itemId) == null) return;
            if (last.TryGetValue(from, out float before) && clock - before < SecondsBetween) return;
            last[from] = clock;
            foreach (var m in lobby.Members) if (!m.IsLocal) lobby.SendTo(m.Id, $"{Prefix}news|{from}|{itemId}");
            Show(from, itemId);
        }

        private void Show(ulong who, string itemId)
        {
            if (NameOfLegendary?.Invoke(itemId) is { } name) Found?.Invoke(who, $"found a legendary: {name}!");
        }
    }
}
