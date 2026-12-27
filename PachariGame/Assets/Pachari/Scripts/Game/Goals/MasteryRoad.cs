using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A level of a skill that gives something: a level goal, a step of Mastery, or both.</summary>
    public sealed class MasteryStep
    {
        public string SkillId { get; }
        public int Level { get; }
        /// <summary>Null when this level is only a step of Mastery.</summary>
        public LevelGoal Goal { get; }
        /// <summary>Null when this level is only a level goal, as every one of a fighting skill.</summary>
        public SkillMasteryMilestone Milestone { get; }
        /// <summary>The choice between two bonuses that comes with it, or null.</summary>
        public MasteryChoice Choice { get; }

        internal MasteryStep(string skillId, int level, LevelGoal goal, SkillMasteryMilestone milestone)
        {
            SkillId = skillId; Level = level; Goal = goal; Milestone = milestone;
            Choice = milestone == null ? null : MasteryChoiceCatalog.Find(skillId, milestone.Tier);
        }

        /// <summary>What it adds for good, both parts together and without the choice.</summary>
        public IReadOnlyList<(GearPerk perk, int amount)> Bonuses
        {
            get
            {
                var sum = new SortedDictionary<GearPerk, int>();
                void Add(GearPerk perk, int amount) { if (amount > 0) sum[perk] = (sum.TryGetValue(perk, out int had) ? had : 0) + amount; }
                if (Goal != null) Add(Goal.Perk, Goal.Amount);
                if (Milestone != null) { Add(GearPerk.Xp, Milestone.XpBonusPercent); Add(GearPerk.Speed, Milestone.SpeedBonusPercent); Add(GearPerk.Yield, Milestone.YieldBonusPercent); }
                return sum.Select(p => (p.Key, p.Value)).ToList();
            }
        }

        public string BonusText => MasteryRoad.Text(Bonuses, SkillId);

        public bool IsReached(GameSession session) =>
            (Goal == null || session.LevelGoals.IsReached(Goal)) && (Milestone == null || session.HasSkillMastery(Milestone.Id));

        /// <summary>Everything it gives in one line: "Title Rock Breaker, 3% more items, a secret recipe". The recipe has no name before it is known.</summary>
        public string RewardText(TitleCatalog titles)
        {
            var parts = new List<string>();
            if (titles?.Find(Goal?.TitleId) is { } title) parts.Add($"Title {title.Name}");
            if (Wardrobe.Find(Goal?.LookId) is { } look) parts.Add($"Dye {look.Name}");
            parts.AddRange(Bonuses.Select(b => GearPerks.Describe(b.perk, b.amount, SkillId)));
            if (Goal?.RecipeId != null) parts.Add("a secret recipe");
            if (Choice != null) parts.Add("a bonus you choose");
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// All rewards of a skill in order of level. It only reads the two lists they come from (LevelGoalCatalog and
    /// SkillMasteryCatalog): what a level gives and what is saved is decided there.
    /// </summary>
    public static class MasteryRoad
    {
        public static IReadOnlyList<MasteryStep> For(SkillDatabase database, string skillId)
        {
            var goals = LevelGoalCatalog.ForSkill(skillId).ToList();
            var milestones = SkillMasteryCatalog.ForSkill(database, skillId);
            return goals.Select(g => g.Level).Union(milestones.Select(m => m.RequiredLevel)).OrderBy(level => level)
                .Select(level => new MasteryStep(skillId, level, goals.Find(g => g.Level == level), milestones.FirstOrDefault(m => m.RequiredLevel == level))).ToList();
        }

        /// <summary>The first one that is not reached yet, or null when all are.</summary>
        public static MasteryStep NextFor(GameSession session, SkillDatabase database, string skillId) =>
            For(database, skillId).FirstOrDefault(step => !step.IsReached(session));

        /// <summary>The step to look at first: one with an open choice, else the next one, else the last.</summary>
        public static MasteryStep ToShow(GameSession session, SkillDatabase database, string skillId)
        {
            var road = For(database, skillId);
            return road.FirstOrDefault(s => session.Choices.IsOpen(s.Choice)) ?? road.FirstOrDefault(s => !s.IsReached(session)) ?? road.LastOrDefault();
        }

        // In the order of the list "Your bonuses now".
        private static readonly GearPerk[] Kinds =
            { GearPerk.Xp, GearPerk.Speed, GearPerk.Yield, GearPerk.EnemyGold, GearPerk.Save, GearPerk.Double, GearPerk.Gold, GearPerk.Again, GearPerk.Insight };

        /// <summary>What all of it gives this skill now, with the choices that were made, as the game counts it.</summary>
        public static IReadOnlyList<(GearPerk perk, int amount)> Have(GameSession session, string skillId) =>
            Kinds.Select(perk => (perk, amount: session.MasteryPercent(skillId, perk))).Where(b => b.amount > 0).ToList();

        /// <summary>"+2% XP  ·  1% faster".</summary>
        public static string Text(IEnumerable<(GearPerk perk, int amount)> bonuses, string skillId) =>
            string.Join("  ·  ", bonuses.Select(b => GearPerks.Describe(b.perk, b.amount, skillId)));

        private static readonly Regex Percent = new(@"\+?\d+%");

        /// <summary>The same in two parts for a list: "+14%" and "XP", or "4%" and "Fish bite sooner".</summary>
        public static (string number, string words) Parts(GearPerk perk, int amount, string skillId)
        {
            if (perk == GearPerk.Gold) return ($"{amount}%", "of what your items are worth, in gold");
            string text = GearPerks.Describe(perk, amount, skillId);
            var number = Percent.Match(text);
            string before = text[..number.Index].TrimEnd(), after = text[(number.Index + number.Length)..].TrimStart();
            return (number.Value, before.Length == 0 ? after : $"{char.ToUpperInvariant(before[0])}{before[1..]} {after}");
        }
    }

    public partial class GameSession
    {
        /// <summary>What the rewards for levels and the chosen bonuses add to a skill, in percent. The bonuses of the game are made of the same numbers.</summary>
        public int MasteryPercent(string skillId, GearPerk perk)
        {
            skillMasteryBonuses.TryGetValue(skillId ?? "", out var steps);
            return GoalPerkOf(skillId, perk) + perk switch { GearPerk.Xp => steps.xp, GearPerk.Speed => steps.speed, GearPerk.Yield => steps.yield, _ => 0 };
        }
    }
}
