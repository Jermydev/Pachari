using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>What a player's own books say about a trade.</summary>
    public enum TradeOutcome
    {
        /// <summary>It was not theirs to decide, or they no longer remember. Never the same as "no".</summary>
        Unknown,
        Finished,
        DidNotFinish,
    }

    /// <summary>
    /// In a player's profile: a trade they accepted and were cut off from. What they offered is out of their hands until they
    /// hear how it ended. Meanwhile they trade on with others.
    /// </summary>
    [Serializable]
    public sealed class HeldTrade
    {
        public string id, host, get, hostName, partner;
        public long gold, fee, utcTicks;
        public List<ItemCountEntry> items = new();
        public HeldWait wait = new();
    }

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
        private bool bankMoved;

        /// <summary>Raised when what the vault holds changes.</summary>
        public event Action Changed;
        /// <summary>A trade finished for this player: what they received. One event for everything that counts trades or found items.</summary>
        public event Action<TradeOffer> TradeFinished;

        private const int FinishedKept = 300;
        private readonly List<string> finishedOrder = new();
        private readonly HashSet<string> finished = new(StringComparer.Ordinal);

        /// <summary>The accepted trade whose end this player has not heard (set at accepting, cleared when it ends).</summary>
        public string PendingId { get; private set; } = "";
        public string PendingHost { get; private set; } = "";
        public string PendingGet { get; private set; } = "";
        /// <summary>The names to tell the player: who knows how it ended, and who it was with.</summary>
        public string PendingHostName { get; private set; } = "";
        public string PendingPartner { get; private set; } = "";
        public DateTime PendingSince { get; private set; }
        /// <summary>How long the goods have waited for the one who knows.</summary>
        public HeldWait PendingWait { get; private set; } = new();
        public bool HasPending => PendingId.Length > 0;

        /// <summary>Marks the offer as accepted: from now on, quitting does not give the goods back until the host says the trade did not happen.</summary>
        public void SetPending(string tradeId, string hostId, string get, string hostName = "", string partner = "")
        {
            PendingId = tradeId ?? ""; PendingHost = hostId ?? ""; PendingGet = get ?? ""; PendingSince = DateTime.UtcNow;
            PendingHostName = hostName ?? ""; PendingPartner = partner ?? ""; PendingWait = new HeldWait();
        }

        /// <summary>So many cut off trades can wait at once. Nobody comes near it who does not break the line on purpose.</summary>
        public const int MostSetAside = 8;
        private readonly List<HeldTrade> aside = new();
        /// <summary>Accepted trades without an answer that made room for newer ones.</summary>
        public IReadOnlyList<HeldTrade> Aside => aside;
        public bool HasRoomForTrade => !HasPending || aside.Count < MostSetAside;

        /// <summary>A new trade begins: one that still has no answer moves over, with all that belongs to it.</summary>
        public bool SetAside()
        {
            if (!HasPending) return true;
            if (!HasRoomForTrade) return false;
            var held = new HeldTrade
            {
                id = PendingId, host = PendingHost, get = PendingGet, hostName = PendingHostName, partner = PendingPartner,
                gold = OfferedGold, fee = FeeGold, utcTicks = PendingSince.Ticks, wait = PendingWait,
            };
            foreach (var pair in offered) held.items.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            aside.Add(held);
            offered.Clear();
            OfferedGold = FeeGold = 0;
            ClearPending();
            Changed?.Invoke();
            return true;
        }

        /// <summary>It is known now how a trade that was set aside ended: the player receives their part, or everything goes back.</summary>
        public bool ResolveAside(string tradeId, bool happened)
        {
            var held = aside.Find(h => h.id == tradeId);
            if (held == null) return false;
            aside.Remove(held);
            TradeOffer received = null;
            if (happened)
            {
                if (!TradeRules.TryParse(held.get, out received)) received = new TradeOffer();
                Receive(received);
            }
            else
            {
                if (held.gold + held.fee > 0) session.GiveGold(held.gold + held.fee);
                foreach (var item in held.items) GiveBack(item.id, item.count);
            }
            Changed?.Invoke();
            if (received != null) TradeFinished?.Invoke(received);
            return true;
        }

        private void Receive(TradeOffer received)
        {
            if (received.Gold > 0) session.GiveGold(received.Gold);
            foreach (var pair in received.Items) GiveBack(pair.Key, pair.Value);
        }

        public void ClearPending()
        {
            PendingId = PendingHost = PendingGet = PendingHostName = PendingPartner = "";
            PendingWait = new HeldWait();
        }

        // ---- The host's books ----

        private long lastNumber, forgotten;

        /// <summary>
        /// A name for a new trade this profile decides: "t", the profile, a rising number, and something random, because a
        /// trade that was never finished is not saved and its number may come again after a crash.
        /// </summary>
        public string NewTradeId() => $"t{session.ProfileId}-{++lastNumber}-{Guid.NewGuid().ToString("N").Substring(0, 8)}";

        /// <summary>Whether this profile is the one that decided (or would have decided) the trade.</summary>
        public bool DecidedHere(string tradeId) => tradeId != null && tradeId.StartsWith("t" + session.ProfileId + "-", StringComparison.Ordinal);

        private static long NumberOf(string tradeId)
        {
            var parts = tradeId.Split('-');
            return parts.Length == 3 && long.TryParse(parts[1], out long number) ? number : 0;
        }

        /// <summary>Host side: this trade was decided, so a cut-off player can be told it happened.</summary>
        public void MarkFinished(string tradeId)
        {
            if (string.IsNullOrEmpty(tradeId) || !finished.Add(tradeId)) return;
            finishedOrder.Add(tradeId);
            while (finishedOrder.Count > FinishedKept)
            {
                forgotten = Math.Max(forgotten, NumberOf(finishedOrder[0]));
                finished.Remove(finishedOrder[0]);
                finishedOrder.RemoveAt(0);
            }
        }

        /// <summary>The trade could not be written down after all, so it was not decided.</summary>
        public void UnmarkFinished(string tradeId)
        {
            if (finished.Remove(tradeId ?? "")) finishedOrder.Remove(tradeId);
        }

        public bool IsFinished(string tradeId) => finished.Contains(tradeId ?? "");

        /// <summary>How a trade ended, as far as this profile can know. A trade still open counts as not finished.</summary>
        public TradeOutcome OutcomeOf(string tradeId) =>
            IsFinished(tradeId) ? TradeOutcome.Finished
            : DecidedHere(tradeId) && NumberOf(tradeId) > forgotten ? TradeOutcome.DidNotFinish
            : TradeOutcome.Unknown;

        /// <summary>The host said how a trade this player had accepted ended: it happened (they receive) or it did not (everything goes back).</summary>
        public void ResolvePending(bool happened)
        {
            if (!HasPending) return;
            var get = new TradeOffer();
            if (happened) TradeRules.TryParse(PendingGet, out get);
            if (happened) Complete(get ?? new TradeOffer()); else ReturnAll();
            ClearPending();
        }

        public TradeVault(GameSession session)
        {
            this.session = session;
            session.Inventory.Changed += (_, _) => bankMoved = true;
            session.Inventory.CapacityChanged += () => bankMoved = true;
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
            ClearPending();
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
            if (received != null) Receive(received);
            ClearPending();
            Changed?.Invoke();
            if (received != null) TradeFinished?.Invoke(received);
            return fee;
        }

        /// <summary>Back to the bank, or to the waiting list when the bank has no slot for it right now. Also used for raid supplies a camp did not take.</summary>
        internal void GiveBack(string itemId, long count)
        {
            if (count <= 0 || string.IsNullOrEmpty(itemId) || !session.BringUpToDate(ref itemId, ref count)) return;
            session.Statistics.RecordFound(itemId); // the bank takes it without a word, so nothing else notes a reward that had to wait
            if (!session.Inventory.AddSilently(itemId, count))
                waiting[itemId] = WaitingCount(itemId) + count;
        }

        /// <summary>
        /// Called every frame: brings in what waits once the bank has changed. Never in the moment of the change itself: a
        /// swap, a chest or a craft may just have freed that slot for its own result.
        /// </summary>
        internal void Tick()
        {
            if (!bankMoved) return;
            bankMoved = false;
            Deliver();
        }

        /// <summary>Moves waiting items into the bank as far as it has room.</summary>
        public void Deliver()
        {
            if (waiting.Count == 0) return;
            bool moved = false;
            foreach (var id in new List<string>(waiting.Keys))
                if (session.Inventory.AddSilently(id, waiting[id])) moved |= waiting.Remove(id);
            if (moved) Changed?.Invoke();
        }

        // ---- Saving ----

        /// <summary>Everything the vault holds goes in the save as plain items and gold: it is all given back when the profile opens.</summary>
        public void Save(SaveData data)
        {
            // An accepted trade keeps its goods held (the host may have finished it); anything else goes back on loading.
            var all = new Dictionary<string, long>(waiting, StringComparer.Ordinal);
            data.tradeHeldItems = new List<ItemCountEntry>();
            data.tradePendingItems = new List<ItemCountEntry>();
            data.tradePendingId = data.tradePendingHost = data.tradePendingGet = data.tradePendingHostName = data.tradePendingPartner = "";
            data.tradeNumber = lastNumber;
            data.tradeForgotten = forgotten;
            data.tradePendingGold = data.tradePendingFee = data.tradePendingUtcTicks = 0;
            data.tradeHeldGold = 0;
            if (HasPending)
            {
                data.tradePendingId = PendingId; data.tradePendingHost = PendingHost; data.tradePendingGet = PendingGet;
                data.tradePendingHostName = PendingHostName; data.tradePendingPartner = PendingPartner;
                data.tradePendingWait = new HeldWait { days = PendingWait.days, day = PendingWait.day, open = PendingWait.open };
                data.tradePendingUtcTicks = PendingSince.Ticks;
                data.tradePendingGold = OfferedGold; data.tradePendingFee = FeeGold;
                foreach (var pair in offered) data.tradePendingItems.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            }
            else
            {
                foreach (var pair in offered) all[pair.Key] = (all.TryGetValue(pair.Key, out long n) ? n : 0) + pair.Value;
                data.tradeHeldGold = OfferedGold + FeeGold;
            }
            foreach (var pair in all) data.tradeHeldItems.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            data.tradesAside = new List<HeldTrade>();
            foreach (var h in aside) data.tradesAside.Add(Copy(h));
            data.tradeFinishedIds = new List<string>(finishedOrder);
        }

        private static HeldTrade Copy(HeldTrade h) => new()
        {
            id = h.id, host = h.host ?? "", get = h.get ?? "", hostName = h.hostName ?? "", partner = h.partner ?? "",
            gold = Math.Max(0, h.gold), fee = Math.Max(0, h.fee), utcTicks = h.utcTicks,
            items = (h.items ?? new List<ItemCountEntry>()).FindAll(i => !string.IsNullOrEmpty(i.id) && i.count > 0),
            wait = h.wait == null ? new HeldWait() : new HeldWait { days = h.wait.days, day = h.wait.day, open = h.wait.open },
        };

        /// <summary>
        /// Opening a profile that was closed in the middle of a trade: the things come back (to the bank, or to waiting if
        /// it is full). An accepted trade keeps its goods under their old names until it is known how it ended.
        /// </summary>
        public void Restore(SaveData data)
        {
            if (data?.tradeHeldItems != null)
                foreach (var entry in data.tradeHeldItems) GiveBack(entry.id, entry.count);
            if (data != null && data.tradeHeldGold > 0) session.GiveGold(data.tradeHeldGold);
            if (data != null) (lastNumber, forgotten) = (Math.Max(0, data.tradeNumber), Math.Max(0, data.tradeForgotten));
            if (data?.tradeFinishedIds != null) foreach (var id in data.tradeFinishedIds) MarkFinished(id);
            if (data?.tradesAside != null) foreach (var h in data.tradesAside) if (h != null && !string.IsNullOrEmpty(h.id)) aside.Add(Copy(h));
            if (data == null || string.IsNullOrEmpty(data.tradePendingId)) return;
            // Quit after accepting: hold the goods, and the trade's host says whether it finished.
            if (data.tradePendingItems != null)
                foreach (var entry in data.tradePendingItems)
                    if (!string.IsNullOrEmpty(entry.id) && entry.count > 0) offered[entry.id] = entry.count;
            OfferedGold = Math.Max(0, data.tradePendingGold);
            FeeGold = Math.Max(0, data.tradePendingFee);
            SetPending(data.tradePendingId, data.tradePendingHost, data.tradePendingGet, data.tradePendingHostName, data.tradePendingPartner);
            if (data.tradePendingWait != null) PendingWait = new HeldWait { days = data.tradePendingWait.days, day = data.tradePendingWait.day, open = data.tradePendingWait.open };
            if (data.tradePendingUtcTicks > 0) PendingSince = new DateTime(data.tradePendingUtcTicks, DateTimeKind.Utc);
        }
    }
}
