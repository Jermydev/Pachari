using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;

namespace Pachari.Game
{
    public enum GoalKind { Level, Item, Quest, Bounty, Town, Upgrade, Tower, BankSlots } // saved as numbers: new ones go at the end

    /// <summary>One pinned goal. Target is a level, an amount of an item, or the number of a bounty slot (0 to 2).</summary>
    public sealed class PinnedGoal
    {
        public GoalKind Kind { get; }
        public string Id { get; }
        public int Target { get; }
        /// <summary>For a bounty: the day it was pinned. Tomorrow brings new jobs, so the goal is dropped.</summary>
        public long Day { get; }
        public string Key => $"{Kind}|{Id}|{Target}";
        public PinnedGoal(GoalKind kind, string id, int target, long day = 0) { Kind = kind; Id = id ?? ""; Target = target; Day = day; }
        internal string Save() => $"{(int)Kind}|{Id}|{Target}|{Day}";
        internal static PinnedGoal Load(string text)
        {
            var parts = (text ?? "").Split('|');
            if (parts.Length != 4 || !int.TryParse(parts[0], out int kind) || !Enum.IsDefined(typeof(GoalKind), kind) ||
                !int.TryParse(parts[2], out int target) || !long.TryParse(parts[3], out long day)) return null;
            // An item that was replaced: the goal is for the new one, and for as many as the old ones became.
            if ((GoalKind)kind == GoalKind.Item && ReplacedItems.TryGet(parts[1], out var now))
                (parts[1], target) = (now.id, (int)Math.Min(int.MaxValue, (long)target * now.count));
            return new PinnedGoal((GoalKind)kind, parts[1], target, day);
        }
    }

    /// <summary>What the always visible box shows for one goal.</summary>
    public sealed class GoalStatus
    {
        public string Title = "", Detail = "";
        /// <summary>0 to 1.</summary>
        public float Fraction;
        public bool Done;
        /// <summary>Null when nothing is moving it along.</summary>
        public double? SecondsLeft;
        /// <summary>The goal can no longer be met (a bounty from a past day, an unknown id): drop it.</summary>
        public bool Gone;

        public string Eta => Done ? "Done" : SecondsLeft == null ? "Paused"
            : SecondsLeft.Value > 100 * 86400 ? "Over 100 days" : "About " + WillLast.Format(TimeSpan.FromSeconds(SecondsLeft.Value));
    }

    /// <summary>
    /// Up to three goals pinned from their own pages. The time left comes from how fast the goal really moved over
    /// the last couple of minutes, so it is true for whatever the player is doing: no activity, no estimate.
    /// A level goal uses the forecast's own goal text, so both screens say the same thing.
    /// </summary>
    public sealed class GoalTracker
    {
        public const int MaxGoals = 3;
        /// <summary>How long the speed is measured over, and the shortest stretch that counts.</summary>
        public const double WindowSeconds = 120, MinimumSeconds = 5;
        /// <summary>A finished goal stays this long, so it can be seen, then leaves.</summary>
        public const double DoneStaysSeconds = 60;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly List<PinnedGoal> goals = new();
        private readonly Dictionary<string, List<(double time, double value)>> samples = new();
        private readonly Dictionary<string, double> doneSince = new();
        private double clock, sampleClock;

        public IReadOnlyList<PinnedGoal> Goals => goals;
        public event Action Changed;

