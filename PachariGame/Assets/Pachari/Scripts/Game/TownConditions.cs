using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    public enum TownConditionKind { TownHall, LastQuestOfAct, Act, Skill, Discoveries, Quests, Dungeon }

    /// <summary>
    /// What a player has to reach before a building can be raised: a level of the Town Hall, the last quest of an act, a finished act, a skill level,
    /// so many different items found, so many quests finished, or a won dungeon.
    /// </summary>
    public sealed class TownCondition
    {
        public TownConditionKind Kind { get; }
        /// <summary>The skill or the dungeon; empty for the others.</summary>
        public string Id { get; }
        /// <summary>The level, the act, or how many items or quests.</summary>
        public int Count { get; }

        private TownCondition(TownConditionKind kind, string id, int count) { Kind = kind; Id = id; Count = count; }

        public static TownCondition TownHall(int level) => new(TownConditionKind.TownHall, "", level);
        public static TownCondition LastQuestOfAct(int act) => new(TownConditionKind.LastQuestOfAct, "", act);
        public static TownCondition Act(int act) => new(TownConditionKind.Act, "", act);
        public static TownCondition Skill(string id, int level) => new(TownConditionKind.Skill, id, level);
        public static TownCondition Discoveries(int items) => new(TownConditionKind.Discoveries, "", items);
        public static TownCondition Quests(int quests) => new(TownConditionKind.Quests, "", quests);
        public static TownCondition Dungeon(string id) => new(TownConditionKind.Dungeon, id, 1);

        internal bool IsOfTheStory => Kind is TownConditionKind.LastQuestOfAct or TownConditionKind.Act;

        public bool IsMet(GameSession session) => Kind switch
        {
            TownConditionKind.TownHall => HallLevel(session) >= Count,
            TownConditionKind.LastQuestOfAct => session.Quests.Definitions.FirstOrDefault(q => q.ActNumber == Count && q.IsActFinal) is not { } last || session.Quests.HasComeTo(last.Id),
            TownConditionKind.Act => session.Quests.IsActFinished(Count),
            TownConditionKind.Skill => session.Skills.GetLevel(Id) >= Count,
            TownConditionKind.Discoveries => session.Statistics.FoundItemIds.Count >= Count,
            TownConditionKind.Quests => session.Quests.GetCompleted().Count() >= Count,
            _ => session.Combat.DefeatedCount(Id) > 0,
        };

        /// <summary>"Reach Smithing level 10 to rebuild this. You are level 6."</summary>
        /// <param name="level">The level of the building that waits for it.</param>
        public string Describe(GameSession session, int level)
        {
            string goal = level <= 1 ? "to rebuild this" : $"to raise this to level {level}";
            switch (Kind)
            {
                case TownConditionKind.TownHall:
                    int hall = HallLevel(session);
                    return (Count <= 1 ? "Rebuild the Town Hall first." : $"Raise the Town Hall to level {Count} first.") + (hall == 0 ? " It is still in ruins." : $" It is level {hall}.")
                        + (level - 1 > hall ? " This building keeps its level and its bonus." : ""); // from before the Town Hall led the others
                case TownConditionKind.LastQuestOfAct:
                    var act = session.Quests.Definitions.Where(q => q.ActNumber == Count).ToList();
                    return $"Play the story to the last quest of act {Count} {goal}. You have finished {act.Count(q => session.Quests.HasHappened(q.Id))} of its {act.Count} quests.";
                case TownConditionKind.Act: return $"Finish act {Count} of the story {goal}. You are in act {session.Quests.CurrentActNumber}.";
                case TownConditionKind.Skill: return $"Reach {NameIn(session)} level {Count} {goal}. You are level {session.Skills.GetLevel(Id)}.";
                case TownConditionKind.Discoveries: return $"Find {Count:N0} different items {goal}. You have found {session.Statistics.FoundItemIds.Count:N0}.";
                case TownConditionKind.Quests: return $"Finish {Count:N0} quests {goal}. You have finished {session.Quests.GetCompleted().Count():N0}.";
                default: return $"Clear {ItemCatalog.DungeonInText(NameIn(session))} once {goal}.";
            }
        }

        /// <summary>The same in a few words, for a list: "Smithing level 10".</summary>
        public string Short(GameSession session) => Kind switch
        {
            TownConditionKind.TownHall => $"Town Hall level {Count}",
            TownConditionKind.LastQuestOfAct => $"the last quest of act {Count}",
            TownConditionKind.Act => $"act {Count} finished",
            TownConditionKind.Skill => $"{NameIn(session)} level {Count}",
            TownConditionKind.Discoveries => $"{Count:N0} different items found",
            TownConditionKind.Quests => $"{Count:N0} quests finished",
            _ => $"{NameIn(session)} cleared",
        };

        /// <summary>The page where the player gets on with it, and the words on the button that leads there.</summary>
        public (string words, SearchEntry link) WayThere(GameSession session) => Kind switch
        {
            TownConditionKind.TownHall => ("Show the Town Hall", new SearchEntry { Group = SearchGroup.Town, Id = TownConditions.Hall }),
            TownConditionKind.Skill => ($"Go to {NameIn(session)}", new SearchEntry { Group = SearchGroup.Skills, Id = Id, Name = NameIn(session) }),
            TownConditionKind.Discoveries => ("Show items found", new SearchEntry { Group = SearchGroup.Pages, Id = "you.items" }),
            TownConditionKind.Dungeon => ($"Go to {NameIn(session)}", new SearchEntry { Group = SearchGroup.Dungeons, Id = Id, Name = NameIn(session) }),
            _ => ("Go to the Quest Board", new SearchEntry { Group = SearchGroup.Pages, Id = "quests" }),
        };

        private static int HallLevel(GameSession session) => session.Town.GetLevel(TownConditions.Hall);

        private string NameIn(GameSession session) =>
            (Kind == TownConditionKind.Dungeon ? session.Skill?.Dungeons.FirstOrDefault(d => d != null && d.Id == Id)?.DisplayName : session.Skill?.Get(Id)?.DisplayName) ?? Id;
    }

    /// <summary>Why a building cannot rise now: everything its next level still waits for, the first thing first.</summary>
    public sealed class TownHold
    {
        public int Level { get; }
        public IReadOnlyList<TownCondition> Missing { get; }
        /// <summary>What to do first.</summary>
        public TownCondition First => Missing[0];

        internal TownHold(int level, IReadOnlyList<TownCondition> missing) { Level = level; Missing = missing; }

        /// <summary>What is missing first and how far the player is, and what comes after it.</summary>
        public string Describe(GameSession session) =>
            First.Describe(session, Level) + string.Concat(Missing.Skip(1).Select(c => $" {(Level <= 1 ? "Then" : "After that")}: {c.Describe(session, Level)}"));

        public string Short(GameSession session) => string.Join(" and ", Missing.Select(c => c.Short(session)));
    }

    /// <summary>
    /// The one place that says whether a building may rise now. The Town Hall leads: no building goes above its level, and it follows the story itself. On top of
    /// that the first level of most buildings waits for a skill. Only the next level can wait: a level that a building has, its bonus, and what was given stay as they are.
    /// The test buttons set any level (TownState.SetLevel asks nobody).
    /// </summary>
    public static class TownConditions
    {
        public const string Hall = "town_hall";

        // One line for each building, one condition for each level from the first on. A building without a line only follows the Town Hall. The tavern needs no more;
        // the library gets a line of its own later (collecting things, such as master recipes), for example: ["library"] = new[] { TownCondition.Discoveries(150) },
        private static readonly Dictionary<string, TownCondition[]> Table = new()
        {
            [Hall] = new[] { TownCondition.LastQuestOfAct(1), TownCondition.Act(3), TownCondition.Act(5), TownCondition.Act(7), TownCondition.Act(10) },
            ["blacksmith"] = new[] { TownCondition.Skill("smithing", 10) },
            ["bakery"] = new[] { TownCondition.Skill("cooking", 10) },
            ["apothecary"] = new[] { TownCondition.Skill("alchemy", 10) },
            ["market"] = new[] { TownCondition.Skill("farming", 10) },
            ["watchtower"] = new[] { TownCondition.Skill("hunting", 10) },
            ["chapel"] = new[] { TownCondition.Skill("mining", 10) },
        };

        /// <summary>Everything this level of a building asks for beside gold and goods, met or not. Without the story nothing waits for an act.</summary>
        public static IReadOnlyList<TownCondition> For(string buildingId, int level)
        {
            var all = new List<TownCondition>();
            if (TownCatalog.Find(buildingId) == null || level < 1 || level > TownCatalog.MaxLevel) return all;
            if (buildingId != Hall) all.Add(TownCondition.TownHall(level));
            if (Table.TryGetValue(buildingId, out var levels) && level <= levels.Length && (StorySwitch.IsOn || !levels[level - 1].IsOfTheStory)) all.Add(levels[level - 1]);
            return all;
        }

        /// <summary>What keeps the next level of a building back, or null when it may rise as soon as everything is given.</summary>
        public static TownHold Holding(GameSession session, string buildingId)
        {
            if (session == null) return null;
            int next = session.Town.GetLevel(buildingId) + 1;
            var missing = For(buildingId, next).Where(c => !c.IsMet(session)).ToList();
            return missing.Count == 0 ? null : new TownHold(next, missing);
        }

        public static bool MayRise(GameSession session, string buildingId) => Holding(session, buildingId) == null;

        /// <summary>A ruin that still waits: it stands in the town with question marks instead of its name.</summary>
        public static bool IsUnknown(GameSession session, string buildingId) => session != null && session.Town.GetLevel(buildingId) == 0 && !MayRise(session, buildingId);

        /// <summary>The buildings that may rise now because this skill went from one level to another.</summary>
        public static IEnumerable<TownCatalog.Building> OpenedBy(GameSession session, string skillId, int from, int to) =>
            TownCatalog.Buildings.Where(b => MayRise(session, b.Id) && For(b.Id, session.Town.GetLevel(b.Id) + 1).Any(c => c.Kind == TownConditionKind.Skill && c.Id == skillId && from < c.Count && to >= c.Count));
    }
}
