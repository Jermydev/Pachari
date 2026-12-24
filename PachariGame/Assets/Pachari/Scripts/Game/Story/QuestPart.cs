using System;

namespace Pachari.Game
{
    public enum QuestPartKind { Bring, Defeat, Level, TowerFloor, Cauldron, Building }

    /// <summary>One of up to four things a quest asks for: goods that are handed over, wins, a level, a floor of the Endless Tower, a cauldron that brews, or a building of the town.</summary>
    public sealed class QuestPart
    {
        public QuestPartKind Kind { get; private set; }
        /// <summary>The item, the enemy (empty: any), the skill or the building.</summary>
        public string TargetId { get; private set; } = "";
        public int Count { get; private set; }
        /// <summary>The fighting style the wins need; empty for any.</summary>
        public string Style { get; private set; } = "";
        /// <summary>Weaker enemies than this do not count.</summary>
        public int MinimumLevel { get; private set; }
        /// <summary>The plan of the story that added it to its quest (see QuestJournal.StoryPlan); 0 when it was there from the first.</summary>
        public int Since { get; private set; }

        /// <summary>What the save calls it: the amount is not in it, so an amount can change later and nothing is lost.</summary>
        public string Key => Kind switch
        {
            QuestPartKind.Bring => "bring:" + TargetId,
            QuestPartKind.Defeat => $"defeat:{TargetId}:{Style}",
            QuestPartKind.Level => "level:" + TargetId,
            QuestPartKind.Cauldron => "cauldron",
            QuestPartKind.Building => "building:" + TargetId,
            _ => "tower",
        };

        public static QuestPart Bring(int count, string itemId) => new() { Kind = QuestPartKind.Bring, TargetId = itemId, Count = Math.Max(1, count) };
        public static QuestPart Wins(int count, string style, int minimumLevel) =>
            new() { Kind = QuestPartKind.Defeat, Style = style, Count = Math.Max(1, count), MinimumLevel = minimumLevel };
        /// <summary>Wins over one kind of enemy, in any style.</summary>
        public static QuestPart Beat(int count, string enemyId) => new() { Kind = QuestPartKind.Defeat, TargetId = enemyId, Count = Math.Max(1, count) };
        public static QuestPart Level(string skillId, int level) => new() { Kind = QuestPartKind.Level, TargetId = skillId, Count = level };
        /// <summary>One cauldron is filled and brews, or is ready.</summary>
        public static QuestPart FillCauldron() => new() { Kind = QuestPartKind.Cauldron, TargetId = Cauldrons.SkillId, Count = 1 };
        /// <summary>A building of the town stands at this level, or higher.</summary>
        public static QuestPart Rebuild(string buildingId, int level) => new() { Kind = QuestPartKind.Building, TargetId = buildingId, Count = level };
        public static QuestPart Floor(int floor) => new() { Kind = QuestPartKind.TowerFloor, Count = floor };

        /// <summary>It came to a quest that players had begun already: whoever had, has done it.</summary>
        internal QuestPart AddedIn(int plan) { Since = plan; return this; }
    }
}
