using System;
using System.Collections.Generic;
using Pachari.Camp;

namespace Pachari.Online
{
    /// <summary>A player in the camp: their seat (0 is P1), the skill they're training ("" when idle) and the level they teach it at.</summary>
    public readonly struct CampPlayer
    {
        public readonly ulong Id;
        public readonly int Seat;
        public readonly string Name;
        public readonly bool IsLocal;
        public readonly string SkillId;
        /// <summary>Their level in that skill; 0 while they teach nothing (idle, combat, farming, nothing finished yet).</summary>
        public readonly int Level;
        public readonly string Style;

        public CampPlayer(ulong id, int seat, string name, bool isLocal, string skillId, int level, string style = "melee")
        {
            Id = id;
            Seat = seat;
            Name = name;
            IsLocal = isLocal;
            SkillId = skillId ?? "";
            Level = level;
            Style = style;
        }
    }

    /// <summary>
    /// Keeps everyone in the camp lobby up to date on who sits where and what each is training.
    /// Two messages: "train:woodcutting:42" (the skill and their level in it)
    /// from each player to the others, and "seats:id,id,id,id"
    /// from the host, who hands out the seats so all players see the same numbers and colours.
    /// A seat stays a player's own until they leave. Both are repeated every few seconds, so a
    /// player who just joined (or missed one) catches up, and one who goes quiet stops counting.
    /// </summary>
    public sealed class CampSync : IDisposable
    {
        public const float RepeatSeconds = 10f;
        public const float QuietSeconds = 35f;
        private const string TrainPrefix = "train:";
        private const string SeatsPrefix = "seats:";

        private sealed class Heard
        {
            public string SkillId;
            public int Level;
            public float Age;
            public string Style;
        }

        private readonly Func<string, bool> isSkill;
        private readonly ulong[] seats = new ulong[CampSeats.Count];
        private readonly Dictionary<ulong, Heard> heard = new();
        private readonly HashSet<ulong> known = new();
        private readonly List<CampPlayer> players = new();
        private ILobbyService lobby;
        private string localSkill = "";
        private int localLevel;
        private string localStyle = "melee";
        private float untilRepeat = RepeatSeconds;

        /// <summary>Everyone in the camp in seat order, the local player included. Empty when not in a lobby.</summary>
        public IReadOnlyList<CampPlayer> Players => players;

        /// <summary>Raised when the players, their seats, names or skills change.</summary>
        public event Action Changed;

        /// <param name="isSkill">Says whether an id from another player is a real skill; others are ignored.</param>
        public CampSync(ILobbyService lobby, Func<string, bool> isSkill)
        {
            this.isSkill = isSkill;
            Bind(lobby);
        }

        /// <summary>Follows this lobby service instead of the one before it.</summary>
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
            Forget();
        }

        private bool InLobby => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count > 0;

        /// <summary>What the local player is training now ("" when idle) and their level in it. Tells the others when it changes.</summary>
        public void SetLocalTraining(string skillId, int level, string style = "melee")
        {
            skillId ??= "";
            if (skillId.Length == 0) level = 0;
            if (skillId == localSkill && level == localLevel && style == localStyle) return;
            localStyle = style;
            localSkill = skillId;
            localLevel = level;
            if (!InLobby) return;
            lobby.SendToAll(TrainMessage());
            Rebuild();
        }

        public void Tick(float deltaSeconds)
        {
            if (!InLobby || deltaSeconds <= 0f) return;
            bool wentQuiet = false;
            foreach (var entry in heard.Values)
            {
                entry.Age += deltaSeconds;
                if (entry.Age < QuietSeconds || entry.SkillId.Length == 0) continue;
                entry.SkillId = "";
                wentQuiet = true;
            }
            if (wentQuiet) Rebuild();

            untilRepeat -= deltaSeconds;
            if (untilRepeat <= 0f) Announce();
        }

        private string TrainMessage() =>
            TrainPrefix + localSkill + ":" + localLevel + (localStyle == "melee" ? "" : ":" + localStyle);

        private void Announce()
        {
            untilRepeat = RepeatSeconds;
            if (lobby.IsHost) lobby.SendToAll(SeatsPrefix + string.Join(",", seats));
            lobby.SendToAll(TrainMessage());
        }

