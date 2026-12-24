using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The main story: twelve acts in three parts, each with its own file. It stops the player on purpose: the next quest opens only
    /// when the one before is handed in, and the two or three quests of a stop ask for different skills, so nobody gets through with one alone. The levels asked for rise like stairs, never more than five above what was asked before, and in one skill never more than eight,
    /// or the next thing that skill has (StoryStepTests). What goods are made from is prepared as well: where a stop would ask for a level
    /// behind its goods far above that, an earlier one asks for the skill itself. Old quests keep their ids, so a save finds its place again.
    /// Who changes the goods of a quest notes the old ones in StoryBefore, who adds something marks it with AddedIn, and both count StoryPlan up.
    /// </summary>
    internal static class StoryQuests
    {
        public static IReadOnlyList<QuestDefinition> Build()
        {
            var book = new StoryBook();
            StoryPartOne.Add(book);
            StoryPartTwo.Add(book);
            StoryPartThree.Add(book);
            return book.Quests;
        }
    }
}
