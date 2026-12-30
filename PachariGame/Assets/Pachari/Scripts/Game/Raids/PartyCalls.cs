using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    public enum PartyCallKind
    {
        /// <summary>Friends are getting ready for a raid or a dungeon and wait for this player's answer.</summary>
        Ready,
        /// <summary>Friends are fighting the weekend giant, which anyone can join at any time.</summary>
        Invite
    }

    /// <summary>Something the party wants from this player now.</summary>
    public sealed class PartyCall
    {
        public PartyCallKind Kind { get; internal set; }
        public RaidBoss Boss { get; internal set; }
        /// <summary>The players who call, in plain names.</summary>
        public IReadOnlyList<string> Callers { get; internal set; }

        public string Title
        {
            get
            {
                string who = Callers.Count == 1 ? Callers[0] : string.Join(", ", Callers.Take(Callers.Count - 1)) + " and " + Callers[^1];
                string are = Callers.Count == 1 ? "is" : "are";
                return Kind == PartyCallKind.Invite ? $"{who} {are} fighting {ItemCatalog.InText(Boss.Name)}" : $"{who} {are} ready for {ItemCatalog.InText(Boss.Name)}";
            }
        }

        public string Note => Boss.IsGiant ? "Weekend giant. You can join at any time."
            : $"{(Boss.IsDungeon ? "Group dungeon" : "Weekend raid")}, level {Boss.MinimumLevel}. Are you coming?";
    }

    /// <summary>
    /// Watches the raids for calls from the party: which one counts now, and whether it still has to pop up. Each call
    /// pops up once. Nothing extra goes over the lobby: what the board says about who is ready and who fights is enough.
    /// </summary>
    public sealed class PartyCalls
    {
        /// <summary>A friend who takes "ready" back and gives it again soon is still asking the same thing.</summary>
        public const float QuietSeconds = 60f;

        private readonly Dictionary<string, float> quiet = new(); // per boss: the seconds until it may pop up again
        private string answered;

        public PartyCall Current { get; private set; }
        /// <summary>The call has not been answered yet, so it may pop up.</summary>
        public bool IsNew => Current != null && answered != Current.Boss.Id;

        public void Tick(Raids raids, float deltaSeconds)
        {
            foreach (string id in quiet.Keys.ToList())
                if ((quiet[id] -= deltaSeconds) <= 0) quiet.Remove(id);
            // A player who is in the fight, or was and stepped out, knows about it.
            if (raids?.Fighter != null) Answer(raids.Fighter.Boss.Id);
            Current = raids == null ? null : Find(raids);
            if (Current == null) answered = null;
            // From here on it stays answered for as long as the call goes on.
            else if (quiet.ContainsKey(Current.Boss.Id)) answered = Current.Boss.Id;
        }

        /// <summary>The player has seen this call: it does not pop up again.</summary>
        public void Answer(string bossId)
        {
            if (bossId == null) return;
            answered = bossId;
            quiet[bossId] = QuietSeconds;
        }

        /// <summary>The player comes along. False when that is not possible any more; the Party screen then says why.</summary>
        public bool Join(Raids raids)
        {
            if (Current is not { } call) return false;
            Answer(call.Boss.Id);
            return call.Kind == PartyCallKind.Invite ? raids.JoinGiant()
                : call.Boss.IsDungeon ? raids.SetReadyForDungeon(true) : raids.SetReady(true);
        }

        private static PartyCall Find(Raids raids)
        {
            if (!raids.InCamp || raids.Fighter != null) return null;
            var board = raids.Board;
            if (raids.IsFightOn)
            {
                // A raid or a dungeon that has begun takes nobody in. The giant does.
                if (board.fight.boss != RaidCatalog.Giant.Id || raids.WhyNotGiant().Length > 0) return null;
                return Make(PartyCallKind.Invite, RaidCatalog.Giant, board.fight.fighters.Where(f => !f.gone).Select(f => f.player));
            }
            // Who said yes to one of them has answered, also for the other.
            if (raids.IsReady || raids.IsReadyForDungeon) return null;
            PartyCall call = null;
            if (raids.WhyNotReady(raids.Chosen).Length == 0) call = Make(PartyCallKind.Ready, raids.Chosen, board.ready);
            if (call == null && raids.WhyNotDungeon(raids.ChosenDungeon).Length == 0) call = Make(PartyCallKind.Ready, raids.ChosenDungeon, board.dungeon.ready);
            return call;

            PartyCall Make(PartyCallKind kind, RaidBoss boss, IEnumerable<string> players)
            {
                var ids = new HashSet<string>(players);
                var names = raids.Members.Where(m => m.Key.ToString() != raids.LocalKey && ids.Contains(m.Key.ToString())).Select(m => m.Value).ToList();
                return names.Count == 0 ? null : new PartyCall { Kind = kind, Boss = boss, Callers = names };
            }
        }
    }
}