        private void OnLobbyChanged()
        {
            if (!InLobby)
            {
                Forget();
                return;
            }
            // Steam raises Changed for small things too (a friend's status): only a join or a
            // leave moves seats or is worth announcing to everyone.
            bool changed = known.Count != lobby.Members.Count;
            foreach (var member in lobby.Members) changed |= !known.Contains(member.Id);
            if (changed)
            {
                known.Clear();
                foreach (var member in lobby.Members) known.Add(member.Id);
                foreach (var id in new List<ulong>(heard.Keys)) if (!known.Contains(id)) heard.Remove(id);
                FillSeats();
                Announce();
            }
            Rebuild();
        }

        /// <summary>
        /// Frees the seats of players who left, then gives new players the lowest free seat, the
        /// host first. A guest does the same until the host's list arrives and replaces it.
        /// </summary>
        private void FillSeats()
        {
            for (int i = 0; i < seats.Length; i++) if (!known.Contains(seats[i])) seats[i] = 0;
            var waiting = new List<LobbyMember>();
            foreach (var member in lobby.Members) if (Array.IndexOf(seats, member.Id) < 0) waiting.Add(member);
            waiting.Sort((a, b) => a.IsHost != b.IsHost ? b.IsHost.CompareTo(a.IsHost) : a.Id.CompareTo(b.Id));
            foreach (var member in waiting)
            {
                int free = Array.IndexOf(seats, 0ul);
                if (free < 0) break;
                seats[free] = member.Id;
            }
        }

        private void OnMessage(ulong from, string text)
        {
            if (!InLobby || text == null || !known.Contains(from)) return;
            if (text.StartsWith(TrainPrefix, StringComparison.Ordinal))
            {
                var parts = text.Substring(TrainPrefix.Length).Split(':');
                string skillId = parts[0];
                if (skillId.Length > 0 && isSkill != null && !isSkill(skillId)) return;
                // Without a sensible level they still show up, but teach nothing.
                if (parts.Length < 2 || !int.TryParse(parts[1], out int level) || level < 0) level = 0;
                string style = parts.Length == 3 && (parts[2] == "magic" || parts[2] == "ranged") ? parts[2] : "melee";
                heard[from] = new Heard { SkillId = skillId, Level = level, Style = style };
                Rebuild();
            }
            else if (text.StartsWith(SeatsPrefix, StringComparison.Ordinal) && !lobby.IsHost && IsHost(from))
                TakeSeats(text.Substring(SeatsPrefix.Length));
        }

        private bool IsHost(ulong id)
        {
            foreach (var member in lobby.Members) if (member.Id == id) return member.IsHost;
            return false;
        }

        private void TakeSeats(string list)
        {
            var parts = list.Split(',');
            if (parts.Length != seats.Length) return;
            var next = new ulong[seats.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!ulong.TryParse(parts[i], out next[i])) return;
                if (next[i] != 0 && Array.IndexOf(next, next[i]) < i) return; // the same player twice
            }
            next.CopyTo(seats, 0);
            FillSeats(); // the host may not have seen the newest player yet
            Rebuild();
        }

        private void Rebuild()
        {
            var next = new List<CampPlayer>(seats.Length);
            for (int seat = 0; seat < seats.Length; seat++)
                foreach (var member in lobby.Members)
                {
                    if (seats[seat] == 0 || member.Id != seats[seat]) continue;
                    heard.TryGetValue(member.Id, out var said);
                    string skill = member.IsLocal ? localSkill : said?.SkillId ?? "";
                    int level = member.IsLocal ? localLevel : skill.Length > 0 ? said.Level : 0;
                    next.Add(new CampPlayer(member.Id, seat, member.Name, member.IsLocal, skill, level,
                        member.IsLocal ? localStyle : said?.Style ?? "melee"));
                    break;
                }
            bool same = next.Count == players.Count;
            for (int i = 0; same && i < next.Count; i++)
                same = next[i].Id == players[i].Id && next[i].Seat == players[i].Seat && next[i].Name == players[i].Name
                    && next[i].IsLocal == players[i].IsLocal && next[i].SkillId == players[i].SkillId
                    && next[i].Level == players[i].Level && next[i].Style == players[i].Style;
            if (same) return;
            players.Clear();
            players.AddRange(next);
            Changed?.Invoke();
        }

        private void Forget()
        {
            Array.Clear(seats, 0, seats.Length);
            heard.Clear();
            known.Clear();
            untilRepeat = RepeatSeconds;
            if (players.Count == 0) return;
            players.Clear();
            Changed?.Invoke();
        }
    }
}
