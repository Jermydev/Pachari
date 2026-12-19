using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One player's line on the camp scoreboard.</summary>
    public sealed class CampScoreLine
    {
        public ulong Id;
        public string Name = "";
        /// <summary>Their week in this camp, by group (see <see cref="CampScores.Groups"/>).</summary>
        public int[] Done = new int[CampScores.GroupCount];
        public bool IsLocal, IsHere;
        public long Sum => Done.Sum(n => (long)n);
        public bool HasDone => Done.Any(n => n > 0);
    }

    /// <summary>
    /// The camp's scoreboard for this week: how much everyone who was in this camp since Monday gathered, crafted,
    /// farmed and fought there. It is only for fun and gives nothing, so farming and fighting may be on it.
    ///
    /// The same rules as the camp goals: only what is done with at least two players in the camp counts; everyone tells
    /// the host their own numbers, which only ever go up within a week; the host adds the board up and tells the others.
    ///
    /// A camp is known by its host's profile, so what a player did in another camp stays there. When the host leaves and
    /// another player carries the camp on, they take over the board they last heard, with the players who left. Every
    /// Monday (UTC, the same moment for everybody) a new board starts.
    /// </summary>
    public sealed class CampScores
    {
        public const int GroupCount = 4;
        public const int Gathering = 0, Crafting = 1, Farming = 2, Fighting = 3;
        public static readonly string[] Groups = { "Gathering", "Crafting", "Farming", "Fighting" };
        /// <summary>For the first in each group.</summary>
        public static readonly string[] Titles = { "Pathfinder", "Master Maker", "Green Thumb", "Camp Guardian" };

        // More than anyone can do in a week: bigger numbers from another player are ignored.
        private const int MostInAWeek = 1000000;
        /// <summary>The most players on one board. The ones who left and did least make room.</summary>
        public const int MostLines = 12;
        public const int LongestName = 24;
        private const int MostCamps = 8, LongestCampId = 40, LongestMessage = 3000;
        private const int DaysInWeek = 7;

        private readonly Func<string> ownCampId;
        private readonly Dictionary<string, int[]> ownByCamp = new(StringComparer.Ordinal);
        private readonly Dictionary<ulong, CampScoreLine> hosted = new(); // the others on the board of the camp this player hosts
        private Dictionary<ulong, CampScoreLine> takenOver; // the same for a camp carried on after its host left
        private readonly Dictionary<ulong, string> present = new(); // the other players here now
        private List<CampScoreLine> fromHost;
        private string camp = ""; // "" until the host has said which camp this is
        private ulong localId;
        private string localName = "You";

        /// <summary>The day number of this week's Monday.</summary>
        public int Week { get; private set; }
        public bool InCamp { get; private set; }
        public bool IsHost { get; private set; }
        private bool inLobby;
        private bool IsGuest => inLobby && !IsHost;

        public event Action Changed;

        /// <param name="ownCampId">The name of the camp this player hosts (their profile's id).</param>
        public CampScores(DateTime nowUtc, Func<string> ownCampId)
        {
            this.ownCampId = ownCampId;
            Week = WeekOf(nowUtc);
        }

        public static int WeekOf(DateTime utc) => TowerCatalog.WeekOf(utc.ToUniversalTime());
        public static TimeSpan UntilNext(DateTime utc) => TowerCatalog.UntilNextWeek(utc.ToUniversalTime());

        private Dictionary<ulong, CampScoreLine> Board => takenOver ?? hosted;

        private int[] Own
        {
            get
            {
                string key = inLobby ? camp : ownCampId();
                if (!ownByCamp.TryGetValue(key, out var done)) ownByCamp[key] = done = new int[GroupCount];
                return done;
            }
        }

        // Who is here ----------------------------------------------------------------------------

        /// <param name="others">The other players in the lobby with their names; null when not in one.</param>
        public void SetCamp(bool isHost, IReadOnlyDictionary<ulong, string> others, ulong ownId = 0, string ownName = null)
        {
            bool wasGuest = IsGuest;
            inLobby = others != null;
            present.Clear();
            if (inLobby) foreach (var pair in others) present[pair.Key] = CleanName(pair.Value);
            localId = ownId;
            localName = CleanName(ownName);
            IsHost = inLobby && isHost;
            InCamp = inLobby && present.Count + 1 >= CampGoals.MinimumPlayers;

            if (!inLobby)
            {
                camp = "";
                fromHost = null;
                takenOver = null;
                ownByCamp.Remove("");
            }
            else if (IsHost && (camp == "" || wasGuest))
            {
                if (wasGuest && camp != "" && camp != ownCampId())
                {
                    // The host left and this player carries the camp on, with the board as it last was.
                    takenOver = new Dictionary<ulong, CampScoreLine>();
                    foreach (var line in fromHost ?? new List<CampScoreLine>()) if (line.Id != localId) takenOver[line.Id] = line;
                }
                else NameCamp(ownCampId());
                fromHost = null;
            }
            foreach (var (id, name) in present) if (Board.TryGetValue(id, out var line)) line.Name = name;
            Changed?.Invoke();
        }

        // What was done before the camp's name was known belongs to it too.
        private void NameCamp(string id)
        {
            if (camp == id) return;
            ownByCamp.Remove("", out var early);
            camp = id;
            if (early == null) return;
            var own = Own;
            for (int i = 0; i < GroupCount; i++) own[i] = Math.Min(MostInAWeek, own[i] + early[i]);
            if (ownByCamp.Count > MostCamps)
                ownByCamp.Remove(ownByCamp.Where(x => x.Key != id && x.Key != ownCampId()).OrderBy(x => x.Value.Sum(n => (long)n)).First().Key);
        }

        /// <summary>The name as the board shows it: cleaned like a line of chat, and short.</summary>
        public static string CleanName(string name)
        {
            string clean = CampChat.Clean(name);
            if (clean == null) return "Someone";
            if (clean.Length <= LongestName) return clean;
            int length = char.IsHighSurrogate(clean[LongestName - 1]) ? LongestName - 1 : LongestName;
            return clean.Substring(0, length).TrimEnd();
        }

        // Counting --------------------------------------------------------------------------------

        public static int GroupOf(SkillDefinition skill) =>
            skill == null ? -1 : skill.Id == "farming" ? Farming
                : skill.Group == SkillGroup.Gathering ? Gathering : skill.Group == SkillGroup.Crafting ? Crafting : Fighting;

        /// <summary>The player finished this many actions, harvests or fights. Alone, or outside a camp, nothing counts.</summary>
        public void Record(int group, long count = 1)
        {
            if (!InCamp || count <= 0 || group < 0 || group >= GroupCount) return;
            var own = Own;
            own[group] = (int)Math.Min(MostInAWeek, own[group] + count);
            Changed?.Invoke();
        }

        public void Tick(DateTime nowUtc)
        {
            int week = WeekOf(nowUtc);
            // A clock set back by up to a week keeps the board it had.
            if (week == Week || (week < Week && week >= Week - DaysInWeek)) return;
            Week = week;
            ownByCamp.Clear();
            hosted.Clear();
            takenOver?.Clear();
            fromHost = null;
            Changed?.Invoke();
        }

        // The board --------------------------------------------------------------------------------

        /// <summary>Everyone who did something in this camp this week or is here now, the busiest first.</summary>
        public List<CampScoreLine> Lines()
        {
            var lines = new List<CampScoreLine> { new() { Id = localId, Name = localName, Done = (int[])Own.Clone(), IsLocal = true, IsHere = true } };
            foreach (var line in IsGuest ? fromHost ?? Enumerable.Empty<CampScoreLine>() : Board.Values)
            {
                if (line.Id == localId && inLobby)
                {
                    // The host may know more, from an older save of this player, or less, from before the last message.
                    for (int i = 0; i < GroupCount; i++) lines[0].Done[i] = Math.Max(lines[0].Done[i], line.Done[i]);
                    continue;
                }
                bool here = present.ContainsKey(line.Id);
                if (here || line.HasDone)
                    lines.Add(new CampScoreLine { Id = line.Id, Name = here ? present[line.Id] : line.Name, Done = (int[])line.Done.Clone(), IsHere = here });
            }
            foreach (var (id, name) in present)
                if (!lines.Any(l => l.Id == id && !l.IsLocal)) lines.Add(new CampScoreLine { Id = id, Name = name, IsHere = true });
            return lines.OrderByDescending(l => l.Sum).ThenBy(l => l.Id).ToList();
        }

        /// <summary>Whether this line is first in a group (nobody is while nothing was done; equal players share it).</summary>
        public static bool IsFirst(IEnumerable<CampScoreLine> lines, CampScoreLine line, int group) =>
            line.Done[group] > 0 && lines.All(l => l.Done[group] <= line.Done[group]);

        // Messages ----------------------------------------------------------------------------------

        /// <summary>For the host: "week|camp|12,0,3,40". Null until the host has said which camp this is.</summary>
        public string OwnMessage() => camp == "" ? null : $"{Week}|{camp}|{string.Join(",", Own)}";

        /// <summary>From the host, a line for the camp and one for each player: "week|camp" and "id|12,0,3,40|name".</summary>
        public string CampMessage()
        {
            var text = new StringBuilder().Append(Week).Append('|').Append(camp);
            foreach (var line in Lines().OrderByDescending(l => l.IsHere).ThenByDescending(l => l.Sum).Take(MostLines))
                text.Append('\n').Append(line.Id).Append('|').Append(string.Join(",", line.Done)).Append('|').Append(line.Name);
            return text.ToString();
        }

        /// <summary>As the host: what another player says they did here. It only ever goes up within a week.</summary>
        public void HearOwn(ulong from, string message)
        {
            if (!IsHost || message == null || message.Length > LongestMessage || !present.TryGetValue(from, out string name)) return;
            var parts = message.Split('|');
            if (parts.Length != 3 || parts[0] != Week.ToString() || parts[1] != camp || !TryNumbers(parts[2], out var done)) return;
            if (!Board.TryGetValue(from, out var line))
            {
                // Everybody here always has a place: at most three of them, so an old line of someone who left can go.
                if (Board.Count >= MostLines - 1)
                {
                    var least = Board.Values.Where(l => !present.ContainsKey(l.Id)).OrderBy(l => l.Sum).FirstOrDefault();
                    if (least == null) return;
                    Board.Remove(least.Id);
                }
                Board[from] = line = new CampScoreLine { Id = from, Name = name };
            }
            bool more = false;
            for (int i = 0; i < GroupCount; i++)
            {
                if (done[i] <= line.Done[i]) continue;
                line.Done[i] = done[i];
                more = true;
            }
            if (more) Changed?.Invoke();
        }

        /// <summary>As a guest: the board as the host has it.</summary>
        public void HearCamp(string message)
        {
            if (!IsGuest || message == null || message.Length > LongestMessage) return;
            var rows = message.Split('\n');
            var head = rows[0].Split('|');
            if (rows.Length > MostLines + 1 || head.Length != 2 || head[0] != Week.ToString() || !IsCampId(head[1])) return;
            var next = new List<CampScoreLine>();
            for (int i = 1; i < rows.Length; i++)
            {
                var parts = rows[i].Split('|');
                if (parts.Length != 3 || !ulong.TryParse(parts[0], out ulong id) || next.Any(l => l.Id == id) || !TryNumbers(parts[1], out var done)) return;
                next.Add(new CampScoreLine { Id = id, Name = CleanName(parts[2]), Done = done });
            }
            NameCamp(head[1]);
            fromHost = next;
            Heard?.Invoke();
        }

        /// <summary>The host's board came in: something to show, but nothing new to tell.</summary>
        public event Action Heard;

        private static bool IsCampId(string id)
        {
            if (id.Length == 0 || id.Length > LongestCampId) return false;
            foreach (char c in id) if (!(c < 128 && char.IsLetterOrDigit(c))) return false;
            return true;
        }

        private static bool TryNumbers(string text, out int[] done)
        {
            done = new int[GroupCount];
            var parts = text.Split(',');
            if (parts.Length != GroupCount) return false;
            for (int i = 0; i < GroupCount; i++)
                if (!int.TryParse(parts[i], out done[i]) || done[i] < 0 || done[i] > MostInAWeek) return false;
            return true;
        }

        // Save ----------------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.campScoreWeek = Week;
            data.campScoreOwn = new List<CampScoreEntry>();
            foreach (var (id, done) in ownByCamp)
                if (id != "" && done.Any(n => n > 0)) data.campScoreOwn.Add(new CampScoreEntry { id = id, done = new List<int>(done) });
            data.campScoreHelpers = new List<CampScoreEntry>();
            foreach (var line in hosted.Values)
                if (line.HasDone) data.campScoreHelpers.Add(new CampScoreEntry { id = line.Id.ToString(), name = line.Name, done = new List<int>(line.Done) });
        }

        public void Restore(SaveData data)
        {
            // An older week starts over; one saved a little ahead of the clock is kept by Tick's rule.
            if (data.campScoreWeek < Week || data.campScoreWeek > Week + DaysInWeek) return;
            Week = data.campScoreWeek;
            foreach (var entry in (data.campScoreOwn ?? new List<CampScoreEntry>()).Take(MostCamps + 1))
                if (entry.id != null && IsCampId(entry.id) && TrySaved(entry, out var done)) ownByCamp[entry.id] = done;
            foreach (var entry in (data.campScoreHelpers ?? new List<CampScoreEntry>()).Take(MostLines - 1))
                if (ulong.TryParse(entry.id, out ulong id) && TrySaved(entry, out var done))
                    hosted[id] = new CampScoreLine { Id = id, Name = CleanName(entry.name), Done = done };
        }

        private static bool TrySaved(CampScoreEntry entry, out int[] done)
        {
            done = entry.done?.Select(n => Math.Clamp(n, 0, MostInAWeek)).ToArray();
            return done != null && done.Length == GroupCount;
        }
    }
}