        public GoalTracker(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        public bool IsPinned(GoalKind kind, string id, int target = 0) =>
            goals.Any(g => g.Kind == kind && g.Id == id && (target == 0 || g.Target == target));

        public PinnedGoal Find(GoalKind kind, string id) => goals.FirstOrDefault(g => g.Kind == kind && g.Id == id);

        /// <summary>Pins a goal. A second goal of the same thing replaces the first (a new level for a skill). False when the box is full.</summary>
        public bool Pin(GoalKind kind, string id, int target)
        {
            if (string.IsNullOrEmpty(id) || target < 0) return false;
            var existing = Find(kind, id);
            if (existing != null) goals.Remove(existing);
            else if (goals.Count >= MaxGoals) return false;
            long day = kind == GoalKind.Bounty ? session.Bounties.Day : 0;
            goals.Add(new PinnedGoal(kind, id, target, day));
            samples.Remove(goals[goals.Count - 1].Key);
            Changed?.Invoke();
            return true;
        }

        public void Unpin(PinnedGoal goal)
        {
            if (goal == null || !goals.Remove(goal)) return;
            samples.Remove(goal.Key);
            doneSince.Remove(goal.Key);
            Changed?.Invoke();
        }

        /// <summary>Pins it, or takes it off when it is already there.</summary>
        public bool Toggle(GoalKind kind, string id, int target)
        {
            var existing = Find(kind, id);
            if (existing != null && existing.Target == target) { Unpin(existing); return false; }
            return Pin(kind, id, target);
        }

        // ---- Measuring ----

        /// <summary>Call every frame. Notes where each goal stands once a second and removes finished goals after a while.</summary>
        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            sampleClock += deltaSeconds;
            if (goals.Count == 0 || sampleClock < 1) return;
            sampleClock = 0;
            foreach (var goal in goals.ToArray())
            {
                var status = StatusOf(goal);
                if (status.Gone) { Unpin(goal); continue; }
                if (!samples.TryGetValue(goal.Key, out var list)) samples[goal.Key] = list = new List<(double, double)>();
                list.Add((clock, status.Fraction));
                list.RemoveAll(s => clock - s.time > WindowSeconds);
                if (!status.Done) { doneSince.Remove(goal.Key); continue; }
                if (!doneSince.TryGetValue(goal.Key, out double since)) doneSince[goal.Key] = clock;
                else if (clock - since >= DoneStaysSeconds) Unpin(goal);
            }
        }

        /// <summary>Fraction per second over the window, or 0 when it did not move (or there is too little to go on).</summary>
        private double Speed(PinnedGoal goal)
        {
            if (!samples.TryGetValue(goal.Key, out var list) || list.Count < 2) return 0;
            var first = list[0];
            var last = list[list.Count - 1];
            double span = last.time - first.time;
            return span < MinimumSeconds ? 0 : Math.Max(0, (last.value - first.value) / span);
        }

        // ---- Reading ----

        public GoalStatus StatusOf(PinnedGoal goal)
        {
            var status = goal.Kind switch
            {
                GoalKind.Level => LevelStatus(goal),
                GoalKind.Item => ItemStatus(goal),
                GoalKind.Quest => QuestStatus(goal),
                GoalKind.Bounty => BountyStatus(goal),
                GoalKind.Town => TownStatus(goal),
                GoalKind.Upgrade => UpgradeStatus(goal),
                GoalKind.Tower => TowerStatus(goal),
                GoalKind.BankSlots => BankSlotsStatus(goal),
                _ => new GoalStatus { Gone = true },
            };
            if (!status.Done && status.SecondsLeft == null)
            {
                double speed = Speed(goal);
                if (speed > 0) status.SecondsLeft = (1 - status.Fraction) / speed;
            }
            return status;
        }

        private GoalStatus LevelStatus(PinnedGoal goal)
        {
            var skill = database?.Get(goal.Id);
            if (skill == null) return new GoalStatus { Gone = true };
            int level = session.Skills.GetLevel(skill.Id);
            long xp = session.Skills.GetXp(skill.Id);
            int target = Math.Clamp(goal.Target, 2, XpTable.MaxLevel);
            long targetXp = XpTable.XpForLevel(target);
            string done = ForecastGoal.DoneText(level, target, Math.Max(0, targetXp - xp));
            return new GoalStatus
            {
                Title = $"{skill.DisplayName}: level {target}",
                Detail = done ?? $"Level {level}",
                Fraction = targetXp <= 0 ? 1 : (float)Math.Min(1.0, xp / (double)targetXp),
                Done = done != null,
            };
        }

