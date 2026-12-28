using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    public enum RaidState { Running, Won, Lost }

    /// <summary>What a player says about their part in the fight. Damage only ever adds up, so a late, lost or repeated message does no harm.</summary>
    [Serializable]
    public sealed class RaidReport
    {
        public int fight, stint, health, maximum;
        public string style = "melee";
        public double damage;
        public float pause;
        /// <summary>They stopped fighting by choice.</summary>
        public bool left;
        /// <summary>And that because they heard nothing from the host's game any more.</summary>
        public bool hostSilent;
    }

    /// <summary>
    /// The boss fight as the host runs it: the boss's health, what it is weak to, its temper, who still stands and how
    /// it ends. Players report their own damage; the host counts no more of it than their level and gear allow.
    /// </summary>
    public sealed class RaidBattle
    {
        public const float CountdownSeconds = 5f;
        /// <summary>No word from a player for this long: they are out (a crashed game stays in the lobby for a while).</summary>
        public const float SilentSeconds = 30f;
        /// <summary>The host's game froze: the fight goes on from there, so nobody counts as silent for the host's own nap.</summary>
        private const float LongestTick = 10f;
        /// <summary>Time a report may be ahead of the host's own clock.</summary>
        private const double Slack = 4;

        public sealed class Fighter
        {
            public ulong Id { get; internal set; }
            public string Name { get; internal set; }
            public string Style { get; internal set; } = "melee";
            /// <summary>Their role in the group (GroupRoles), or empty.</summary>
            public string Role { get; internal set; } = "";
            public int Level { get; internal set; }
            public int Health { get; internal set; } = 1;
            public int MaximumHealth { get; internal set; } = 1;
            /// <summary>What counted, in this fight.</summary>
            public double Damage { get; internal set; }
            /// <summary>Fallen (for good in a raid), gone, or stopped.</summary>
            public bool IsOut { get; internal set; }
            public float Pause { get; internal set; }
            internal double MostPerSecond, HeardTotal, StintStart;
            /// <summary>At the giant: no damage is allowed for before this, also after leaving and coming back.</summary>
            internal double DownUntil;
            internal int Stint;
            internal double LastHitAt = double.NegativeInfinity, LastHeardAt;
        }

        private readonly Random random;
        private readonly List<Fighter> fighters = new();
        private readonly Action<Fighter, double> giantDamage;

        public int Id { get; }
        public RaidBoss Boss { get; }
        public IReadOnlyList<Fighter> Fighters => fighters;
        public double Health { get; private set; }
        public double MaximumHealth { get; private set; }
        /// <summary>Seconds fought; below zero while the fight is about to start.</summary>
        public double Elapsed { get; private set; }
        public int Phase { get; private set; }
        public RaidTemper Temper { get; private set; }
        public RaidState State { get; private set; }
        /// <summary>Why it ended, in plain words.</summary>
        public string Reason { get; private set; } = "";
        /// <summary>The boss is getting health back because fewer than two players are hitting it.</summary>
        public bool IsRecovering { get; private set; }

        public IEnumerable<Fighter> Standing => fighters.Where(f => !f.IsOut);

        /// <summary>What the roles of the group come to, from the start of the fight to its end.</summary>
        public GroupBoost Group { get; private set; }

        /// <summary>The roles count only when they are given before the first blow; the giant has none.</summary>
        public void UseRoles(Func<ulong, string> roleOf)
        {
            if (Boss.IsGiant || Elapsed >= 0) return;
            foreach (var fighter in fighters) fighter.Role = GroupRoles.Known(roleOf(fighter.Id));
            Group = GroupRoles.Of(fighters.Select(f => f.Role));
        }

        /// <summary>At the giant, hits only count while two or more fight. A player getting back on their feet still counts.</summary>
        public bool HitsCount => !Boss.IsGiant || Standing.Count() >= RaidCatalog.MinimumPlayers;

        /// <summary>A raid: the boss has the same health for every player in the group.</summary>
        public RaidBattle(int id, RaidBoss boss, IEnumerable<(ulong id, string name, int level, string style, double mostPerSecond)> group, Random random)
        {
            Id = id; Boss = boss; this.random = random;
            Elapsed = -CountdownSeconds;
            foreach (var player in group) Join(player.id, player.name, player.level, player.style, player.mostPerSecond);
            Health = MaximumHealth = (double)boss.HealthPerPlayer * fighters.Count;
            Temper = RollTemper();
        }

        /// <summary>The weekend giant, with the wounds it already has. The giant's own book keeps who did what.</summary>
        public RaidBattle(int id, RaidBoss giant, double health, double maximumHealth, Action<Fighter, double> giantDamage)
        {
            Id = id; Boss = giant; this.giantDamage = giantDamage;
            SetGiantHealth(health, maximumHealth);
        }

        public Fighter Find(ulong id) => fighters.Find(f => f.Id == id);

        /// <summary>Adds a player. In a raid only before it starts; at the giant at any time, also after leaving.</summary>
        public Fighter Join(ulong id, string name, int level, string style, double mostPerSecond)
        {
            var fighter = Find(id);
            if (fighter == null) fighters.Add(fighter = new Fighter { Id = id });
            fighter.Name = name; fighter.Level = level; fighter.Style = Array.IndexOf(RaidFighter.Styles, style) >= 0 ? style : "melee"; fighter.MostPerSecond = mostPerSecond;
            fighter.IsOut = false; // their health stays what it was: coming back heals nothing
            fighter.Stint = 0; // the first report starts a new count
            fighter.LastHeardAt = fighter.StintStart = Elapsed;
            return fighter;
        }

        /// <summary>The player put on other gear in the fight. What was allowed before stays allowed.</summary>
        public void UseKit(ulong id, double mostPerSecond)
        {
            if (Find(id) is { } fighter) fighter.MostPerSecond = Math.Max(fighter.MostPerSecond, mostPerSecond);
        }

        /// <summary>The player left the camp or the fight. The boss keeps its health: their share just stops.</summary>
        public void Leave(ulong id)
        {
            if (Find(id) is { } fighter) fighter.IsOut = true;
        }

        public void SetGiantHealth(double health, double maximumHealth)
        {
            MaximumHealth = maximumHealth;
            Health = Math.Max(0, health);
            Phase = Boss.PhaseAt(maximumHealth > 0 ? Health / maximumHealth : 1);
        }

        public void Hear(ulong id, RaidReport report)
        {
            var fighter = Find(id);
            if (State != RaidState.Running || fighter == null || fighter.IsOut || report == null || report.fight != Id || report.stint == 0) return;
            if (double.IsNaN(report.damage) || report.damage < 0) return;
            if (fighter.Stint != report.stint)
            {
                // Only the first stay counts in a raid; at the giant each new one starts from nothing.
                if (fighter.Stint != 0 && !Boss.IsGiant) return;
                fighter.Stint = report.stint;
                if (Array.IndexOf(RaidFighter.Styles, report.style) >= 0) fighter.Style = report.style; // the class of the start: it stays to the end
                fighter.HeardTotal = 0;
                fighter.StintStart = Math.Max(Math.Max(0, Elapsed), fighter.DownUntil);
            }
            fighter.LastHeardAt = Elapsed;
            double allowed = fighter.MostPerSecond * (1 + Group.WeakSpot) * (Math.Max(0, Elapsed) - fighter.StintStart + Slack);
            double total = Math.Min(report.damage, allowed);
            if (total > fighter.HeardTotal && Elapsed >= 0)
            {
                double added = total - fighter.HeardTotal;
                fighter.HeardTotal = total;
                fighter.LastHitAt = Elapsed;
                if (HitsCount) Count(fighter, added);
            }
            fighter.MaximumHealth = Math.Clamp(report.maximum, 1, 100000);
            bool stood = fighter.Health > 0;
            fighter.Health = Math.Clamp(report.health, 0, fighter.MaximumHealth);
            fighter.Pause = Math.Clamp(report.pause, 0, RaidCatalog.GiantPauseSeconds);
            if (Boss.IsGiant && stood && fighter.Health <= 0)
            {
                // The time on the ground allows for no damage.
                fighter.DownUntil = Math.Max(0, Elapsed) + fighter.Pause;
                fighter.StintStart += fighter.Pause;
            }
            if (report.left || (fighter.Health <= 0 && !Boss.IsGiant)) fighter.IsOut = true;
            if (report.hostSilent) return; // this game has just woken up: first it looks how long it stood still (Raids.TickHost)
            CheckEnd();
        }

        private void Count(Fighter fighter, double damage)
        {
            if (Boss.IsDungeon) damage *= RaidCatalog.DungeonPush(fighters.Count, Standing.Count());
            fighter.Damage += damage;
            if (Boss.IsGiant) { giantDamage?.Invoke(fighter, damage); return; }
            Health = Math.Max(0, Health - damage);
            // A boss that gets its breath back doesn't go back a part: its weakness only moves on.
            int phase = Boss.PhaseAt(Health / MaximumHealth);
            if (phase <= Phase) return;
            Phase = phase;
            Temper = RollTemper();
        }

        private RaidTemper RollTemper() => Boss.IsDungeon ? RaidTemper.Steady : (RaidTemper)random.Next(4);

        public void Tick(float deltaSeconds)
        {
            if (State != RaidState.Running || deltaSeconds <= 0) return;
            deltaSeconds = Math.Min(deltaSeconds, LongestTick);
            Elapsed += deltaSeconds;
            foreach (var fighter in fighters)
                if (!fighter.IsOut && Elapsed - fighter.LastHeardAt > SilentSeconds) fighter.IsOut = true;
            if (!Boss.IsGiant && !Boss.IsDungeon)
            {
                int hitting = fighters.Count(f => !f.IsOut && Elapsed - f.LastHitAt <= RaidCatalog.HitMemorySeconds);
                IsRecovering = Elapsed > RaidCatalog.HitMemorySeconds && hitting < RaidCatalog.MinimumPlayers;
                if (IsRecovering) Health = Math.Min(MaximumHealth, Health + MaximumHealth * RaidCatalog.RecoverPerSecond * deltaSeconds);
            }
            CheckEnd();
        }

        private void CheckEnd()
        {
            if (State != RaidState.Running) return;
            if (Health <= 0) End(RaidState.Won, Boss.IsDungeon ? $"{Boss.Name} is cleared." : $"{Boss.Name} is beaten.");
            else if (Boss.IsGiant) return; // it waits for the next time
            else if (!Standing.Any()) End(RaidState.Lost, "Everyone has fallen.");
            else if (!Boss.IsDungeon && Elapsed >= Boss.Minutes * 60) End(RaidState.Lost, "Time is up.");
        }

        public void End(RaidState state, string reason)
        {
            if (State != RaidState.Running) return;
            State = state;
            Reason = reason;
            IsRecovering = false;
        }
    }
}
