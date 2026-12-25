using System;
using System.Collections.Generic;
using Pachari.Camp;
using Pachari.Skills;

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
        /// <summary>The skill level of the displayed combat class.</summary>
        public readonly int ClassLevel;
        /// <summary>Their outfit and dye (see Wardrobe.Look); "" for none.</summary>
        public readonly string Look;
        /// <summary>Their title and badges as ids (see TitleCatalog.Read); "" for none.</summary>
        public readonly string Title;
        /// <summary>The companion that sits beside them (see Companions.CampText); "" for none.</summary>
        public readonly string Pet;

        public CampPlayer(ulong id, int seat, string name, bool isLocal, string skillId, int level,
            string style = "melee", int classLevel = XpTable.MinLevel, string look = "", string title = "", string pet = "")
        {
            Pet = pet ?? "";
            Title = title ?? "";
            Look = look ?? "";
            Id = id;
            Seat = seat;
            Name = name;
            IsLocal = isLocal;
            SkillId = skillId ?? "";
            Level = level;
            Style = style;
            ClassLevel = classLevel;
        }
    }

    /// <summary>
    /// Keeps everyone in the camp lobby up to date on who sits where and what each is training.
    /// Players announce their training with "train:woodcutting:42" and their avatar with "appearance:magic:35".
    /// What they wear goes out as "look:straw_hat:moss"; it changes nothing but the picture.
    /// The title and badges they show go out as "title:" with ids from the game's own list (TitleCatalog).
    /// The companion beside them goes out as "pet:" with its skill and how far it has grown ("pet:mining:2"). An older game does not know this message and shows none.
    /// The host also tells which trophies stand at the camp: "trophies:" with ids from the game's own list (TrophyCatalog).
    /// The host assigns seats through "seats:id,id,id,id" so everyone sees the same numbers and colours.
    /// Announcements repeat periodically for new arrivals and players who missed a message.
    /// A player's teaching expires if their training messages go quiet.
    /// </summary>
    public sealed class CampSync : IDisposable
    {
        public const float RepeatSeconds = 10f;
        public const float QuietSeconds = 35f;
        private const string TrainPrefix = "train:";
        private const string AppearancePrefix = "appearance:";
        private const string LookPrefix = "look:";
        private const int LongestLook = 60;
        private const string TitlePrefix = "title:";
        private const string PetPrefix = "pet:";
        private const string TrophiesPrefix = "trophies:";
        private const string SeatsPrefix = "seats:";

        private sealed class Heard
        {
            public string SkillId = "";
            public int Level;
            public float Age;
            public string TrainingStyle = "melee";
            public string ClassStyle;
            public int ClassLevel = XpTable.MinLevel;
            public string Look = "", Title = "", Trophies = "", Pet = "";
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
        private int localClassLevel = XpTable.MinLevel;
        private string localLook = "", localTitle = "";
        private bool titleUsed; // once a title was shown, "none" is repeated too, for whoever missed it
        private string localPet = "";
        private bool petUsed;
        private string localTrophies = "";
        private bool trophiesUsed;
        private float untilRepeat = RepeatSeconds;

        /// <summary>Everyone in the camp in seat order, the local player included. Empty when not in a lobby.</summary>
        public IReadOnlyList<CampPlayer> Players => players;

        /// <summary>The trophies the host put up at this camp, as ids (see TrophyCatalog.Read); "" for none.</summary>
        public string HostTrophies { get; private set; } = "";

        /// <summary>Raised when the players, their seats, names, skills or appearance change, or the trophies of the camp.</summary>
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

        /// <summary>Announces changes to the local player's training and displayed combat class.</summary>
        public void SetLocalTraining(string skillId, int level, string style = "melee", int classLevel = XpTable.MinLevel)
        {
            skillId ??= "";
            if (skillId.Length == 0) level = 0;
            if (!IsClassStyle(style)) style = "melee";
            classLevel = Math.Clamp(classLevel, XpTable.MinLevel, XpTable.MaxLevel);
            bool trainingChanged = skillId != localSkill || level != localLevel || style != localStyle;
            bool appearanceChanged = style != localStyle || classLevel != localClassLevel;
            if (!trainingChanged && !appearanceChanged) return;
            localStyle = style;
            localClassLevel = classLevel;
            localSkill = skillId;
            localLevel = level;
            if (!InLobby) return;
            if (trainingChanged) lobby.SendToAll(TrainMessage());
            if (appearanceChanged) lobby.SendToAll(AppearanceMessage());
            Rebuild();
        }

        /// <summary>Announces what the local player wears.</summary>
        public void SetLocalLook(string look)
        {
            look ??= "";
            if (look == localLook) return;
            localLook = look;
            if (!InLobby) return;
            lobby.SendToAll(LookPrefix + localLook);
            Rebuild();
        }

        /// <summary>Announces the title and badges the local player shows.</summary>
        public void SetLocalTitle(string title)
        {
            title ??= "";
            if (title == localTitle) return;
            localTitle = title;
            titleUsed = true;
            if (!InLobby) return;
            lobby.SendToAll(TitlePrefix + localTitle);
            Rebuild();
        }

        /// <summary>Announces the companion that sits beside the local player.</summary>
        public void SetLocalPet(string pet)
        {
            pet ??= "";
            if (pet == localPet) return;
            localPet = pet;
            petUsed = true;
            if (!InLobby) return;
            lobby.SendToAll(PetPrefix + localPet);
            Rebuild();
        }

        /// <summary>The trophies the local player has put up. The others see them while this is their camp.</summary>
        public void SetLocalTrophies(string trophies)
        {
            trophies ??= "";
            if (trophies == localTrophies) return;
            localTrophies = trophies;
            trophiesUsed = true;
            if (!InLobby) return;
            if (lobby.IsHost) lobby.SendToAll(TrophiesPrefix + localTrophies);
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

        private string AppearanceMessage() => AppearancePrefix + localStyle + ":" + localClassLevel;

        private void Announce()
        {
            untilRepeat = RepeatSeconds;
            if (lobby.IsHost) lobby.SendToAll(SeatsPrefix + string.Join(",", seats));
            lobby.SendToAll(TrainMessage());
            lobby.SendToAll(AppearanceMessage());
            if (titleUsed) lobby.SendToAll(TitlePrefix + localTitle);
            if (petUsed) lobby.SendToAll(PetPrefix + localPet);
            if (trophiesUsed && lobby.IsHost) lobby.SendToAll(TrophiesPrefix + localTrophies);
            lobby.SendToAll(LookPrefix + localLook);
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
                var entry = HeardFrom(from);
                entry.SkillId = skillId;
                entry.Level = level;
                entry.Age = 0f;
                entry.TrainingStyle = parts.Length == 3 && IsClassStyle(parts[2]) ? parts[2] : "melee";
                Rebuild();
            }
            else if (text.StartsWith(AppearancePrefix, StringComparison.Ordinal))
            {
                var parts = text.Substring(AppearancePrefix.Length).Split(':');
                if (parts.Length != 2 || !IsClassStyle(parts[0]) || !int.TryParse(parts[1], out int level) ||
                    level < XpTable.MinLevel || level > XpTable.MaxLevel) return;
                var entry = HeardFrom(from);
                entry.ClassStyle = parts[0];
                entry.ClassLevel = level;
                Rebuild();
            }
            else if (text.StartsWith(LookPrefix, StringComparison.Ordinal))
            {
                if (text.Length > LookPrefix.Length + LongestLook) return;
                HeardFrom(from).Look = text.Substring(LookPrefix.Length);
                Rebuild();
            }
            else if (text.StartsWith(TitlePrefix, StringComparison.Ordinal))
            {
                if (text.Length > TitlePrefix.Length + Pachari.Game.TitleCatalog.LongestText) return;
                HeardFrom(from).Title = text.Substring(TitlePrefix.Length);
                Rebuild();
            }
            else if (text.StartsWith(PetPrefix, StringComparison.Ordinal))
            {
                if (text.Length > PetPrefix.Length + Pachari.Game.Companions.LongestCampText) return;
                HeardFrom(from).Pet = text.Substring(PetPrefix.Length);
                Rebuild();
            }
            else if (text.StartsWith(TrophiesPrefix, StringComparison.Ordinal))
            {
                if (text.Length > TrophiesPrefix.Length + Pachari.Game.TrophyCatalog.LongestText) return;
                HeardFrom(from).Trophies = text.Substring(TrophiesPrefix.Length);
                Rebuild();
            }
            else if (text.StartsWith(SeatsPrefix, StringComparison.Ordinal) && !lobby.IsHost && IsHost(from))
                TakeSeats(text.Substring(SeatsPrefix.Length));
        }

        private Heard HeardFrom(ulong id)
        {
            if (!heard.TryGetValue(id, out var entry)) heard[id] = entry = new Heard();
            return entry;
        }

        private static bool IsClassStyle(string style) => style == "melee" || style == "ranged" || style == "magic";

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
                    string style = member.IsLocal ? localStyle : said?.ClassStyle ?? said?.TrainingStyle ?? "melee";
                    int classLevel = member.IsLocal ? localClassLevel : said?.ClassLevel ?? XpTable.MinLevel;
                    next.Add(new CampPlayer(member.Id, seat, member.Name, member.IsLocal, skill, level, style, classLevel,
                        member.IsLocal ? localLook : said?.Look, member.IsLocal ? localTitle : said?.Title, member.IsLocal ? localPet : said?.Pet));
                    break;
                }
            bool same = next.Count == players.Count;
            for (int i = 0; same && i < next.Count; i++)
                same = next[i].Id == players[i].Id && next[i].Seat == players[i].Seat && next[i].Name == players[i].Name
                    && next[i].IsLocal == players[i].IsLocal && next[i].SkillId == players[i].SkillId
                    && next[i].Level == players[i].Level && next[i].Style == players[i].Style
                    && next[i].ClassLevel == players[i].ClassLevel && next[i].Look == players[i].Look && next[i].Title == players[i].Title && next[i].Pet == players[i].Pet;
            string trophies = TrophiesOfHost();
            if (same && trophies == HostTrophies) return;
            HostTrophies = trophies;
            players.Clear();
            players.AddRange(next);
            Changed?.Invoke();
        }

        private string TrophiesOfHost()
        {
            if (lobby.IsHost) return localTrophies;
            foreach (var member in lobby.Members)
                if (member.IsHost) return heard.TryGetValue(member.Id, out var said) ? said.Trophies : "";
            return "";
        }

        private void Forget()
        {
            Array.Clear(seats, 0, seats.Length);
            heard.Clear();
            known.Clear();
            untilRepeat = RepeatSeconds;
            HostTrophies = "";
            if (players.Count == 0) return;
            players.Clear();
            Changed?.Invoke();
        }
    }
}