        private GoalStatus ItemStatus(PinnedGoal goal)
        {
            var item = database?.FindItem(goal.Id);
            if (item == null || goal.Target <= 0) return new GoalStatus { Gone = true };
            long have = session.Inventory.Count(item.Id);
            var status = new GoalStatus
            {
                Title = $"{goal.Target:N0} {item.DisplayName}",
                Detail = $"{Math.Min(have, goal.Target):N0} / {goal.Target:N0} in the bank",
                Fraction = (float)Math.Min(1.0, have / (double)goal.Target),
                Done = have >= goal.Target,
            };
            // The running action may be making it from materials: say how long those last.
            var action = session.Runner?.Current;
            if (!status.Done && action != null && action.Item == item && WillLast.Line(session.Runner, action) is { } line) status.Detail += "   " + line;
            return status;
        }

        private GoalStatus QuestStatus(PinnedGoal goal)
        {
            var quest = session.Quests.Definitions.FirstOrDefault(q => q.Id == goal.Id);
            if (quest == null) return new GoalStatus { Gone = true };
            var entry = session.Quests.GetProgress(quest.Id);
            bool claimed = entry?.claimed == true;
            bool taken = entry?.accepted == true;
            int progress = Math.Min(quest.Goal, entry?.progress ?? 0);
            return new GoalStatus
            {
                Title = quest.Title,
                Detail = claimed ? "Filed" : taken ? $"{progress:N0} / {quest.Goal:N0}" : "Not taken yet",
                Fraction = claimed ? 1 : quest.Goal <= 0 ? 0 : (float)progress / quest.Goal,
                Done = claimed || (taken && progress >= quest.Goal),
            };
        }

        private GoalStatus BountyStatus(PinnedGoal goal)
        {
            var today = session.Bounties.Today;
            if (goal.Day != session.Bounties.Day || goal.Target < 0 || goal.Target >= today.Count || today[goal.Target] == null)
                return new GoalStatus { Gone = true };
            var bounty = today[goal.Target];
            return new GoalStatus
            {
                Title = BountyCalendar.Describe(bounty),
                Detail = bounty.Claimed ? "Paid" : $"{Math.Min(bounty.Progress, bounty.Goal):N0} / {bounty.Goal:N0}",
                Fraction = bounty.Goal <= 0 ? 1 : Math.Min(1f, (float)bounty.Progress / bounty.Goal),
                Done = bounty.Done,
            };
        }

        private GoalStatus TownStatus(PinnedGoal goal)
        {
            var building = TownCatalog.Buildings.FirstOrDefault(b => b.Id == goal.Id);
            if (building == null) return new GoalStatus { Gone = true };
            var town = session.Town;
            int level = town.GetLevel(building.Id);
            if (level >= goal.Target)
                return new GoalStatus { Title = $"{building.Name}: level {goal.Target}", Detail = "Raised", Fraction = 1, Done = true };
            var needs = town.NextNeeds(building.Id);
            double sum = 0;
            for (int i = 0; i < needs.Count; i++)
                sum += needs[i].Count <= 0 ? 1 : Math.Min(1.0, town.Given(building.Id, i) / (double)needs[i].Count);
            return new GoalStatus
            {
                Title = $"{building.Name}: level {goal.Target}",
                Detail = $"Level {level}, next level {sum / Math.Max(1, needs.Count):P0} gathered",
                Fraction = (float)(sum / Math.Max(1, needs.Count)),
            };
        }

