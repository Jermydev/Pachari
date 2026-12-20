using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Cards far below the player's level can be folded away on a skill's page. Only the player folds them, one skill at a
    /// time, and opens them again in the same place. A card that is in use or asked for is never folded.
    /// </summary>
    public sealed class LowCards
    {
        /// <summary>How far below the player's level a card has to be to count as low.</summary>
        public const int LevelsBelow = 30;

        private readonly GameSession session;
        private readonly HashSet<string> hidden = new(StringComparer.Ordinal);

        public LowCards(GameSession session) { this.session = session; }

        public bool AreHidden(string skillId) => skillId != null && hidden.Contains(skillId);
        public void SetHidden(string skillId, bool on) { if (on) hidden.Add(skillId); else hidden.Remove(skillId); }

        /// <summary>The ones of these cards that may be folded. The best of them always stays, so a page is never empty.</summary>
        /// <param name="asked">Items that friends in the camp are asking for.</param>
        /// <param name="kept">A card that was just opened on purpose, such as from the search.</param>
        public List<SkillAction> Among(IEnumerable<SkillAction> shown, IEnumerable<string> asked = null, SkillAction kept = null)
        {
            var low = new List<SkillAction>();
            var open = shown.Where(a => a?.Skill != null && a.IsUnlocked(session.Skills)).ToList();
            if (open.Count < 2) return low;
            int level = session.Skills.GetLevel(open[0].Skill.Id), best = open.Max(a => a.RequiredLevel);
            if (level <= LevelsBelow) return low;
            HashSet<string> wanted = null;
            string job = null;
            foreach (var action in open)
            {
                if (action.RequiredLevel > level - LevelsBelow || action.RequiredLevel == best || action == kept || action == session.Runner.Current) continue;
                if (action.MakesSpecialGear || action.IsOneOff) continue; // worth as much at any level
                if (session.Runner.Goals?.For(action.Id) != null) continue;
                wanted ??= Wanted(asked);
                job ??= Job(action.Skill);
                if (action.Id == job || session.Runner.OutputsOf(action).Any(item => wanted.Contains(item.Id))) continue;
                low.Add(action);
            }
            return low;
        }

        // What quests, pinned goals and requests in the camp ask for.
        private HashSet<string> Wanted(IEnumerable<string> asked)
        {
            var wanted = new HashSet<string>(asked ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (var request in session.Requests.Own) wanted.Add(request.item);
            foreach (var goal in session.Pins.Goals) if (goal.Kind == GoalKind.Item) wanted.Add(goal.Id);
            foreach (var quest in session.Quests.Definitions)
                if (quest.Objective == QuestObjectiveKind.ItemProduced && session.Quests.GetProgress(quest.Id) is { accepted: true, claimed: false } progress && progress.progress < quest.Goal)
                    wanted.Add(quest.TargetItemId);
            return wanted;
        }

        // The card that today's bounty in this skill names as its example. "" when there is none.
        private string Job(SkillDefinition skill)
        {
            foreach (var bounty in session.Bounties.Today)
                if (bounty.SkillId == skill.Id && !bounty.Done)
                    return skill.Actions.Where(a => a != null && !a.MakesSpecialGear && a.RequiredLevel >= bounty.MinLevel).OrderBy(a => a.RequiredLevel).FirstOrDefault()?.Id ?? "";
            return "";
        }

        internal void Save(SaveData data) => data.lowCardsHidden.AddRange(hidden);

        internal void Restore(SaveData data)
        {
            hidden.Clear();
            if (data?.lowCardsHidden != null) foreach (string id in data.lowCardsHidden) if (!string.IsNullOrEmpty(id)) hidden.Add(id);
        }
    }

    public partial class GameSession
    {
        /// <summary>On which skill pages the player folded the low cards away.</summary>
        public LowCards LowCards { get; private set; }
    }
}
