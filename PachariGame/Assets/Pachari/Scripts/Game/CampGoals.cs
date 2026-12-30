using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One of the day's goals: finish this many actions in a skill, per player in the camp.</summary>
    public readonly struct CampGoal
    {
        public readonly string SkillId;
        public readonly int PerPlayer;
        private readonly string text;

        public CampGoal(string skillId, int perPlayer, string text)
        {
            SkillId = skillId;
            PerPlayer = perPlayer;
            this.text = text;
        }

        /// <summary>What each player has to do themselves to get the reward: a quarter of an even share.</summary>
        public int OwnPart => (PerPlayer + 3) / 4;
        public string Describe(int amount) => string.Format(text, amount.ToString("N0"));
    }

    /// <summary>
    /// Which goals are on which day. Worked out from the date alone (UTC), so every player gets the
    /// same ones without asking anyone: two gathering skills and one crafting skill, never the same
    /// skill two days running. Combat and farming have no part in the camp.
    /// </summary>
    public static class CampGoalCalendar
    {
        // Every action takes about 3 seconds at any level (a cast two to three times that), so a
        // level 1 helps as much as a level 99. Crafts also need their materials gathered.
        private static readonly CampGoal[] Gathering =
        {
            new("woodcutting", 300, "Chop {0} trees"),
            new("mining", 300, "Mine {0} rocks"),
            new("fishing", 120, "Reel in {0} catches"),
            new("herbalism", 300, "Pick {0} plants"),
            new("hunting", 300, "Hunt {0} animals"),
        };

        private static readonly CampGoal[] Crafting =
        {
            new("smithing", 100, "Finish {0} smithing jobs"),
            new("cooking", 100, "Cook {0} meals"),
            new("woodworking", 100, "Finish {0} woodworking jobs"),
            new("alchemy", 100, "Brew {0} potions"),
            new("leatherworking", 100, "Finish {0} leatherworking jobs"),
            new("weaving", 100, "Finish {0} weaving jobs"),
            new("runecarving", 100, "Finish {0} runecarving jobs"),
        };

        public static long DayOf(DateTime utc) => utc.ToUniversalTime().Ticks / TimeSpan.TicksPerDay;

        public static TimeSpan UntilNext(DateTime utc) =>
            TimeSpan.FromTicks(TimeSpan.TicksPerDay - utc.ToUniversalTime().Ticks % TimeSpan.TicksPerDay);

        /// <summary>What the third goal of this day asked for before Runecarving (save 36).</summary>
        internal static string CraftBefore(long day) => Crafting[(int)(day % 6)].SkillId;

        public static CampGoal[] For(long day)
        {
            int n = Gathering.Length;
            // Seven crafting skills and seven days: every week begins one skill further, or Monday would always ask for the same.
            // The same three meet again after 25 days at the earliest.
            return new[]
            {
                Gathering[(int)(day * 2 % n)],
                Gathering[(int)((day * 2 + 1) % n)],
                Crafting[(int)((day + day / 7) % Crafting.Length)],
            };
        }
    }

    /// <summary>
    /// The camp's goals for today and one player's part in them.
    ///
    /// Alone, each goal is as big as one player's own part and pays a quarter of the bonus time, just as that part is a
    /// quarter of a player's share. With at least <see cref="MinimumPlayers"/> players in the camp it is the camp's goal,
    /// and only what is done from then on counts for it: whoever had the small reward gets the rest of the big one.
    /// A goal grows with the number of players. Once the camp reaches it, everyone who did their own
    /// part gets <see cref="BonusXpPercent"/>% more XP in gathering and crafting for an hour; those who
    /// haven't can still do it later that day. Each goal pays a player once a day, in any camp.
    ///
    /// The camp is the host's, so the host adds everyone up, remembers players who left, and tells the
    /// others. Guests only say how much they did themselves.
    /// </summary>
    public sealed class CampGoals
    {
        public const int Count = 3;
        public const int MinimumPlayers = 2;
        public const int BonusXpPercent = 10;
        public const float BonusSecondsPerGoal = 3600f;
        public const float BonusSecondsAlone = BonusSecondsPerGoal / 4;
        public const float MaximumBonusSeconds = BonusSecondsPerGoal * Count;
        // More than anyone can finish in a day: bigger numbers from another player are ignored.
        private const int MostInADay = 100000;
        // A clock set back this many days or less keeps the goals it had, so they can't be done again.
        private const int ClockSlackDays = 7;

        private readonly int[] own = new int[Count];
        private readonly bool[] rewarded = new bool[Count];
        private readonly int[] alone = new int[Count]; // done with nobody else in the camp: never part of the camp's total
        private readonly bool[] rewardedAlone = new bool[Count];
        private readonly bool[] reached = new bool[Count]; // in the camp this player hosts
        private readonly Dictionary<ulong, int[]> others = new(); // what players in it did today, also those who left
        private readonly HashSet<ulong> present = new(); // the other players in the camp now
        private (int total, int target, bool reached)[] fromHost; // as a guest, once the host has said
        private CampGoal[] goals;
        private readonly List<CampGoal> owed = new(); // finished alone on a day that ended while the game was closed: paid on return

        public long Day { get; private set; }
        public IReadOnlyList<CampGoal> Goals => goals;
        public bool InCamp { get; private set; }
        /// <summary>Everyone who is connected to this camp now, the player included; 1 without a camp.</summary>
        public int PlayersHere => InCamp ? present.Count + 1 : 1;
        public bool IsHost { get; private set; }
        public float BonusSecondsLeft { get; private set; }

        /// <summary>Raised when progress, the goals or the bonus change (not for every second of it).</summary>
        public event Action Changed;
        /// <summary>Raised when the player gets a goal's reward.</summary>
        public event Action<CampGoal> Rewarded;
        /// <summary>For <see cref="Rewarded"/>: the bonus time it brought, and whether the goal had paid its small reward before.</summary>
        public (float seconds, bool again) LastReward { get; private set; }

        /// <summary>The latest time seen on the clock, so a day that has come is not started again by a clock put back.</summary>
        public ClockMark Mark { get; set; } = new();

        public CampGoals(DateTime nowUtc) => StartDay(CampGoalCalendar.DayOf(nowUtc));

        /// <summary>What the player did for this goal today.</summary>
        public int Own(int goal) => own[goal];
        public bool IsRewarded(int goal) => rewarded[goal];

        /// <summary>How much counts for a player alone: also what they did for the camp's goal before the others left.</summary>
        public int DoneAlone(int goal) => (int)Math.Min(MostInADay, (long)alone[goal] + own[goal]);
        public int TargetAlone(int goal) => goals[goal].OwnPart;
        public bool IsRewardedAlone(int goal) => rewardedAlone[goal] || rewarded[goal];
        private bool IsGuest => InCamp && !IsHost;

        /// <summary>What the whole camp did for this goal today.</summary>
        public int Total(int goal)
        {
            if (IsGuest) return fromHost != null ? Math.Max(fromHost[goal].total, own[goal]) : own[goal];
            int total = own[goal];
            foreach (var amounts in others.Values) total += amounts[goal];
            return total;
        }

        public int Target(int goal) =>
            IsGuest && fromHost != null ? fromHost[goal].target : goals[goal].PerPlayer * PlayersFor(goal);

        /// <summary>Whether the camp has reached this goal. The player may still have their own part to do.</summary>
        public bool IsReached(int goal) =>
            rewarded[goal] || (IsGuest ? fromHost != null && fromHost[goal].reached : reached[goal]);

        // Everyone here, and everyone who helped with it and left: a goal never shrinks under finished work.
        private int PlayersFor(int goal)
        {
            int players = 1 + present.Count;
            foreach (var (id, amounts) in others)
                if (amounts[goal] > 0 && !present.Contains(id)) players++;
            return Math.Max(MinimumPlayers, players);
        }

        /// <summary>The XP bonus from finished goals: gathering and crafting only.</summary>
        public int XpBonusFor(string skillId) =>
            BonusSecondsLeft > 0f && CampTraining.IsShared(skillId) ? BonusXpPercent : 0;

        /// <summary>Who else is in the camp. Alone, or outside a camp, the goals are the small ones.</summary>
        public void SetCamp(bool isHost, IReadOnlyCollection<ulong> campmates)
        {
            bool inCamp = campmates != null && campmates.Count + 1 >= MinimumPlayers;
            present.Clear();
            if (inCamp) present.UnionWith(campmates);
            if (!inCamp || isHost) fromHost = null;
            InCamp = inCamp;
            IsHost = inCamp && isHost;
            Check();
            Changed?.Invoke();
        }

        public void RecordAction(SkillAction action, int completions)
        {
            if (completions <= 0 || action?.Skill == null) return;
            for (int i = 0; i < Count; i++)
            {
                if (goals[i].SkillId != action.Skill.Id) continue;
                var mine = InCamp ? own : alone;
                mine[i] = (int)Math.Min(MostInADay, (long)mine[i] + completions);
                Check();
                Changed?.Invoke();
                return;
            }
        }

        // The bonus as it was when the save was written: the first part of the time away is counted with it, however long ago it is over.
        private float? bonusAtSave;

        /// <summary>For the time away: the bonus as it was when it began.</summary>
        internal float TakeBonusAtSave()
        {
            float seconds = bonusAtSave ?? BonusSecondsLeft;
            bonusAtSave = null;
            return seconds;
        }

        internal void SetBonusAway(double seconds) => BonusSecondsLeft = (float)Math.Max(0, seconds);

        public void Tick(float deltaSeconds, DateTime nowUtc)
        {
            bonusAtSave = null;
            PayOwed();
            long today = CampGoalCalendar.DayOf(Mark.Observe(nowUtc));
            if (today > Day || today < Day - ClockSlackDays)
            {
                StartDay(today);
                Changed?.Invoke();
            }
            PayAlone();
            if (BonusSecondsLeft <= 0f || deltaSeconds <= 0f) return;
            BonusSecondsLeft = Math.Max(0f, BonusSecondsLeft - deltaSeconds);
            if (BonusSecondsLeft <= 0f) Changed?.Invoke();
        }

        /// <summary>
        /// A midnight within time away that is played out afterwards. What was finished on the day before still gives its bonus,
        /// but on return, as <see cref="PayAlone"/> says.
        /// </summary>
        internal void NewDayAway(DateTime utc)
        {
            long day = CampGoalCalendar.DayOf(utc);
            if (day <= Day) return;
            for (int i = 0; i < Count; i++)
                if (IsEarnedAlone(i)) owed.Add(goals[i]);
            StartDay(day);
            Changed?.Invoke();
        }

        private void StartDay(long day)
        {
            Day = day;
            goals = CampGoalCalendar.For(day);
            Array.Clear(own, 0, Count);
            Array.Clear(rewarded, 0, Count);
            Array.Clear(alone, 0, Count);
            Array.Clear(rewardedAlone, 0, Count);
            Array.Clear(reached, 0, Count);
            others.Clear();
            fromHost = null;
        }

        private void Check()
        {
            if (!InCamp) return;
            for (int i = 0; i < Count; i++)
            {
                if (IsHost && !reached[i] && Total(i) >= Target(i)) reached[i] = true;
                if (rewarded[i] || own[i] < goals[i].OwnPart || !IsReached(i)) continue;
                rewarded[i] = true;
                Pay(goals[i], rewardedAlone[i] ? BonusSecondsPerGoal - BonusSecondsAlone : BonusSecondsPerGoal, rewardedAlone[i]);
            }
        }

        private bool IsEarnedAlone(int goal) => !InCamp && !IsRewardedAlone(goal) && DoneAlone(goal) >= TargetAlone(goal);

        // With the clock of the open game and not with the work: work done while the game was closed counts too, but its
        // bonus must begin when the player is back and not lie over all the hours away.
        private void PayAlone()
        {
            for (int i = 0; i < Count; i++)
            {
                if (!IsEarnedAlone(i)) continue;
                rewardedAlone[i] = true;
                Pay(goals[i], BonusSecondsAlone, false);
                Changed?.Invoke();
            }
        }

        private void PayOwed()
        {
            if (owed.Count == 0) return;
            foreach (var goal in owed) Pay(goal, BonusSecondsAlone, false);
            owed.Clear();
            Changed?.Invoke();
        }

        private void Pay(CampGoal goal, float seconds, bool again)
        {
            BonusSecondsLeft = Math.Min(MaximumBonusSeconds, BonusSecondsLeft + seconds);
            LastReward = (seconds, again);
            Rewarded?.Invoke(goal);
        }

        // Messages ----------------------------------------------------------------------------

        /// <summary>For the others: "day:120,0,33", what this player did today.</summary>
        public string OwnMessage() => Day + ":" + string.Join(",", own);

        /// <summary>From the host: "day:450/600/0,...", each goal's total, target and whether it was reached.</summary>
        public string CampMessage()
        {
            var parts = new string[Count];
            for (int i = 0; i < Count; i++) parts[i] = $"{Total(i)}/{Target(i)}/{(reached[i] ? 1 : 0)}";
            return Day + ":" + string.Join(",", parts);
        }

        /// <summary>As the host: what another player says they did. It only ever goes up within a day.</summary>
        public void HearOwn(ulong from, string message)
        {
            if (!IsHost || !present.Contains(from) || !TrySplit(message, out var parts)) return;
            var amounts = new int[Count];
            for (int i = 0; i < Count; i++)
                if (!int.TryParse(parts[i], out amounts[i]) || amounts[i] < 0 || amounts[i] > MostInADay) return;
            if (!others.TryGetValue(from, out var known)) others[from] = known = new int[Count];
            bool more = false;
            for (int i = 0; i < Count; i++)
            {
                if (amounts[i] <= known[i]) continue;
                known[i] = amounts[i];
                more = true;
            }
            if (!more) return;
            Check();
            Changed?.Invoke();
        }

        /// <summary>As a guest: where the host says the camp stands.</summary>
        public void HearCamp(string message)
        {
            if (!IsGuest || !TrySplit(message, out var parts)) return;
            var next = new (int, int, bool)[Count];
            bool same = fromHost != null;
            for (int i = 0; i < Count; i++)
            {
                var numbers = parts[i].Split('/');
                if (numbers.Length != 3 || !int.TryParse(numbers[0], out int total) || !int.TryParse(numbers[1], out int target)
                    || total < 0 || target <= 0) return;
                next[i] = (total, target, numbers[2] == "1");
                same = same && fromHost[i] == next[i];
            }
            if (same) return;
            fromHost = next;
            Check();
            Changed?.Invoke();
        }

        // Another day's numbers (a clock that is off, or midnight passing) are not for these goals.
        private bool TrySplit(string message, out string[] parts)
        {
            parts = null;
            int colon = message?.IndexOf(':') ?? -1;
            if (colon <= 0 || !long.TryParse(message.Substring(0, colon), out long day) || day != Day) return false;
            parts = message.Substring(colon + 1).Split(',');
            return parts.Length == Count;
        }

        // Save ----------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.campGoalDay = Day;
            data.campGoalBonusSeconds = Math.Min(MaximumBonusSeconds, BonusSecondsLeft + owed.Count * BonusSecondsAlone);
            data.campGoals = new List<CampGoalEntry>();
            for (int i = 0; i < Count; i++)
                data.campGoals.Add(new CampGoalEntry { done = own[i], reached = reached[i], rewarded = rewarded[i], alone = alone[i], rewardedAlone = rewardedAlone[i] });
            data.campGoalHelpers = new List<CampGoalHelperEntry>();
            foreach (var (id, amounts) in others)
                data.campGoalHelpers.Add(new CampGoalHelperEntry { playerId = id.ToString(), done = new List<int>(amounts) });
        }

        /// <summary>The bonus runs on while the game is closed, as meals do, and helps the work of that time.</summary>
        public void Restore(SaveData data, double awaySeconds)
        {
            float saved = Math.Max(0, Math.Min(MaximumBonusSeconds, data.campGoalBonusSeconds));
            bonusAtSave = saved;
            BonusSecondsLeft = (float)Math.Max(0, saved - Math.Max(0, awaySeconds));
            // A day that has passed is kept, too: the time away is played out from there, or Tick starts the new day. One saved ahead of the clock is kept by Tick's rule.
            if (data.campGoalDay <= 0 || data.campGoalDay > Day + ClockSlackDays || data.campGoals == null || data.campGoals.Count != Count) return;
            StartDay(data.campGoalDay);
            for (int i = 0; i < Count; i++)
            {
                own[i] = Math.Max(0, Math.Min(MostInADay, data.campGoals[i].done));
                reached[i] = data.campGoals[i].reached;
                rewarded[i] = data.campGoals[i].rewarded;
                alone[i] = Math.Clamp(data.campGoals[i].alone, 0, MostInADay);
                rewardedAlone[i] = data.campGoals[i].rewardedAlone;
            }
            // On the day of the update the third goal may be another one: what was done for the old one does not count for it. What was paid stays paid.
            bool other = data.version < 36 && goals[2].SkillId != CampGoalCalendar.CraftBefore(Day);
            if (other) own[2] = alone[2] = 0;
            if (data.campGoalHelpers == null) return;
            foreach (var helper in data.campGoalHelpers)
                if (ulong.TryParse(helper.playerId, out ulong id) && helper.done != null && helper.done.Count == Count)
                {
                    others[id] = helper.done.ToArray();
                    if (other) others[id][2] = 0;
                }
        }
    }
}
