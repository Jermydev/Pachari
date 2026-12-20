using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The comfort features of a profile: each keeps its own state, this only ties them to the session.</summary>
    public partial class GameSession
    {
        /// <summary>"Stop after" an amount or at a level.</summary>
        public WorkGoals WorkGoals { get; private set; }

        /// <summary>The player's own bank tabs.</summary>
        public BankTabs BankTabs { get; private set; }

        private void WireComfort()
        {
            BankTabs = new BankTabs(Inventory);
            WorkGoals = new WorkGoals(Skills);
            Runner.Goals = WorkGoals;
            Combat.Goals = WorkGoals;
            Runner.CurrentChanged += action => { if (action != null) WorkGoals.Started(action.Id); };
        }

        private void RestoreComfort(SaveData data)
        {
            WorkGoals.Restore(data.workGoals);
            BankTabs.Restore(data.bankTabs, KnownNow);
        }

        // What an item from an older save is called now; null for one the game no longer has.
        private string KnownNow(string itemId)
        {
            string now = ReplacedItems.NameNow(itemId);
            return skillDatabase == null || skillDatabase.FindItem(now) != null ? now : null;
        }

        private void SaveComfort(SaveData data)
        {
            data.workGoals = WorkGoals.Save();
            data.bankTabs = BankTabs.Save();
        }
    }
}
