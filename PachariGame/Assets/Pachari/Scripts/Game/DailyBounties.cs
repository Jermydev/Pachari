using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum BountyKind { Fight, Gather, Craft }

    /// <summary>One small job of the day. Its numbers are fixed when the day starts, so levelling up mid-day changes nothing.</summary>
    public sealed class Bounty
    {
        public BountyKind Kind;
        /// <summary>The skill to work in; empty for a fight.</summary>
        public string SkillId = "";
        public int Goal, Progress;
        /// <summary>Only enemies, or recipes and finds, of this level or higher count.</summary>
        public int MinLevel = 1;
        public long Gold;
        public string RewardItemId = "";
        public int RewardItemCount;
        public bool Claimed;

        public bool Done => Progress >= Goal;
    }

    /// <summary>What the three jobs of a day are, worked out from the date and the player's levels alone.</summary>
    public static class BountyCalendar
    {
        public const int MinutesLow = 20, MinutesHigh = 40;

        private static readonly string[] Gathering = { "woodcutting", "mining", "fishing", "herbalism", "hunting" };
        private static readonly string[] Crafting = { "smithing", "cooking", "woodworking", "alchemy", "leatherworking", "weaving", "runecarving" };

        /// <summary>The day number of a local date. Bounties change at the player's own midnight.</summary>
        public static long DayOf(DateTime local) => local.Date.Ticks / TimeSpan.TicksPerDay;

        public static TimeSpan UntilNext(DateTime local) => local.Date.AddDays(1) - local;

        public static string GatherSkill(long day) => Gathering[(int)(((day * 3 + 1) % Gathering.Length + Gathering.Length) % Gathering.Length)];
        // Seven skills and seven days: every week begins one skill further, or each day of the week would always ask for the same.
        public static string CraftSkill(long day) => Crafting[(int)((((day + day / 7) * 5 + 2) % Crafting.Length + Crafting.Length) % Crafting.Length)];

        /// <summary>How long a job should take for each of the three jobs of a day: 20 to 40 minutes, in steps of 5.</summary>
        public static int Minutes(long day, int slot) => MinutesLow + (int)(((day * 7 + slot * 3) % 5 + 5) % 5) * 5;

        /// <summary>
        /// Defeats an hour of fighting gives at a level, with matching gear (measured with the playtest tool:
        /// about 340 at level 10 down to 175 from level 40 on, as foes take longer to bring down).
        /// </summary>
        public static int KillsPerHour(int combatLevel) => Math.Max(175, 345 - combatLevel * 4);

        /// <summary>Gold for a job of half an hour at a level: up to a third of what fighting or gathering pays in that time.</summary>
        public static long GoldFor(int level, int minutes) => (long)((2.5 * level * level + 40) * minutes / 30.0);

        /// <summary>
        /// The skill of the day among those the player has really trained: it starts at the day's turn in the rotation
        /// and takes the next one whose level is at least half of the best in its group, so nobody gets a job in a
        /// skill they have hardly touched (which paid a fraction of the gold for the same time).
        /// </summary>
        public static string PickSkill(string first, string[] group, Func<string, int> level)
        {
            int best = group.Max(level);
            int start = Array.IndexOf(group, first);
            for (int i = 0; i < group.Length; i++)
            {
                string skill = group[(start + i) % group.Length];
                if (level(skill) * 2 >= best) return skill;
            }
            return first;
        }

        public static string[] GatheringSkills => Gathering;
        public static string[] CraftingSkills => Crafting;

        /// <summary>The place or recipe that shows a player where a job's level counts, or empty when none is known.</summary>
        public static string Example(Bounty bounty, SkillDatabase database)
        {
            if (database == null || bounty == null) return "";
            if (bounty.Kind == BountyKind.Fight)
            {
                CombatAreaDefinition best = null;
                int bestLevel = int.MaxValue;
                foreach (var area in database.CombatAreas)
                    foreach (var enemy in area.Enemies)
                        if (enemy != null && enemy.Level >= bounty.MinLevel && enemy.Level < bestLevel) { best = area; bestLevel = enemy.Level; }
                return best == null ? "" : $"for example in {best.DisplayName}";
            }
            var action = database.Get(bounty.SkillId)?.Actions.Where(a => a != null && !a.IsOneOff && a.RequiredLevel >= bounty.MinLevel)
                .OrderBy(a => a.RequiredLevel).FirstOrDefault();
            return action == null ? "" : $"for example {action.DisplayName}";
        }

        /// <summary>The line under a job: what counts, with an example the player can go to.</summary>
        public static string Rule(Bounty bounty, SkillDatabase database)
        {
            string example = Example(bounty, database);
            string tail = example.Length == 0 ? "." : ", " + example + ".";
            if (bounty.MinLevel <= 1) return bounty.Kind == BountyKind.Fight ? $"Every enemy counts{tail}" : $"All {bounty.SkillId} work counts{tail}";
            return bounty.Kind == BountyKind.Fight ? $"Only enemies of level {bounty.MinLevel} or more count{tail}"
                : $"Only {bounty.SkillId} work of level {bounty.MinLevel} or more counts{tail}";
        }

        public static string Describe(Bounty bounty)
        {
            string goal = bounty.Goal.ToString("N0");
            return bounty.Kind == BountyKind.Fight ? $"Defeat {goal} enemies"
                : TextFor(bounty.SkillId, goal);
        }

        private static string TextFor(string skillId, string goal) => skillId switch
        {
            "woodcutting" => $"Chop {goal} trees",
            "mining" => $"Mine {goal} rocks",
            "fishing" => $"Reel in {goal} catches",
            "herbalism" => $"Pick {goal} plants",
            "hunting" => $"Hunt {goal} animals",
            "cooking" => $"Cook {goal} meals",
            "alchemy" => $"Brew {goal} potions",
            _ => $"Finish {goal} {skillId} jobs",
        };
    }

    /// <summary>
    /// The three small jobs of the day: one fight, one gathering and one crafting, each about 20 to 40 minutes of
    /// work. Rewards are gold and materials that rise with the player's level, and a bonus for all three.
    /// There is no penalty for a missed day and no streak: the next day simply has new jobs. Progress counts
    /// while the game is closed, as every action does.
    /// </summary>
    public sealed class DailyBounties
    {
        public const int Count = 3;
        /// <summary>The bonus for all three, as a share of the three jobs' gold.</summary>
        public const int BonusPercent = 50;
        // A clock set back this many days or less keeps the jobs it had, so they can't be done again.
        private const int ClockSlackDays = 7;

        private readonly PlayerSkills skills;
        private readonly SkillDatabase database;
        private readonly Inventory inventory;
        private readonly Action<long> awardGold;
        private readonly Action<string, long> keepUntilThereIsRoom;
        private readonly Bounty[] today = new Bounty[Count];
        private Dictionary<string, int> enemyLevels;
        // The jobs already paid on each recent day (a bit per job), so a day the clock brings back pays nothing twice.
        private readonly SortedDictionary<long, int> paidByDay = new();
        private const int RememberedDays = 16;
        private readonly ItemEffort effort;

        /// <summary>The latest time seen on the clock: a clock put back holds the day, and a day shown again keeps what was paid.</summary>
        public ClockMark Mark { get; set; } = new();
        public long Day { get; private set; } = long.MinValue;
        public IReadOnlyList<Bounty> Today => today;
        public string LastMessage { get; private set; } = "";
        public bool AllClaimed => today.All(b => b != null && b.Claimed);
        public bool HasJobs => today[0] != null;
        public long BonusGold => today.Sum(b => b?.Gold ?? 0) * BonusPercent / 100;
        /// <summary>Jobs that are finished and wait to be claimed.</summary>
        public int ReadyCount => today.Count(b => b != null && b.Done && !b.Claimed);

        public event Action Changed;
        /// <summary>A job reached its goal.</summary>
        public event Action<Bounty> Finished;
        /// <summary>A job's reward was taken (the bonus counts as one more, with a null job).</summary>
        public event Action<Bounty> Claimed;

        /// <param name="keepUntilThereIsRoom">Takes a reward item that does not fit in the bank when a new day pays it, and delivers it later.</param>
        public DailyBounties(PlayerSkills skills, SkillDatabase database, Inventory inventory, Action<long> awardGold, Action<string, long> keepUntilThereIsRoom = null)
        {
            this.skills = skills; this.database = database; this.inventory = inventory; this.awardGold = awardGold;
            effort = new ItemEffort(database);
            this.keepUntilThereIsRoom = keepUntilThereIsRoom;
        }

        /// <summary>Moves to a new day when the date has changed. Call it now and then.</summary>
        public void Tick(DateTime local) => GoTo(BountyCalendar.DayOf(Mark.ObserveLocal(local)));

        /// <summary>
        /// A midnight within time away that is played out afterwards. The mark is not asked: it has seen the present already, and
        /// would skip every day in between.
        /// </summary>
        internal void NewDayAway(DateTime local) => GoTo(BountyCalendar.DayOf(local));

        private void GoTo(long day)
        {
            if (HasJobs && day <= Day && day >= Day - ClockSlackDays) return;
            PayFinishedJobs();
            StartDay(day);
            Changed?.Invoke();
        }

        /// <summary>
        /// When the day changes, jobs that were finished but not claimed are paid, so finishing at 23:50 and
        /// opening the game at 00:10 loses nothing. A reward item that does not fit in the bank now waits until it does.
        /// </summary>
        private void PayFinishedJobs()
        {
            if (!HasJobs || ReadyCount == 0) return;
            LastPaidItemsWait = false;
            long goldBefore = TotalPaid;
            int paid = 0;
            for (int i = 0; i < Count; i++)
                if (today[i].Done && !today[i].Claimed && TryClaim(i, true)) paid++;
            if (paid == 0) return;
            LastPaidJobs += paid;
            LastPaidGold += TotalPaid - goldBefore;
            AutoPaid?.Invoke(paid, TotalPaid - goldBefore);
        }

        private long TotalPaid;
        /// <summary>What was paid by day changes since the game opened, for the welcome back window.</summary>
        public int LastPaidJobs { get; private set; }
        public long LastPaidGold { get; private set; }
        /// <summary>Some item of the last payment did not fit in the bank and waits for a free slot.</summary>
        public bool LastPaidItemsWait { get; private set; }
        /// <summary>Finished jobs were paid on a new day: how many and the gold.</summary>
        public event Action<int, long> AutoPaid;

        private int LevelFor(BountyKind kind, string skillId) =>
            kind == BountyKind.Fight ? CombatManager.CombatLevelFor(skills) : skills.GetLevel(skillId);

        private void StartDay(long day)
        {
            Day = day;
            today[0] = Make(BountyKind.Fight, "", BountyCalendar.Minutes(day, 0));
            today[1] = Make(BountyKind.Gather, BountyCalendar.PickSkill(BountyCalendar.GatherSkill(day), BountyCalendar.GatheringSkills, skills.GetLevel), BountyCalendar.Minutes(day, 1));
            today[2] = Make(BountyKind.Craft, BountyCalendar.PickSkill(BountyCalendar.CraftSkill(day), BountyCalendar.CraftingSkills, skills.GetLevel), BountyCalendar.Minutes(day, 2));
            if (paidByDay.TryGetValue(day, out int paid))
                for (int i = 0; i < Count; i++)
                    if ((paid & (1 << i)) != 0) { today[i].Claimed = true; today[i].Progress = today[i].Goal; }
        }

        private Bounty Make(BountyKind kind, string skillId, int minutes)
        {
            int level = LevelFor(kind, skillId);
            var bounty = new Bounty { Kind = kind, SkillId = skillId, MinLevel = Math.Max(1, level * 6 / 10), Gold = BountyCalendar.GoldFor(level, minutes) };
            // Between two waters or two kinds of trees no work of that level may be open yet. Then the best there is counts.
            if (kind != BountyKind.Fight && UsableActions(skillId, bounty.MinLevel, level).Count == 0)
                bounty.MinLevel = UsableActions(skillId, 1, level).Select(a => a.RequiredLevel).DefaultIfEmpty(1).Max();
            if (kind == BountyKind.Fight)
                bounty.Goal = RoundToFive(BountyCalendar.KillsPerHour(level) * minutes / 60.0);
            else
            {
                // Every action takes about the same time, so the goal is the number that fills the minutes.
                // A crafting job counts the time at the bench plus the time to gather what each one uses up.
                bounty.Goal = RoundToFive(minutes * 60.0 / (kind == BountyKind.Craft
                    ? AverageCraftSeconds(skillId, bounty.MinLevel, level) : AverageSeconds(skillId, bounty.MinLevel, level)));
            }
            (bounty.RewardItemId, bounty.RewardItemCount) = RewardFor(bounty, level);
            // What is in the bank already needs no gathering, so then more are asked for in the same time. The reward stays as it is.
            if (kind == BountyKind.Craft)
                bounty.Goal = Math.Max(bounty.Goal, RoundToFive(JobsInTime(minutes * 60.0, StockedJobs(skillId, bounty.MinLevel, level),
                    AverageSeconds(skillId, bounty.MinLevel, level), AverageCraftSeconds(skillId, bounty.MinLevel, level))));
            return bounty;
        }

        /// <summary>How many jobs fill the time: first the ones the bank has everything for, at the time of the bench alone.</summary>
        public static double JobsInTime(double seconds, long stocked, double benchSeconds, double wholeSeconds) => stocked * benchSeconds >= seconds
            ? seconds / benchSeconds : stocked + (seconds - stocked * benchSeconds) / wholeSeconds;

        // How many jobs the bank has everything for. Recipes that share their first material share its stock too.
        private long StockedJobs(string skillId, int minLevel, int level) => inventory == null || database == null ? 0
            : UsableActions(skillId, minLevel, level).Where(a => a.Ingredients.Count > 0 && a.Ingredients[0].item != null)
                .GroupBy(a => a.Ingredients[0].fishTier > 0 ? "fish" + a.Ingredients[0].fishTier : a.Ingredients[0].item.Id)
                .Sum(g => g.Max(a => a.Ingredients.Min(i => i.item == null ? 0 : (long)database.Count(inventory, i) / Math.Max(1, i.quantity))));

        // Without what is made only once: a relic takes a hundred shards, and with the ten of them in the average a Smithing job was three times too small.
        private List<SkillAction> UsableActions(string skillId, int minLevel, int level) =>
            database?.Get(skillId)?.Actions.Where(a => a != null && !a.IsOneOff && a.RequiredLevel >= minLevel && a.RequiredLevel <= level).ToList() ?? new List<SkillAction>();

        private static int RoundToFive(double value) => value < 25 ? Math.Max(1, (int)Math.Round(value)) : (int)Math.Round(value / 5.0) * 5;

        private double AverageSeconds(string skillId, int minLevel, int level)
        {
            var actions = UsableActions(skillId, minLevel, level);
            return actions.Count > 0 ? actions.Average(a => (double)a.Duration) : 3.0;
        }

        public double AverageCraftSeconds(string skillId, int minLevel, int level)
        {
            var actions = UsableActions(skillId, minLevel, level);
            return actions.Count > 0 ? actions.Average(a => effort.CraftSeconds(a)) : 6.0;
        }

        /// <summary>Materials that suit the job: potions for a fight, the best find for gathering, what the next craft uses.</summary>
        private (string id, int count) RewardFor(Bounty bounty, int level)
        {
            if (database == null) return ("", 0);
            if (bounty.Kind == BountyKind.Fight)
            {
                var potion = database.Get("alchemy")?.Actions
                    .Where(a => a != null && a.Item != null && a.Item.HealingAmount > 0 && a.Category == "Health Potions" && !a.Id.Contains("batch") && a.RequiredLevel <= level)
                    .OrderByDescending(a => a.RequiredLevel).FirstOrDefault();
                return (potion?.Item.Id ?? "", Math.Max(3, bounty.Goal / 3));
            }
            var actions = database.Get(bounty.SkillId)?.Actions.Where(a => a != null && !a.MakesSpecialGear && a.RequiredLevel <= level).OrderByDescending(a => a.RequiredLevel).ToList();
            if (actions == null) return ("", 0);
            if (bounty.Kind == BountyKind.Gather)
            {
                var find = actions.Select(a => a.CatchesFromTool ? a.RodTables.SelectMany(t => t.catches).Select(c => c.item).FirstOrDefault(i => i != null) : a.Item)
                    .FirstOrDefault(i => i != null && !i.IsBait);
                return (find?.Id ?? "", Math.Max(5, bounty.Goal / 10));
            }
            var material = actions.FirstOrDefault(a => a.Ingredients.Any(i => i.item != null && i.fishTier <= 0))?.Ingredients.First(i => i.item != null && i.fishTier <= 0).item;
            return (material?.Id ?? "", Math.Max(5, bounty.Goal / 5));
        }

        // Counting ---------------------------------------------------------------------------------

        public void RecordAction(SkillAction action, int completions)
        {
            if (action?.Skill == null || completions <= 0 || !HasJobs) return;
            bool changed = false;
            foreach (var bounty in today)
                if (bounty.Kind != BountyKind.Fight && bounty.SkillId == action.Skill.Id && action.RequiredLevel >= bounty.MinLevel)
                    changed |= Advance(bounty, completions);
            if (changed) Changed?.Invoke();
        }

        public void RecordKill(string enemyId)
        {
            if (!HasJobs || LevelOfEnemy(enemyId) < today[0].MinLevel) return;
            if (Advance(today[0], 1)) Changed?.Invoke();
        }

        private bool Advance(Bounty bounty, int amount)
        {
            if (bounty.Done) return false;
            bounty.Progress = (int)Math.Min(bounty.Goal, (long)bounty.Progress + amount);
            if (bounty.Done) Finished?.Invoke(bounty);
            return true;
        }

        private int LevelOfEnemy(string enemyId)
        {
            if (enemyLevels == null && database != null)
            {
                enemyLevels = new Dictionary<string, int>();
                foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))))
                    if (enemy != null) enemyLevels[enemy.Id] = enemy.Level;
            }
            return enemyLevels != null && enemyId != null && enemyLevels.TryGetValue(enemyId, out int level) ? level : 1;
        }

        // Claiming ---------------------------------------------------------------------------------

        public bool TryClaim(int index) => TryClaim(index, false);

        private bool TryClaim(int index, bool keepItemIfFull)
        {
            if (index < 0 || index >= Count || !HasJobs) return false;
            var bounty = today[index];
            if (!bounty.Done || bounty.Claimed) return false;
            var item = string.IsNullOrEmpty(bounty.RewardItemId) ? null : database?.FindItem(bounty.RewardItemId);
            if (item != null && !inventory.CanAdd(item.Id))
            {
                if (!keepItemIfFull) { LastMessage = "Bank full. Make room before claiming this reward."; Changed?.Invoke(); return false; }
                keepUntilThereIsRoom?.Invoke(item.Id, bounty.RewardItemCount);
                LastPaidItemsWait = true;
                item = null;
            }
            bounty.Claimed = true;
            paidByDay[Day] = (paidByDay.TryGetValue(Day, out int before) ? before : 0) | (1 << index);
            while (paidByDay.Count > RememberedDays) paidByDay.Remove(paidByDay.Keys.First());
            TotalPaid += bounty.Gold;
            awardGold?.Invoke(bounty.Gold);
            if (item != null) inventory.Add(item.Id, bounty.RewardItemCount);
            // From the save of a later game: it goes to the bank under its id (GameSession.IsFromLater).
            else if (database?.FindItem(bounty.RewardItemId) == null) keepUntilThereIsRoom?.Invoke(bounty.RewardItemId, bounty.RewardItemCount);
            LastMessage = "Reward claimed.";
            Claimed?.Invoke(bounty);
            if (AllClaimed)
            {
                TotalPaid += BonusGold;
                awardGold?.Invoke(BonusGold);
                LastMessage = $"All three done. Bonus: {BonusGold:N0} gold.";
                Claimed?.Invoke(null);
            }
            Changed?.Invoke();
            return true;
        }

        // Save -------------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.bountyDay = HasJobs ? Day : 0;
            data.bountyClaimLog = string.Join(";", paidByDay.Select(p => p.Key + ":" + p.Value));
            data.bounties = new List<BountyEntry>();
            if (!HasJobs) return;
            foreach (var b in today)
                data.bounties.Add(new BountyEntry { kind = b.Kind.ToString(), targetId = b.SkillId, goal = b.Goal, progress = b.Progress,
                    minLevel = b.MinLevel, gold = b.Gold, rewardItemId = b.RewardItemId, rewardItemCount = b.RewardItemCount, claimed = b.Claimed });
        }

        /// <summary>
        /// Takes the saved day back as it was at this moment: the one the save was written at, so that time away is first
        /// counted for that day's jobs. A saved day that was over by then is paid and starts fresh.
        /// </summary>
        public void Restore(SaveData data, DateTime local)
        {
            Array.Clear(today, 0, Count);
            paidByDay.Clear();
            foreach (string part in (data?.bountyClaimLog ?? "").Split(new[] { (char)59 }, StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split(new[] { (char)58 });
                if (pair.Length == 2 && long.TryParse(pair[0], out long d) && int.TryParse(pair[1], out int bits)) paidByDay[d] = bits & ((1 << Count) - 1);
            }
            Day = long.MinValue;
            long day = BountyCalendar.DayOf(local);
            if (data?.bounties != null && data.bounties.Count == Count && data.bountyDay > 0 && data.bountyDay <= day + ClockSlackDays)
            {
                bool valid = true;
                var loaded = new Bounty[Count];
                for (int i = 0; i < Count && valid; i++)
                {
                    var e = data.bounties[i];
                    valid = Enum.TryParse(e.kind, out BountyKind kind) && e.goal > 0 && (int)kind == i;
                    if (valid)
                        loaded[i] = new Bounty { Kind = kind, SkillId = e.targetId ?? "", Goal = e.goal, Progress = Math.Clamp(e.progress, 0, e.goal),
                            MinLevel = Math.Max(1, e.minLevel), Gold = Math.Max(0, e.gold), RewardItemId = e.rewardItemId ?? "",
                            RewardItemCount = Math.Max(0, e.rewardItemCount), Claimed = e.claimed };
                }
                if (valid)
                {
                    Array.Copy(loaded, today, Count);
                    Day = data.bountyDay;
                    GoTo(day); // an older day pays what was finished and starts new jobs. The clock itself is long past the save, so it is not asked here.
                    return;
                }
            }
            GoTo(day);
        }
    }
}
