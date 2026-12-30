using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>"Stop after 200" or "stop at level 40" for one kind of work.</summary>
    [Serializable]
    public sealed class WorkGoal
    {
        /// <summary>The action's id, "fight:" and the enemy's id, or "dungeon:" and the dungeon's id.</summary>
        public string id;
        /// <summary>How many to make or beat, or the runs of a dungeon in all; 0 when it is a level.</summary>
        public long amount;
        /// <summary>The level to stop at; 0 when it is an amount.</summary>
        public int level;
        public long done;
        /// <summary>The skill that is trained: whose level it is.</summary>
        public string skill;
        /// <summary>Runs of a dungeon without a number: until the player falls. The name is that of the saves, where it once meant until the potions run low.</summary>
        public bool untilPotionsLow;
        public bool IsUntilFall => untilPotionsLow;
        /// <summary>How the player reads that choice, and what the button says when one points at it. The word is not settled yet, so it stands only here.</summary>
        public const string UntilFallName = "Nonstop", UntilFallHelp = "Runs the dungeon until you lose.";
        /// <summary>Why the runs of a dungeon ended before their number was reached, as a sentence. Only told, never saved.</summary>
        [NonSerialized] public string why;

        public bool IsLevel => level > 0;
        public bool IsRuns => id != null && id.StartsWith(WorkGoals.DungeonPrefix, StringComparison.Ordinal);
        public WorkGoal Copy() => new() { id = id, amount = amount, level = level, done = done, skill = skill, untilPotionsLow = untilPotionsLow };
    }

    /// <summary>
    /// "Stop after": the player picks an amount or a level and the work ends there by itself, with the game open and while
    /// away. Off unless it is picked, gone once it is reached, and starting other work forgets it.
    /// </summary>
    public sealed class WorkGoals
    {
        public const long MostAmount = 1_000_000_000;

        private readonly PlayerSkills skills;
        private readonly List<WorkGoal> goals = new();

        public event Action Changed;
        /// <summary>The work stopped because its goal was reached. The goal is off again by then.</summary>
        public event Action<WorkGoal> Reached;
        public IReadOnlyList<WorkGoal> All => goals;

        public WorkGoals(PlayerSkills skills) => this.skills = skills;

        public const string DungeonPrefix = "dungeon:";
        public static string FightId(string enemyId) => "fight:" + enemyId;
        public static string DungeonId(string dungeonId) => DungeonPrefix + dungeonId;

        public WorkGoal For(string id)
        {
            // Asked for in every frame, so no LINQ.
            for (int i = 0; i < goals.Count; i++) if (goals[i].id == id) return goals[i];
            return null;
        }

        /// <summary>Counts from now on. False when the amount makes no sense.</summary>
        public bool SetAmount(string id, string skill, long amount) =>
            amount > 0 && Set(new WorkGoal { id = id, skill = skill, amount = Math.Min(MostAmount, amount) });

        /// <summary>The dungeon that is running goes on after this run: this many times more.</summary>
        public bool SetRunsAgain(string id, string skill, int times) => times > 0 && SetAmount(id, skill, times + 1L);

        /// <summary>The same dungeon again and again, until the player falls.</summary>
        public bool SetRunsUntilFall(string id, string skill) =>
            Set(new WorkGoal { id = id, skill = skill, amount = MostAmount, untilPotionsLow = true });

        /// <summary>False when the skill is at that level already.</summary>
        public bool SetLevel(string id, string skill, int level) =>
            level <= XpTable.MaxLevel && level > skills.GetLevel(skill) && Set(new WorkGoal { id = id, skill = skill, level = level });

        private bool Set(WorkGoal goal)
        {
            if (string.IsNullOrEmpty(goal.id)) return false;
            goals.RemoveAll(g => g.id == goal.id);
            goals.Add(goal);
            Changed?.Invoke();
            return true;
        }

        public void Clear(string id)
        {
            if (goals.RemoveAll(g => g.id == id) > 0) Changed?.Invoke();
        }

        /// <summary>This work begins: a goal picked for anything else is forgotten, so an old one never stops work by surprise.</summary>
        public void Started(string id)
        {
            if (goals.RemoveAll(g => g.id != id) > 0) Changed?.Invoke();
        }

        public bool IsMet(WorkGoal goal) => goal != null && (goal.IsLevel ? skills.GetLevel(goal.skill) >= goal.level : goal.done >= goal.amount);

        /// <summary>
        /// How many rounds can run in one go without passing the goal, whatever the luck. One at a time close to the end,
        /// so there is never a round too many.
        /// </summary>
        public long SafeRounds(string id, long mostPerRound, long mostXpPerRound)
        {
            if (For(id) is not { } goal) return long.MaxValue;
            if (IsMet(goal)) return 0;
            long left = goal.IsLevel ? XpTable.XpForLevel(goal.level) - skills.GetXp(goal.skill) : goal.amount - goal.done;
            return Math.Max(1, left / Math.Max(1, goal.IsLevel ? mostXpPerRound : mostPerRound));
        }

        /// <summary>Notes what a round made. True when the goal is met: the work must stop, then call <see cref="Finish"/>.</summary>
        public bool Count(string id, long made)
        {
            if (For(id) is not { } goal) return false;
            if (!goal.IsLevel && made > 0) goal.done += made;
            return IsMet(goal);
        }

        /// <summary>The work has stopped at its goal: the goal is off and everyone hears of it.</summary>
        public void Finish(string id)
        {
            if (For(id) is not { } goal) return;
            goals.Remove(goal);
            Reached?.Invoke(goal);
            Changed?.Invoke();
        }

        public List<WorkGoal> Save() => goals.Select(g => g.Copy()).ToList();

        public void Restore(List<WorkGoal> saved)
        {
            goals.Clear();
            if (saved == null) return;
            foreach (var goal in saved)
                if (goal != null && !string.IsNullOrEmpty(goal.id) && (goal.amount > 0 || goal.level > 0 && !string.IsNullOrEmpty(goal.skill)) && For(goal.id) == null)
                    goals.Add(goal.Copy());
        }
    }
}
