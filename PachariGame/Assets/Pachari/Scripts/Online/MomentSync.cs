using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    /// <summary>A friend's big moment: who, what kind ("level", "pet", "boss", "dungeon", "raid", "legendary"), its id, and the words.</summary>
    public readonly struct FriendMoment
    {
        public readonly ulong Who;
        public readonly string Name, Kind, Id, Text;
        public FriendMoment(ulong who, string name, string kind, string id, string text) { Who = who; Name = name; Kind = kind; Id = id; Text = text; }
    }

    /// <summary>
    /// Tells the camp about big moments ("moment:1|kind|id"): level 50 and 99 in a skill, a new companion, a boss or dungeon
    /// beaten for the first time and a raid won. Legendary finds have their own message (FindSync) and only join the line here.
    /// Each game looks at its own player, so what happened while the game was closed is never news. The others check every id
    /// and write the words themselves. At most one is shown every few seconds, never one about the player, and everybody who
    /// won the same raid counts once.
    /// </summary>
    public sealed class MomentSync : IDisposable
    {
        public const float SecondsBetween = 6f, LookSeconds = 1f, RaidSeconds = 90f, RaidWait = 2f;
        public const int MostWaiting = 5, MostInAMinute = 6;
        private const string Prefix = "moment:", Edition = "1";

        private ILobbyService lobby;
        private GameSession session;
        private SkillDatabase database;
        private readonly Dictionary<string, int> levels = new();
        private readonly HashSet<string> beaten = new(), pets = new();
        private readonly List<(FriendMoment moment, float ready)> waiting = new();
        private readonly Dictionary<ulong, List<float>> heard = new();
        private readonly Dictionary<string, float> raidsSeen = new();
        private float clock, untilLook, lastShown = float.NegativeInfinity;

        public Func<ulong, bool> IsMuted;
        /// <summary>Show this one now.</summary>
        public event Action<FriendMoment> Show;
        /// <summary>The same for the camp chat: who and the line after their name.</summary>
        public event Action<ulong, string> News;

        public MomentSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby != null) lobby.MessageReceived += OnMessage;
        }

        private void Unbind()
        {
            if (lobby != null) lobby.MessageReceived -= OnMessage;
            lobby = null;
            waiting.Clear();
            heard.Clear();
            raidsSeen.Clear();
        }

        public void Dispose()
        {
            SetSession(null, null);
            Unbind();
        }

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;

        /// <summary>The open profile; null when none is open. What it has reached by now is not news.</summary>
        public void SetSession(GameSession open, SkillDatabase db)
        {
            if (session == open) return;
            if (session != null) session.Raids.Won -= OnRaidWon;
            session = open;
            database = db;
            levels.Clear();
            beaten.Clear();
            pets.Clear();
            waiting.Clear();
            if (session == null) return;
            session.Raids.Won += OnRaidWon;
            foreach (var _ in Fresh()) { } // only to remember it
        }

        // ---- The player's own moments ----

        private void OnRaidWon(RaidBoss boss)
        {
            raidsSeen[boss.Id] = clock; // the others won the same one: that is no news for this player
            waiting.RemoveAll(w => w.moment.Kind == "raid" && w.moment.Id == boss.Id); // also when their word was quicker
            Tell("raid", boss.Id);
        }

        private void Tell(string kind, string id)
        {
            if (InCamp) lobby.SendToAll($"{Prefix}{Edition}|{kind}|{id}");
        }

        // What is new since the last look.
        private IEnumerable<(string kind, string id)> Fresh()
        {
            foreach (var skill in database.Skills)
            {
                if (skill == null) continue;
                int level = session.Skills.GetLevel(skill.Id);
                int before = levels.TryGetValue(skill.Id, out int known) ? known : level;
                levels[skill.Id] = Math.Max(before, level); // a level lost by falling and won back is no second moment
                if (before < 99 && level >= 99) yield return ("level", skill.Id + ".99");
                else if (before < 50 && level >= 50) yield return ("level", skill.Id + ".50");
            }
            foreach (string id in session.Companions.FoundIds)
                if (pets.Add(id)) yield return ("pet", id);
            var inDungeon = new HashSet<string>();
            foreach (var dungeon in database.Dungeons)
                if (dungeon != null && session.Combat.DefeatedCount(dungeon.Id) > 0 && beaten.Add("dungeon " + dungeon.Id))
                {
                    foreach (var wave in dungeon.Waves) if (wave.Enemy != null) inDungeon.Add(wave.Enemy.Id);
                    yield return ("dungeon", dungeon.Id);
                }
            foreach (var enemy in Bosses(database))
                if (session.Combat.DefeatedCount(enemy.Id) > 0 && beaten.Add(enemy.Id) && !inDungeon.Contains(enemy.Id)) yield return ("boss", enemy.Id);
        }

        private static SkillDatabase bossesOf;
        private static List<CombatEnemyDefinition> bosses;
        private static List<CombatEnemyDefinition> Bosses(SkillDatabase database)
        {
            if (bossesOf == database && bosses != null) return bosses;
            bossesOf = database;
            return bosses = database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy))
                .Where(e => e != null && e.IsBoss).GroupBy(e => e.Id).Select(g => g.First()).ToList();
        }

        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            if (session == null || database == null) return;
            if ((untilLook -= deltaSeconds) <= 0f)
            {
                untilLook = LookSeconds;
                foreach (var (kind, id) in Fresh().ToList()) Tell(kind, id);
            }
            if (waiting.Count == 0 || clock - lastShown < SecondsBetween) return;
            int next = waiting.FindIndex(w => w.ready <= clock);
            if (next < 0) return;
            var moment = waiting[next].moment;
            waiting.RemoveAt(next);
            lastShown = clock;
            Show?.Invoke(moment);
        }

        // ---- The friends' moments ----

        private void OnMessage(ulong from, string text)
        {
            if (session == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || !InCamp) return;
            var f = text.Substring(Prefix.Length).Split('|');
            if (f.Length != 3 || f[0] != Edition || f[1] == "legendary" || Words(f[1], f[2]) is not { } words) return;
            string name = null;
            foreach (var m in lobby.Members) if (m.Id == from && !m.IsLocal) name = m.Name;
            if (name == null) return;
            // A few from each player in a minute. Nobody can fill the screen or the chat with them.
            if (!heard.TryGetValue(from, out var times)) heard[from] = times = new List<float>();
            times.RemoveAll(t => clock - t > 60f);
            if (times.Count >= MostInAMinute) return;
            times.Add(clock);
            if (f[1] == "raid")
            {
                if (raidsSeen.TryGetValue(f[2], out float seen) && clock - seen < RaidSeconds) return;
                raidsSeen[f[2]] = clock;
            }
            News?.Invoke(from, words);
            Wait(new FriendMoment(from, name, f[1], f[2], $"{name} {words}"), f[1] == "raid" ? RaidWait : 0f);
        }

        /// <summary>A legendary find, which FindSync has told and checked already.</summary>
        public void HearLegendary(ulong who, string words)
        {
            if (session == null || !InCamp) return;
            foreach (var m in lobby.Members) if (m.Id == who && !m.IsLocal) Wait(new FriendMoment(who, m.Name, "legendary", "", $"{m.Name} {words}"), 0f);
        }

        private void Wait(FriendMoment moment, float seconds)
        {
            if (IsMuted?.Invoke(moment.Who) == true || waiting.Count >= MostWaiting) return;
            waiting.Add((moment, clock + seconds));
        }

        /// <summary>The words after the name, or null for anything that is no moment of this game.</summary>
        private string Words(string kind, string id)
        {
            switch (kind)
            {
                case "level":
                    int dot = id.LastIndexOf('.');
                    string level = dot > 0 ? id.Substring(dot + 1) : "";
                    if (level is not ("50" or "99") || database.Get(id.Substring(0, dot)) is not { } skill) return null;
                    return level == "99" ? $"reached level 99 {CombatManager.InSkill(skill)}, the highest there is!" : $"reached level 50 {CombatManager.InSkill(skill)}!";
                case "pet": return CompanionCatalog.Find(id) is { } pet ? $"found a companion: {pet.Name} the {pet.Kind}!" : null;
                case "boss": return Bosses(database).Find(e => e.Id == id) is { } enemy ? $"beat {ItemCatalog.InText(enemy.DisplayName)} for the first time!" : null;
                case "dungeon": return database.Dungeons.FirstOrDefault(d => d != null && d.Id == id) is { } dungeon ? $"cleared {ItemCatalog.DungeonInText(dungeon.DisplayName)} for the first time!" : null;
                case "raid": return session.Raids.FindBoss(id) is { IsDungeon: false } boss ? $"won a raid against {ItemCatalog.InText(boss.Name)}!" : null;
                default: return null;
            }
        }
    }
}
