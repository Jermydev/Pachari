using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The nights at the fire, none, one or two in an act: each waits once the quest afterQuestId is claimed. The portraits are names of pictures
    /// in Faces, up to three with commas between them. {name} in the text is the player's name (see <see cref="StoryName"/>).
    /// </summary>
    public static class FireScenes
    {
        public static IReadOnlyList<(int act, string afterQuestId, string title, string portraits, string text)> All { get; } = new[]
        {
            (1, "quest.cooking.first-supper", "DUMMY The First Night", "wren,bramble,ashe", "DUMMY The fire is small, but it is a fire.\n\n“Who are you?” asks Wren.\n\n“{name},” you say."),
            (2, "quest.act2.hot-meal", "DUMMY The Second Night", "ansel", "DUMMY Ansel puts a log on the fire.\n\n“It is late, {name},” he says."),
        };
    }
}