        private GoalStatus UpgradeStatus(PinnedGoal goal)
        {
            var upgrade = ToolUpgrades.Find(database, goal.Id);
            if (upgrade == null) return new GoalStatus { Gone = true };
            if (session.Tools.Owns(upgrade.Id))
                return new GoalStatus { Title = upgrade.DisplayName, Detail = "Bought", Fraction = 1, Done = true };
            // How close the shortest of level, gold and each material is.
            int level = session.UpgradeLevel(upgrade);
            double near = upgrade.GoldCost <= 0 ? 1 : Math.Min(1.0, session.Gold / (double)upgrade.GoldCost);
            if (upgrade.RequiredLevel > 0) near = Math.Min(near, Math.Min(1.0, level / (double)upgrade.RequiredLevel));
            bool waits = upgrade.PreviousId != null && !session.Tools.Owns(upgrade.PreviousId);
            foreach (var cost in upgrade.Materials)
                near = Math.Min(near, cost.Count <= 0 ? 1 : Math.Min(1.0, session.Inventory.Count(cost.ItemId) / (double)cost.Count));
            return new GoalStatus
            {
                Title = upgrade.DisplayName,
                Detail = (level < upgrade.RequiredLevel ? $"{(upgrade.IsForEverything ? "Total level" : upgrade.SkillName + " level")} {level:N0} / {upgrade.RequiredLevel:N0}, " : "") +
                    (waits ? $"{ToolUpgrades.Find(database, upgrade.PreviousId)?.DisplayName} first, " : "") +
                    $"{Math.Min(session.Gold, upgrade.GoldCost):N0} / {upgrade.GoldCost:N0} gold" + (upgrade.Materials.Count > 0 ? " and materials" : ""),
                Fraction = waits ? Math.Min(.99f, (float)near) : (float)near,
            };
        }

        /// <summary>A floor of the Endless Tower. Each climb starts at the bottom, so the bar does too.</summary>
        private GoalStatus TowerStatus(PinnedGoal goal)
        {
            if (goal.Target < 1) return new GoalStatus { Gone = true };
            var tower = session.Tower;
            var status = new GoalStatus { Title = $"Endless Tower floor {goal.Target}", Done = tower.BestFloor >= goal.Target };
            if (status.Done) { status.Detail = "Beaten"; status.Fraction = 1; }
            else if (!tower.IsRunning) status.Detail = tower.BestFloor > 0 ? $"Best floor {tower.BestFloor}. Start a climb." : "Start a climb.";
            else
            {
                double here = tower.Floor.Health > 0 ? 1 - Math.Clamp(tower.FloorHealth / tower.Floor.Health, 0, 1) : 0;
                status.Detail = $"On floor {tower.Floor.Number}";
                status.Fraction = (float)Math.Min(.99, (tower.Floor.Number - 1 + here) / goal.Target);
            }
            return status;
        }

        /// <summary>More bank space. The target is how many slots are bought altogether, so slots bought on the way make it cheaper.</summary>
        private GoalStatus BankSlotsStatus(PinnedGoal goal)
        {
            int more = goal.Target - session.ExtraBankSlots;
            string title = $"Bank space: {BankSpace.StartSlots + goal.Target} slots";
            if (goal.Target < 1 || goal.Target > BankSpace.MostExtra) return new GoalStatus { Gone = true };
            if (more <= 0) return new GoalStatus { Title = title, Detail = "Bought", Fraction = 1, Done = true };
            long price = session.BankSlotPrice(more);
            return new GoalStatus
            {
                Title = title,
                Detail = $"{Math.Min(session.Gold, price):N0} / {price:N0} gold",
                Fraction = price <= 0 ? 1 : (float)Math.Min(1.0, session.Gold / (double)price),
            };
        }

        /// <summary>The next round amount above what is held (10, 25, 50, 100, 250 ...), for an item goal.</summary>
        public static int NextAmount(long have)
        {
            for (long scale = 1; scale < 1_000_000_000; scale *= 10)
                foreach (long part in new long[] { 10, 25, 50 })
                    if (part * scale > have) return (int)(part * scale);
            return int.MaxValue;
        }

        // ---- Saving ----

        public void Save(SaveData data) => data.pinnedGoals = goals.Select(g => g.Save()).ToList();

        public void Restore(SaveData data)
        {
            goals.Clear();
            samples.Clear();
            doneSince.Clear();
            if (data?.pinnedGoals == null) return;
            foreach (string text in data.pinnedGoals)
                if (PinnedGoal.Load(text) is { } goal && goals.Count < MaxGoals && !goals.Any(g => g.Kind == goal.Kind && g.Id == goal.Id)) goals.Add(goal);
        }
    }
}
