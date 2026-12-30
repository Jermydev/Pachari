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

        // The upgrades that could be bought when the player last looked at the shop: those are no news any more.
        private readonly System.Collections.Generic.HashSet<string> shopSeen = new();

        /// <summary>The player looks at the shop now.</summary>
        public void LookAtShop() => shopSeen.UnionWith(GoldUses.Ready(this, skillDatabase).Select(u => u.Id));

        /// <summary>Whether this upgrade could be bought already when the player last looked at the shop.</summary>
        public bool SawInShop(string upgradeId) => shopSeen.Contains(upgradeId);

        /// <summary>Upgrades that can be bought since the last look at the shop, for skills the player trains.</summary>
        public int ShopNews => GoldUses.Ready(this, skillDatabase).Count(u => !shopSeen.Contains(u.Id) && (u.IsForEverything || Trains(u.SkillId)));

        private bool Trains(string skillId) => skillId == ActiveSkillId || Skills.GetLevel(skillId) > 1;

        /// <summary>What was earned on each of the last days, for the charts.</summary>
        public ProgressLog Progress { get; private set; }
        private const float ProgressEvery = 5f;
        private float progressClock;

        private void TickComfort(float deltaSeconds)
        {
            progressClock += deltaSeconds;
            if (progressClock < ProgressEvery) return;
            progressClock = 0;
            Progress.Look(DateTime.Now);
        }

        /// <summary>A midnight passes while away: the bounties change, and the charts begin a new day. The camp's tasks have their own midnight.</summary>
        private void NewDayAway(DateTime day)
        {
            if (day.Kind == DateTimeKind.Utc) { Goals.NewDayAway(day); return; }
            Progress.Look(day);
            Bounties.NewDayAway(day);
        }

        private void WireComfort()
        {
            Progress = new ProgressLog(skillDatabase != null ? skillDatabase.Skills.Where(s => s != null).Select(s => s.Id) : Enumerable.Empty<string>(),
                Skills.GetXp, () => Stats.Get(GameStats.GoldEarned), () => Statistics.PlaytimeSeconds);
            BankTabs = new BankTabs(Inventory);
            WorkGoals = new WorkGoals(Skills);
            Runner.Goals = WorkGoals;
            Combat.Goals = WorkGoals;
            Runner.CurrentChanged += action => { if (action != null) WorkGoals.Started(action.Id); };
        }

        private void RestoreComfort(SaveData data)
        {
            WorkGoals.Restore(data.workGoals);
            // "Stop at Woodworking 50" on a staff would never end any more: its skill is another one now.
            foreach (var goal in WorkGoals.All)
                if (goal.IsLevel && skillDatabase?.FindAction(goal.id)?.Skill is { } trained) goal.skill = trained.Id;
            BankTabs.Restore(data.bankTabs, KnownNow);
            SoldLately.Restore(data.soldLately, KnownNow);
            shopSeen.Clear();
            if (data.shopSeenKept) shopSeen.UnionWith(data.shopSeenIds ?? new());
            else LookAtShop(); // an older save: only what comes from now on is new
            Progress.Restore(data.progress, data.lastSavedUtcTicks > 0 ? data.LastSavedUtc.ToLocalTime() : DateTime.Now);
        }

        // What an item from an older save is called now; null for one that was sold for good. One from a later game keeps its id (IsFromLater).
        private string KnownNow(string itemId)
        {
            string now = ReplacedItems.NameNow(itemId);
            return skillDatabase == null || skillDatabase.FindItem(now) != null || IsFromLater(now) ? now : null;
        }

        private void SaveComfort(SaveData data)
        {
            data.workGoals = WorkGoals.Save();
            data.bankTabs = BankTabs.Save();
            data.soldLately = SoldLately.Save();
            data.shopSeenKept = true;
            data.shopSeenIds = shopSeen.Where(id => !Tools.Owns(id)).ToList();
            Progress.Look(DateTime.Now);
            data.progress = Progress.Save();
        }
    }
}
