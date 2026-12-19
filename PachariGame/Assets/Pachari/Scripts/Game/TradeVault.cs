using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// Where a player's things wait while they are in a trade, so they cannot be spent, sold or offered twice.
    ///
    /// Offered items and gold leave the bank for the vault as soon as they are put in the offer, and the fee
    /// is set aside when the player accepts. A finished trade empties the vault into the other player's
    /// hands. A cancelled one, or anyone dropping out, puts everything back. Items that cannot go back or
    /// arrive because the bank has no free slot wait in <see cref="Waiting"/> until there is one, so nothing is
    /// ever thrown away. The vault is saved with the profile: a crash in the middle of a trade gives the things back
    /// the next time the profile opens. Items and gold are only ever moved, never made, apart from the fee, which
    /// is gold that leaves the game.
    /// </summary>
    public sealed class TradeVault
    {
        private readonly GameSession session;
        private readonly Dictionary<string, long> offered = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> waiting = new(StringComparer.Ordinal);
        private bool delivering;

        /// <summary>Raised when what the vault holds changes.</summary>
        public event Action Changed;

        public TradeVault(GameSession session)
        {
            this.session = session;
            session.Inventory.Changed += OnBankChanged;
        }

        public long OfferedGold { get; private set; }
        public long FeeGold { get; private set; }
        public long OfferedCount(string itemId) => offered.TryGetValue(itemId ?? "", out long n) ? n : 0;
        public long WaitingCount(string itemId) => waiting.TryGetValue(itemId ?? "", out long n) ? n : 0;
        public IReadOnlyDictionary<string, long> Waiting => waiting;
        public IReadOnlyDictionary<string, long> OfferedItems => offered;
        public bool HasWaiting => waiting.Count > 0;

        // ---- Setting the offer ----

        /// <summary>
        /// Makes the vault hold exactly this many of an item for the offer, taking from or returning to the bank.
        /// False (nothing changes) if the bank does not have enough.
        /// </summary>
        public bool SetItem(string itemId, long count)
        {
            if (string.IsNullOrEmpty(itemId) || count < 0) return false;
            long delta = count - OfferedCount(itemId);
            if (delta > 0)
            {
                if (!session.Inventory.TryRemove(itemId, delta)) return false;
                offered[itemId] = count;
            }
            else if (delta < 0)
            {
                if (count == 0) offered.Remove(itemId); else offered[itemId] = count;
                GiveBack(itemId, -delta);
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Makes the vault hold exactly this much gold for the offer.</summary>
        public bool SetGold(long gold)
        {
            if (gold < 0) return false;
            long delta = gold - OfferedGold;
            if (delta > 0 && !session.TakeGold(delta)) return false;
            if (delta < 0) session.GiveGold(-delta);
            OfferedGold = gold;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sets aside the fee. False if the player has too little gold; any fee already set aside is kept.</summary>
        public bool SetFee(long fee)
        {
            if (fee < 0) return false;
            long delta = fee - FeeGold;
            if (delta > 0 && !session.TakeGold(delta)) return false;
            if (delta < 0) session.GiveGold(-delta);
            FeeGold = fee;
            Changed?.Invoke();
            return true;
        }

        // ---- Ending a trade ----

        /// <summary>The trade is off: the fee, the gold and the items all go back.</summary>
        public void ReturnAll()
        {
            if (FeeGold > 0) { session.GiveGold(FeeGold); FeeGold = 0; }
            if (OfferedGold > 0) { session.GiveGold(OfferedGold); OfferedGold = 0; }
            var items = new List<KeyValuePair<string, long>>(offered);
            offered.Clear();
            foreach (var pair in items) GiveBack(pair.Key, pair.Value);
            Changed?.Invoke();
        }

        /// <summary>
        /// The trade is done: what was offered is gone (the other player has it), the fee is paid, and the player
        /// receives the other side's offer. Returns the fee that was paid.
        /// </summary>
        public long Complete(TradeOffer received)
        {
            long fee = FeeGold;
            FeeGold = 0;
            OfferedGold = 0;
            offered.Clear();
            if (received != null)
            {
                if (received.Gold > 0) session.GiveGold(received.Gold);
                foreach (var pair in received.Items) GiveBack(pair.Key, pair.Value);
            }
            session.RecordTrade(received);
            Changed?.Invoke();
            return fee;
        }

        // Back to the bank, or to the waiting list when the bank has no slot for it right now.
        private void GiveBack(string itemId, long count)
        {
            if (count <= 0) return;
            if (!session.Inventory.AddSilently(itemId, count))
                waiting[itemId] = WaitingCount(itemId) + count;
        }

        private void OnBankChanged(string itemId, long count)
        {
            if (waiting.Count > 0) Deliver();
        }

        /// <summary>Moves waiting items into the bank as far as it has room.</summary>
        public void Deliver()
        {
            if (delivering || waiting.Count == 0) return;
            delivering = true;
            try
            {
                foreach (var id in new List<string>(waiting.Keys))
                    if (session.Inventory.AddSilently(id, waiting[id])) waiting.Remove(id);
            }
            finally { delivering = false; }
            Changed?.Invoke();
        }

        // ---- Saving ----

        /// <summary>Everything the vault holds goes in the save as plain items and gold: it is all given back when the profile opens.</summary>
        public void Save(SaveData data)
        {
            var all = new Dictionary<string, long>(waiting, StringComparer.Ordinal);
            foreach (var pair in offered) all[pair.Key] = (all.TryGetValue(pair.Key, out long n) ? n : 0) + pair.Value;
            data.tradeHeldItems = new List<ItemCountEntry>();
            foreach (var pair in all) data.tradeHeldItems.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            data.tradeHeldGold = OfferedGold + FeeGold;
        }

        /// <summary>
        /// Opening a profile that was closed in the middle of a trade: the things come back (to the bank, or to waiting if
        /// it is full). Retired or unknown items are passed in by the caller, who decides what they become.
        /// </summary>
        public void Restore(SaveData data, Func<string, bool> isKnown)
        {
            if (data?.tradeHeldItems != null)
                foreach (var entry in data.tradeHeldItems)
                    if (!string.IsNullOrEmpty(entry.id) && entry.count > 0 && (isKnown == null || isKnown(entry.id))) GiveBack(entry.id, entry.count);
            if (data != null && data.tradeHeldGold > 0) session.GiveGold(data.tradeHeldGold);
        }
    }
}
