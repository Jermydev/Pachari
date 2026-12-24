using System;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// Developer tools: to the beginning of any act, forward or back, and through the story one quest at a time. All that hangs on the story follows: the
    /// pages, the people, what an act gives once, achievements, titles and trophies. Items, gold, skills, companions and the town stay as they are.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>One behind the last act: everything is done.</summary>
        public static int EndOfTheStory => QuestJournal.LastActNumber + 1;

        /// <summary>As in a new game: nothing done and nothing read.</summary>
        public void ResetStory() => GoToAct(1);

        /// <summary>To the beginning of an act. What lies before it is done without its rewards, what comes after is not done.</summary>
        public void GoToAct(int act)
        {
            act = Math.Clamp(act, 1, EndOfTheStory);
            Quests.PutAtAct(act);
            Fire.PutAtAct(act);
            People.PutAtAct(act);
            Companions.FollowActOne(Quests.IsActFinished(1));
            if (Quests.GetProgress(LastAct.Finale) == null) Combat.Records.Remove(LastAct.DungeonOpenRecord);
            Achievements.FollowTheStory();
            Titles.FollowTheStory();
            Trophies.FollowTheStory();
            Quests.GoOnFromHere();
        }

        /// <summary>Finishes the quest of now with its rewards, and the story goes on as in the game. The Town Hall of the last quest of act 1 stands then, as the story tells.</summary>
        public bool FinishQuestNow()
        {
            bool isTownHall = Quests.Current?.Id == TownHallEndsActOne.QuestId;
            if (!Quests.FinishNow()) return false;
            if (isTownHall && Town.GetLevel(TownConditions.Hall) < 1) Town.SetLevel(TownConditions.Hall, 1);
            return true;
        }
    }
}
