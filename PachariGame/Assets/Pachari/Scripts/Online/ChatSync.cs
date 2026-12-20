using System;
using System.Collections.Generic;

namespace Pachari.Online
{
    /// <summary>
    /// Camp chat and reactions over the lobby's text messages ("chat:say|text", "chat:emote|id"). Everyone sends to the host, who
    /// checks the sender is in the camp, cleans the line, drops anything too fast, and passes it to everyone as
    /// "said|who|text" or "emoted|who|id". Guests only believe the host, so nobody can speak for someone else. A muted
    /// player's lines and reactions are hidden on this side only.
    /// </summary>
    public sealed class ChatSync : IDisposable
    {
        private const string Prefix = "chat:";

        public readonly struct Line
        {
            public readonly ulong From;
            public readonly string Name, Text;
            public Line(ulong from, string name, string text) { From = from; Name = name; Text = text; }
        }

        private ILobbyService lobby;
        private float clock;
        private readonly Dictionary<ulong, float> lastChat = new(), lastReaction = new();
        private readonly HashSet<ulong> muted = new();
        private readonly List<Line> history = new(), shown = new();
        private float lastSaid = float.NegativeInfinity;

        /// <summary>The last lines, without those of muted players.</summary>
        public IReadOnlyList<Line> History => shown;
        /// <summary>A line to show (from someone not muted).</summary>
        public event Action<Line> LineReceived;
        /// <summary>Someone reacted: who and the reaction id.</summary>
        public event Action<ulong, string> ReactionReceived;
        /// <summary>The mute list or history changed.</summary>
        public event Action Changed;
        /// <summary>A plain sentence for the player (for example "Slow down").</summary>
        public event Action<string> Notice;

        public ChatSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose() => Unbind();

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            Clear();
        }

        public void Tick(float deltaSeconds) => clock += deltaSeconds;

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;
        private ulong HostId { get { foreach (var m in lobby.Members) if (m.IsHost) return m.Id; return 0; } }
        private ulong LocalId { get { foreach (var m in lobby.Members) if (m.IsLocal) return m.Id; return 0; } }
        private bool IsMember(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return true; return false; }
        private string NameOf(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return m.Name; return "Someone"; }

        public bool CanChat => InCamp;

        public bool IsMuted(ulong id) => muted.Contains(id);

        public void SetMuted(ulong id, bool value)
        {
            if (!(value ? muted.Add(id) : muted.Remove(id))) return;
            RefreshShown();
            Changed?.Invoke();
        }

        private void RefreshShown()
        {
            shown.Clear();
            foreach (var line in history) if (!muted.Contains(line.From)) shown.Add(line);
        }

        private void OnLobbyChanged()
        {
            if (InCamp) return;
            // A mute lasts until the camp closes: leaving and coming back does not end it, also when nobody else was there meanwhile.
            Clear(lobby.State != LobbyState.InLobby);
        }

        private void Clear(bool campClosed = true)
        {
            bool had = history.Count > 0 || (campClosed && muted.Count > 0);
            history.Clear(); shown.Clear(); lastChat.Clear(); lastReaction.Clear();
            if (campClosed) muted.Clear();
            if (had) Changed?.Invoke();
        }

        /// <summary>A line of news about a campmate, such as a legendary find (FindSync), among the chat lines.</summary>
        public void AddNews(ulong about, string text) { if (InCamp) GuestReceive($"said|{about}|{text}"); }

        // ---- Sending ----

        /// <summary>Says something to the camp. False if there is no camp, nothing worth sending, or it is too soon: then the player keeps their text.</summary>
        public bool Say(string text)
        {
            string clean = CampChat.Clean(text);
            if (!InCamp || clean == null) return false;
            if (clock - lastSaid < CampChat.MinChatSeconds) { Notice?.Invoke("Slow down a little."); return false; }
            lastSaid = clock;
            Send("say|" + clean);
            return true;
        }

        public bool React(string id)
        {
            if (!InCamp || !CampChat.IsReaction(id)) return false;
            Send("emote|" + id);
            return true;
        }

        private void Send(string body)
        {
            if (lobby.IsHost) HostReceive(LocalId, body);
            else lobby.SendTo(HostId, Prefix + body);
        }

        // ---- Receiving ----

        private void OnMessage(ulong from, string text)
        {
            if (!InCamp || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal)) return;
            string body = text.Substring(Prefix.Length);
            if (lobby.IsHost) HostReceive(from, body);
            else if (from == HostId) GuestReceive(body);
        }

        private void HostReceive(ulong from, string body)
        {
            if (!IsMember(from)) return;
            int bar = body.IndexOf('|');
            if (bar <= 0) return;
            string verb = body.Substring(0, bar), arg = body.Substring(bar + 1);
            if (verb == "say")
            {
                string clean = CampChat.Clean(arg);
                if (clean == null) return;
                if (TooFast(lastChat, from, CampChat.HostMinChatSeconds)) { Warn(from); return; }
                Relay($"said|{from}|{clean}");
            }
            else if (verb == "emote")
            {
                if (!CampChat.IsReaction(arg) || TooFast(lastReaction, from, CampChat.MinReactionSeconds)) return;
                Relay($"emoted|{from}|{arg}");
            }
        }

        private bool TooFast(Dictionary<ulong, float> last, ulong who, float seconds)
        {
            if (last.TryGetValue(who, out float t) && clock - t < seconds) return true;
            last[who] = clock;
            return false;
        }

        private void Warn(ulong who)
        {
            if (who == LocalId) Notice?.Invoke("Slow down a little.");
            else lobby.SendTo(who, Prefix + "slow|");
        }

        private void Relay(string body)
        {
            foreach (var m in lobby.Members)
                if (!m.IsLocal) lobby.SendTo(m.Id, Prefix + body);
            GuestReceive(body); // the host sees it too
        }

        private void GuestReceive(string body)
        {
            var f = body.Split(new[] { '|' }, 3);
            if (f[0] == "slow") { Notice?.Invoke("Slow down a little."); return; }
            if (f.Length < 3 || !ulong.TryParse(f[1], out ulong from) || !IsMember(from) || muted.Contains(from)) return;
            if (f[0] == "said")
            {
                string clean = CampChat.Clean(f[2]);
                if (clean == null) return;
                var line = new Line(from, NameOf(from), clean);
                history.Add(line);
                while (history.Count > CampChat.HistoryLines) history.RemoveAt(0);
                RefreshShown();
                LineReceived?.Invoke(line);
                Changed?.Invoke();
            }
            else if (f[0] == "emoted" && CampChat.IsReaction(f[2])) ReactionReceived?.Invoke(from, f[2]);
        }
    }
}
