using System;

namespace Pachari.Game
{
    /// <summary>
    /// More XP for doing the same skill together: for every campmate who does the same gathering or crafting skill at the same
    /// moment both get <see cref="TogetherXpPercent"/>% more, at most <see cref="MostTogetherXpPercent"/>%. It goes by what the
    /// campmates do now, so it starts and ends with them. Nobody is there while the game is closed, so nothing counts then.
    /// </summary>
    public sealed partial class CampTraining
    {
        public const int TogetherXpPercent = 5;
        public const int MostTogetherXpPercent = 15;

        /// <summary>How many campmates do this skill now.</summary>
        public int WorkingTogether(string skillId) => training.TryGetValue(skillId ?? "", out var levels) ? levels.Count : 0;

        public int XpBonusFor(string skillId) => XpForFriends(WorkingTogether(skillId));

        public static int XpForFriends(int friends) => Math.Min(MostTogetherXpPercent, Math.Max(0, friends) * TogetherXpPercent);
    }
}
