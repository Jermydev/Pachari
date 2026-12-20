using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    /// <summary>
    /// Shows each player's card (see FriendCard) to the others in the camp ("card:text"). It is sent when it changed, at most
    /// every few seconds, and to everybody when somebody joins. The last card of each friend is remembered in the profile, so
    /// they can be looked at while they are away. Older games ignore it.
    /// </summary>
    public sealed class CardSync : IDisposable
    {
        public const float LookSeconds = 5f, LeastSecondsBetween = 10f, AgainSeconds = 60f;
        private const string Prefix = "card:";

        private ILobbyService lobby;
        private GameSession session;
        private SkillDatabase database;
        private readonly Dictionary<ulong, FriendCard> cards = new();
        private readonly HashSet<ulong> greeted = new();
        private string sent = "";
        private float untilLook, sinceSent = AgainSeconds;

        public Func<DateTime> NowUtc = () => DateTime.UtcNow;
        /// <summary>A card came, changed, or a friend left.</summary>
        public event Action Changed;

        public CardSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Dispose();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            Clear();
        }

        private void Clear()
        {
            sent = "";
            greeted.Clear();
            if (cards.Count == 0) return;
            foreach (var card in cards.Values) session?.Friends.Remember(card, NowUtc()); // last seen: now
            cards.Clear();
            Changed?.Invoke();
        }

        /// <summary>The open profile; null when none is open.</summary>
        public void SetSession(GameSession open, SkillDatabase db)
        {
            if (session == open) return;
            session = open;
            database = db;
            sent = "";
            untilLook = 0f;
            if (session == null) return;
            foreach (var card in cards.Values) session.Friends.Remember(card, NowUtc());
        }

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;

        /// <summary>The card of a campmate who is here now; null while it has not come (or their game is older).</summary>
        public FriendCard Of(ulong id) => cards.TryGetValue(id, out var card) ? card : null;

        /// <summary>True while a friend with this profile is in the camp.</summary>
        public bool IsHere(string profile) => cards.Values.Any(c => c.Profile == profile);

        private void OnLobbyChanged()
        {
            if (!InCamp) { Clear(); return; }
            bool changed = false;
            foreach (ulong id in cards.Keys.Where(id => lobby.Members.All(m => m.Id != id)).ToList())
            {
                session?.Friends.Remember(cards[id], NowUtc());
                changed |= cards.Remove(id);
            }
            greeted.RemoveWhere(id => lobby.Members.All(m => m.Id != id));
            foreach (var member in lobby.Members)
                if (!member.IsLocal && greeted.Add(member.Id)) { sent = ""; untilLook = Math.Min(untilLook, .5f); sinceSent = AgainSeconds; } // somebody new gets it right away
            if (changed) Changed?.Invoke();
        }

        public void Tick(float deltaSeconds)
        {
            if (sinceSent < AgainSeconds && (sinceSent += deltaSeconds) >= AgainSeconds) sent = ""; // one that came too early for somebody comes again
            if (session == null || database == null || !InCamp || (untilLook -= deltaSeconds) > 0f) return;
            untilLook = LookSeconds;
            if (sinceSent < LeastSecondsBetween) return;
            string text = FriendCard.Of(session, database).Write();
            if (text == sent) return;
            sent = text;
            sinceSent = 0f;
            lobby.SendToAll(Prefix + text);
        }

        private void OnMessage(ulong from, string text)
        {
            if (session == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || !InCamp || lobby.Members.All(m => m.Id != from || m.IsLocal)) return;
            var card = FriendCard.Read(text.Substring(Prefix.Length), database);
            // Nobody can put on the card of somebody else who is here, or of this player.
            if (card == null || card.Profile == session.ProfileId || cards.Any(c => c.Key != from && c.Value.Profile == card.Profile)) return;
            cards[from] = card;
            session.Friends.Remember(card, NowUtc());
            Changed?.Invoke();
        }
    }
}
