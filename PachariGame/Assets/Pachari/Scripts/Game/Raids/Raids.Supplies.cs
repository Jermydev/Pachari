using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Supplies in a fight, as the one who gives them.</summary>
    public sealed partial class Raids
    {
        private readonly List<RaidHeldGift> heldGifts = new();
        /// <summary>
        /// Gives to the camp from the player's own bank. The items leave it at once and are held, saved, until the host says
        /// how many it took; the rest comes back. That way a game that dies in between can neither double nor lose them.
        /// </summary>
        /// <param name="alsoInUse">The player said yes to giving the potions or arrows in their slot.</param>
        public bool Give(RaidBoss boss, string itemId, int count, bool alsoInUse = false)
        {
            if (session.Inventory.IsLocked(itemId)) { Told?.Invoke(TradeRules.LockedMessage(database.FindItem(itemId)?.DisplayName ?? "That item")); return false; }
            if (!alsoInUse && session.IsInUse(itemId)) return false;
            count = (int)Math.Min(Math.Min(count, RoomFor(boss, itemId)), session.Inventory.Count(itemId));
            if (count <= 0) return false;
            if (DecidesHere)
            {
                int taken = Accept(localId, new RaidGiftMessage { boss = boss.Id, item = itemId, count = count });
                return taken > 0 && session.Inventory.TryRemove(itemId, taken);
            }
            if (ClosedReason.Length > 0) { Told?.Invoke(ClosedReason); return false; }
            // One at a time, and only once the host has said which camp this is.
            if (IsGiving || string.IsNullOrEmpty(Board.camp) || !session.Inventory.TryRemove(itemId, count)) return false;
            var held = new RaidHeldGift
            {
                gift = random.Next(1, int.MaxValue), camp = Board.camp, host = NameOf(hostId), boss = boss.Id, item = itemId, count = count
            };
            heldGifts.Add(held);
            if (!SaveFirst()) // on the disk before the host hears of it, or not at all
            {
                heldGifts.Remove(held);
                session.Trade.GiveBack(itemId, count);
                Told?.Invoke("Your game could not be saved, so nothing was given. Check that your disk is not full.");
                Changed?.Invoke();
                return false;
            }
            TickHeldGifts(0);
            Changed?.Invoke();
            return true;
        }

        // Asks the camp a gift was for, again and again while it is there. Any other time the gift waits.
        private void TickHeldGifts(float deltaSeconds)
        {
            for (int i = heldGifts.Count - 1; i >= 0; i--)
            {
                var held = heldGifts[i];
                if (!DecidesHere && held.camp == Board.camp)
                {
                    if ((held.sinceAsked += deltaSeconds) < AskAgainSeconds || ClosedReason.Length > 0) continue;
                    held.sinceAsked = 0;
                    Send?.Invoke(hostId, "give", new RaidGiftMessage
                    {
                        gift = held.gift, camp = held.camp, giver = session.ProfileId, boss = held.boss, item = held.item, count = held.count
                    });
                    continue;
                }
                if (held.wait.Tick(deltaSeconds, LocalNow)) Changed?.Invoke();
                if (!held.wait.IsOver) continue;
                heldGifts.RemoveAt(i);
                session.Trade.GiveBack(held.item, held.count);
                Told?.Invoke($"{held.host} never took the {ItemName(held.item)} you gave, so it is back in your bank.");
                Settled?.Invoke();
                Changed?.Invoke();
            }
        }

        private string ItemName(string id) =>
            (database.FindItem(id) ?? (ReplacedItems.TryGet(id, out var now) ? database.FindItem(now.id) : null))?.DisplayName ?? id;

        /// <summary>The supplies on their way to camps that are not here now, for the player to read; empty when there are none.</summary>
        public string HeldText => string.Join("\n", heldGifts.Where(g => DecidesHere || g.camp != Board.camp).Select(g =>
            $"Held for {g.host}'s camp: {g.count:N0} {ItemName(g.item)}. The camp was gone before it answered. Meet {g.host} there again to settle it. " +
            $"Otherwise it comes back after {g.wait.DaysLeft} more day{(g.wait.DaysLeft == 1 ? "" : "s")} of play."));

        /// <summary>What is held for camps that have not answered.</summary>
        public IReadOnlyList<RaidHeldGift> HeldGifts => heldGifts;

        /// <summary>As a guest: the host took this many. The rest goes back to the bank.</summary>
        public void HearGave(RaidGiftMessage answer)
        {
            if (DecidesHere || answer == null) return;
            var gift = heldGifts.Find(g => g.gift == answer.gift && g.camp == answer.camp);
            if (gift == null) return;
            heldGifts.Remove(gift);
            int taken = Math.Clamp(answer.count, 0, gift.count);
            session.Trade.GiveBack(gift.item, gift.count - taken);
            Told?.Invoke(taken == 0 ? $"The camp has enough {ItemName(gift.item)}." : $"You gave {taken:N0} {ItemName(gift.item)} to the camp.");
            Settled?.Invoke();
            Changed?.Invoke();
        }
    }
}
