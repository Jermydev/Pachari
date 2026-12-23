using System;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The one place that decides which name of a boss is shown. Two bosses are people of the story who are met late: until the player has beaten
    /// them, or the story has come to the quest that names them, everybody reads another name. Every name and every dungeon text asks here, each time.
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

        /// <summary>The name as this player may read it.</summary>
        public static string Of(string enemyId, string name) => Hidden(enemyId) is { until: { } until, quest: { } quest } && !Knows(enemyId, quest) ? until : name;

        private static readonly string[] WithTwoNames = { "antler_saint", "hollow_sovereign" };

        /// <summary>Which of them this player knows, for lists that are built once: when this changes, the names in them are old.</summary>
        public static int Known => WithTwoNames.Select((id, i) => Knows(id, Hidden(id).quest) ? 1 << i : 0).Sum();

        /// <summary>This player may read the real name of this boss. True for all that have only one.</summary>
        public static bool IsNamed(string enemyId) => Hidden(enemyId).quest is not { } quest || Knows(enemyId, quest);

        private static bool Knows(string enemyId, string quest) =>
            player.TryGetTarget(out var session) && (session.Combat.DefeatedCount(enemyId) > 0 || session.Quests.HasComeTo(quest));
    }
}
