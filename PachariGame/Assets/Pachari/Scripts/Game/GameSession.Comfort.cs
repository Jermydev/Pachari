using System;
using System.Linq;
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

        /// <summary>The last sales, which can be bought back.</summary>
        public SoldLately SoldLately { get; } = new();

        /// <summary>True when the bank can hold this, without looking at automatic selling.</summary>
        public bool HasRoomFor(string itemId) => Inventory.Count(itemId) > 0 || !Inventory.IsFull;

        /// <summary>Gets this many of a sale back for exactly the gold they brought. False changes nothing.</summary>
        public bool BuyBack(Sale sale, long amount)
        {
            if (sale == null || amount <= 0 || !SoldLately.All.Contains(sale) || !HasRoomFor(sale.itemId)) return false;
            amount = Math.Min(amount, sale.amount);
            long price = SoldLately.PriceOf(sale, amount);
            if (!TakeGold(price)) return false;
            Inventory.AddSilently(sale.itemId, amount); // not a find, and never sold again on arrival
            Stats.TakeBack(GameStats.GoldEarned, price); // selling and buying back in a circle earns nothing
            SoldLately.Take(sale, amount);
            Traded?.Invoke();
            return true;
        }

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
            SoldLately.Restore(data.soldLately, KnownNow);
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
            data.soldLately = SoldLately.Save();
        }
    }
}
