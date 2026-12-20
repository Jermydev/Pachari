using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The comfort features of a profile: each keeps its own state, this only ties them to the session.</summary>
    public partial class GameSession
    {
        /// <summary>"Stop after" an amount or at a level.</summary>
        public WorkGoals WorkGoals { get; private set; }

        private void WireComfort()
        {
            WorkGoals = new WorkGoals(Skills);
            Runner.Goals = WorkGoals;
            Combat.Goals = WorkGoals;
            Runner.CurrentChanged += action => { if (action != null) WorkGoals.Started(action.Id); };
        }

        private void RestoreComfort(SaveData data) => WorkGoals.Restore(data.workGoals);

        private void SaveComfort(SaveData data) => data.workGoals = WorkGoals.Save();
    }
}
