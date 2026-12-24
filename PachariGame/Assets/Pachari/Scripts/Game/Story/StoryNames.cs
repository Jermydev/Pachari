using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// The one place that decides which name of a boss is shown. Two bosses are people of the story who are met late: until the player has beaten
    /// them, or the story has come to the quest that names them, everybody reads another name. Every name and every dungeon text asks here, each time.
    /// Every boss at the end of an act is only a dark outline without a name, moves or rule until its act begins (see IsHidden).
    /// </summary>
    public static class StoryNames
    {
        private static WeakReference<GameSession> player = new(null);

        /// <summary>The profile that is played: made or loaded last. Without one nothing is known.</summary>
        internal static void For(GameSession session) => player = new WeakReference<GameSession>(session);

        private static (string until, string quest) Hidden(string enemyId) => enemyId switch
        {
            "antler_saint" => ("The Black Rider", "quest.act3.antler_saint"),
            "hollow_sovereign" => ("The Lady of the House", "quest.act4.hollow-throne"),
            _ => default,
        };

        public const string Unknown = "???";
        // His picture and his moves say who he is, and that is only told directly before the fight with him.
        private const string ToldWithTheFight = "eclipse_queen";

        /// <summary>The boss of each act, and the step of the story from which on it is shown.</summary>
        private static readonly Dictionary<string, int> ShownFrom = Bosses();
        private static Dictionary<string, int> Bosses()
        {
            var story = StoryQuests.Build();
            return story.Where(q => (q.IsActFinal || q.Id == TownHallEndsActOne.After) && !string.IsNullOrEmpty(q.TargetEnemyId)).ToDictionary(q => q.TargetEnemyId,
                q => q.TargetEnemyId == ToldWithTheFight ? q.Opens : story.First(first => first.ActNumber == q.ActNumber).Opens, StringComparer.Ordinal);
        }

        /// <summary>
        /// The story has not come to this boss: it is "???" with a dark outline. Whoever has beaten it, or stands before it now, knows it. Level, weakness
        /// and what a fight needs are never hidden.
        /// </summary>
        public static bool IsHidden(string enemyId) => enemyId != null && ShownFrom.TryGetValue(enemyId, out int from) && player.TryGetTarget(out var session)
            && session.Quests.ToldStop < from && session.Combat.DefeatedCount(enemyId) == 0 && !IsFighting(session, enemyId);

        private static bool IsFighting(GameSession session, string enemyId) => session.Combat.CurrentEnemy?.Id == enemyId
            || session.Raids?.IsFighting == true && session.Raids.Fighter?.Boss.Dungeon?.Waves.Any(w => w?.Enemy?.Id == enemyId) == true;

        /// <summary>The picture as this player may see it.</summary>
        internal static Texture2D Picture(string enemyId, Texture2D picture) => picture != null && IsHidden(enemyId) ? DarkPictures.Of(picture) : picture;

        /// <summary>The name as this player may read it.</summary>
        public static string Of(string enemyId, string name) => IsHidden(enemyId) ? Unknown : Hidden(enemyId) is { until: { } until, quest: { } quest } && !Knows(enemyId, quest) ? until : name;

        private static readonly string[] WithTwoNames = { "antler_saint", "hollow_sovereign" };

        /// <summary>Which of them this player knows, for lists that are built once: when this changes, the names in them are old.</summary>
        public static int Known => WithTwoNames.Select((id, i) => Knows(id, Hidden(id).quest) ? 1 << i : 0).Sum() + (ShownFrom.Keys.Count(id => !IsHidden(id)) << WithTwoNames.Length);

        /// <summary>This player may read the real name of this boss. True for all that have only one.</summary>
        public static bool IsNamed(string enemyId) => Hidden(enemyId).quest is not { } quest || Knows(enemyId, quest);

        private static bool Knows(string enemyId, string quest) =>
            player.TryGetTarget(out var session) && (session.Combat.DefeatedCount(enemyId) > 0 || session.Quests.HasComeTo(quest));
    }
}
