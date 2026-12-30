using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>Which dungeon the host picked, who wants to come along and who can't. Part of the <see cref="RaidBoard"/>.</summary>
    [Serializable]
    public sealed class RaidDungeonLine
    {
        public string chosen = "";
        public List<string> ready = new();
        public List<RaidCannotLine> cannot = new();
    }

    /// <summary>A player who can't enter the chosen dungeon, with the reason their own game gives.</summary>
    [Serializable] public sealed class RaidCannotLine { public string player, why; }
    /// <summary>A player's answer to the dungeon the host picked, with the level of the class they would bring, for raids as well.</summary>
    [Serializable] public sealed class DungeonReadyMessage { public string dungeon, style, why; public int level; public bool ready; public RaidKit kit; }

    /// <summary>
    /// Dungeons together: 2 to 4 campmates go through one of the normal dungeons as a group, on any day and without
    /// supplies. It is a fight of the raids like any other (one at a time in a camp, the same messages, the same rules for
    /// falling and leaving); only getting ready, the waves and the pay are here.
    /// </summary>
    public sealed partial class Raids
    {
        private const float LookSeconds = .5f;
        private const int LongestReason = 160;

        private Dictionary<string, RaidBoss> dungeons;
        // The host's book.
        private readonly Dictionary<ulong, DungeonReadyMessage> dungeonReady = new();
        private readonly Dictionary<ulong, string> dungeonCannot = new();
        private string chosenDungeon;
        // This player.
        private (string id, bool ready, string style, int level, string why) toldDungeon;
        private float sinceDungeonLook;
        private int restedWaves, unheardDungeon;

        /// <summary>The player has a trade window open. Set by the lobby side; null in tests without trading.</summary>
        public Func<bool> IsTrading { get; set; }
        public bool IsReadyForDungeon { get; private set; }

        /// <summary>Every dungeon of the game, in its order.</summary>
        public IReadOnlyCollection<RaidBoss> Dungeons => DungeonBook.Values;

        private Dictionary<string, RaidBoss> DungeonBook
        {
            get
            {
                if (dungeons != null) return dungeons;
                dungeons = new Dictionary<string, RaidBoss>(StringComparer.Ordinal);
                if (database != null)
                    foreach (var dungeon in database.Dungeons)
                        if (dungeon != null && dungeon.Waves.Any(w => w?.Enemy != null)) dungeons[RaidBoss.DungeonBossId(dungeon.Id)] = new RaidBoss(dungeon);
                return dungeons;
            }
        }

        /// <summary>A raid boss, the giant or a dungeon; null for anything else.</summary>
        public RaidBoss FindBoss(string id) =>
            id == null ? null : RaidCatalog.Find(id) ?? (DungeonBook.TryGetValue(id, out var dungeon) ? dungeon : null);

        /// <summary>The dungeon the host picked; the first one until they do. Null only without any dungeon.</summary>
        public RaidBoss ChosenDungeon =>
            DungeonBook.TryGetValue(Board.dungeon.chosen ?? "", out var dungeon) ? dungeon : DungeonBook.Values.FirstOrDefault();

        private string ChosenDungeonId => chosenDungeon ??= DungeonBook.Keys.FirstOrDefault() ?? "";

        /// <summary>Why a new fight can't start while another one goes on.</summary>
        private string FightOnReason =>
            Board.fight.boss == RaidCatalog.Giant.Id ? "Players are fighting the giant. They have to stop first."
            : FindBoss(Board.fight.boss)?.IsDungeon == true ? "Players are in a dungeon together. Wait until they are done." : "A raid is going on.";

        // Getting ready ---------------------------------------------------------------------------

        /// <summary>Why this player can't come along into this dungeon now, by their own game or because somebody in the camp is too low for it; empty when they can.</summary>
        public string WhyNotDungeon(RaidBoss dungeon) => OwnWhyNotDungeon(dungeon) is { Length: > 0 } own ? own : WhyTooHigh(dungeon);

        // What the others are told about this player.
        private string OwnWhyNotDungeon(RaidBoss dungeon)
        {
            if (dungeon?.Dungeon == null) return "There is no such dungeon.";
            if (!InCamp) return "Going together needs 2 to 4 players in the camp. Alone you enter from the Combat page.";
            if (ClosedReason.Length > 0) return ClosedReason;
            if (Fighter != null) return "You are in a fight.";
            if (session.Tower.IsRunning) return InTheTower;
            if (IsTrading?.Invoke() == true) return "You have a trade open. Finish it first.";
            return session.Combat.WhyNotDungeon(dungeon.Dungeon, Style);
        }

        public bool SetReadyForDungeon(bool value)
        {
            if (value == IsReadyForDungeon) return true;
            if (value && WhyNotDungeon(ChosenDungeon).Length > 0) return false;
            IsReadyForDungeon = value;
            if (value) asked.Add(ChosenDungeon.Id);
            TellDungeon();
            Changed?.Invoke();
            return true;
        }

        private void TellDungeon()
        {
            // While the versions are being compared nobody can start anyway, so what was said before stays as it is.
            if (!InCamp || ChosenDungeon == null) return;
            if (ClosedReason.Length > 0) { toldDungeon = default; return; } // said again afterwards
            string why = OwnWhyNotDungeon(ChosenDungeon);
            // Without the reason they can't enter anyway, so nobody waits for them.
            if (why.Length > 0) IsReadyForDungeon = false;
            toldDungeon = DungeonAnswer(why);
            Tell("dungeon", new DungeonReadyMessage
            {
                dungeon = ChosenDungeon.Id, ready = IsReadyForDungeon, style = Style, level = StyleLevel, why = why,
                kit = IsReadyForDungeon ? RaidKit.Of(session) : new RaidKit()
            }, HearDungeon);
        }

        private (string, bool, string, int, string) DungeonAnswer(string why) => (ChosenDungeon.Id, IsReadyForDungeon, Style, StyleLevel, why);

        // Looks now and then whether the answer is still true: a level, a map, other gear, a trade that was opened.
        private void TickDungeon(float deltaSeconds)
        {
            if ((sinceDungeonLook += deltaSeconds) < LookSeconds) return;
            sinceDungeonLook = 0;
            if (!InCamp || ChosenDungeon == null || string.IsNullOrEmpty(Board.camp) || ClosedReason.Length > 0) return;
            string why = OwnWhyNotDungeon(ChosenDungeon);
            if (toldDungeon == DungeonAnswer(why)) return;
            bool was = IsReadyForDungeon;
            TellDungeon();
            if (was != IsReadyForDungeon) Changed?.Invoke();
        }

        /// <summary>Another camp, or a new host: nothing that was said counts any more.</summary>
        private void ForgetDungeon()
        {
            IsReadyForDungeon = false;
            toldDungeon = default;
        }

        private void HearDungeonLine(RaidDungeonLine before)
        {
            if (Board.dungeon.chosen != before.chosen) ForgetDungeon();
            // The host doesn't know: tell it again.
            bool heard = (!IsReadyForDungeon || Board.dungeon.ready.Contains(LocalKey)) && IsMyLevelKnown;
            unheardDungeon = heard ? 0 : unheardDungeon + 1;
            if (unheardDungeon < 3) return;
            unheardDungeon = 0;
            toldDungeon = default;
        }

        // The host --------------------------------------------------------------------------------

        public void ChooseDungeon(string bossId)
        {
            if (!DecidesHere || bossId == ChosenDungeonId || !DungeonBook.TryGetValue(bossId ?? "", out var dungeon)) return;
            if (InCamp && WhyTooHigh(dungeon).Length > 0) return;
            chosenDungeon = bossId;
            dungeonReady.Clear();
            dungeonCannot.Clear();
            ForgetDungeon();
            RefreshBoard();
            Changed?.Invoke();
        }

        public void HearDungeon(ulong from, DungeonReadyMessage message)
        {
            if (!IsHost || !members.ContainsKey(from) || message == null) return;
            bool isNews = HearLevel(from, message.style, message.level);
            if (message.dungeon != ChosenDungeonId) // it was said before that game heard of the choice
            {
                if (!isNews) return;
                RefreshBoard();
                Changed?.Invoke();
                return;
            }
            var dungeon = DungeonBook[ChosenDungeonId];
            string why = message.why ?? "";
            if (why.Length > LongestReason) why = why.Substring(0, LongestReason);
            // The maps and story steps are only in the player's own game; the level the host checks too.
            bool going = message.ready && why.Length == 0 && message.kit != null && LevelIn(message.kit, message.style) >= dungeon.Level;
            if (going) dungeonReady[from] = message; else dungeonReady.Remove(from);
            if (why.Length > 0) dungeonCannot[from] = why; else dungeonCannot.Remove(from);
            RefreshBoard();
            Changed?.Invoke();
        }

        private static int LevelIn(RaidKit kit, string style) => style == "ranged" ? kit.ranged : style == "magic" ? kit.magic : kit.melee;

        private void ForgetAbsentDungeoneers()
        {
            foreach (ulong id in dungeonReady.Keys.Where(id => !IsHost || !members.ContainsKey(id)).ToList()) dungeonReady.Remove(id);
            foreach (ulong id in dungeonCannot.Keys.Where(id => !IsHost || !members.ContainsKey(id)).ToList()) dungeonCannot.Remove(id);
        }

        private RaidDungeonLine DungeonLine() => new()
        {
            chosen = ChosenDungeonId, ready = dungeonReady.Keys.Select(id => id.ToString()).ToList(),
            cannot = dungeonCannot.Select(c => new RaidCannotLine { player = c.Key.ToString(), why = c.Value }).ToList()
        };

        /// <summary>Why the group can't go in yet; empty when the host can press Start.</summary>
        public string WhyNotStartDungeon()
        {
            if (!InCamp) return WhyNotDungeon(ChosenDungeon);
            if (ClosedReason.Length > 0) return ClosedReason;
            if (IsFightOn) return FightOnReason;
            if (WhyNotTogether(ChosenDungeon) is { Length: > 0 } why) return why;
            return Board.dungeon.ready.Count < RaidCatalog.MinimumPlayers ? $"At least {RaidCatalog.MinimumPlayers} players have to be ready." : "";
        }

        public bool StartDungeon()
        {
            if (!IsHost) return false;
            RefreshBoard();
            if (WhyNotStartDungeon().Length > 0) return false;
            var dungeon = DungeonBook[ChosenDungeonId];
            battle = new RaidBattle(NextFightId(), dungeon, dungeonReady.Select(r =>
                (r.Key, NameOf(r.Key), r.Value.kit.BestLevel, r.Value.style, r.Value.kit.MostDamagePerSecond(database, dungeon))), random);
            battle.UseRoles(RoleHere);
            foreach (ulong id in dungeonReady.Keys) ready.Remove(id);
            dungeonReady.Clear();
            RefreshBoard();
            TickFight(0);
            Changed?.Invoke();
            return true;
        }

        // The fight -------------------------------------------------------------------------------

        /// <summary>Seconds until the next wave of a dungeon comes; 0 while one is fought.</summary>
        public float WaveRestLeft { get; private set; }

        /// <summary>
        /// After a wave: the same wait and healing as alone after each of its enemies, so a group is no faster than one
        /// player, and there is time to change style. Returns what is left of this step for fighting.
        /// </summary>
        private float RestBetweenWaves(RaidBoss dungeon, int phase, float seconds)
        {
            phase = Math.Clamp(phase, 0, dungeon.Phases); // the number comes from the host's game
            if (restedWaves == 0 && phase == 0) WaveRestLeft = 0; // a new dungeon
            for (; restedWaves < phase; restedWaves++)
            {
                int enemies = dungeon.Wave(restedWaves).Count;
                Fighter.Heal(enemies * (CombatManager.RecoveryPercent + session.Combat.GearPerkFor(Fighter.Style, Pachari.Items.GearPerk.HealAfterWin)) / 100.0);
                WaveRestLeft = enemies * CombatManager.EnemyRespawnDelaySeconds;
            }
            float rest = Math.Min(WaveRestLeft, Math.Max(0, seconds));
            if (rest <= 0) return seconds;
            WaveRestLeft -= rest;
            Fighter.Rest(rest);
            return seconds - rest;
        }

        /// <summary>The dungeon is over: what was beaten is paid, also to players who have fallen, if they did their part.</summary>
        private void SettleDungeon(RaidFighter me, RaidFightLine fight, RaidFighterLine line)
        {
            bool won = fight.State == RaidState.Won;
            int waves = won ? me.Boss.Phases : Math.Clamp(fight.phase, 0, me.Boss.Phases - 1);
            // The host's count decides, but never more than this game saw itself.
            double damage = Math.Min(line.damage, me.Damage);
            var result = new RaidResult
            {
                Boss = me.Boss, Won = won, Reason = fight.reason, Left = me.HasLeft, Damage = damage, Group = fight.fighters.ToList()
            };
            double share = RaidRewards.Share(true, damage, me.Boss.HealthOfWaves(waves));
            result.SmallPart = waves > 0 && share < 1;
            session.Combat.RollDungeon(result, me.Boss.Dungeon, waves, share, me.DamageWith, me.PartStanding, me.MealXpWith);
            Pay(result, false);
        }
    }
}
