using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Who gives each quest, and where: a building of the town by its id (see TownCatalog), or the fire in the woods. It is written together with the
    /// texts of the story. A quest that is not in the list has nobody's name on its card and belongs to the fire.
    /// </summary>
    internal static class StoryGivers
    {
        public const string Fire = "fire";

        public static readonly Dictionary<string, (string giver, string place)> Quests = new()
        {
        };

        public static (string giver, string place) Of(string questId) => Quests.TryGetValue(questId, out var found) ? found : ("", Fire);
    }
}
