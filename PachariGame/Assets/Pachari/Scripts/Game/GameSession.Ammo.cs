using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The arrows of a new archer, where a new mage gets runes, and what a save from before them is told.</summary>
    public partial class GameSession
    {
        /// <summary>So many stone arrows or bolts come with the first bow or crossbow: about the first hour of fighting. A mage is given no runes: the first ones are carved or bought.</summary>
        public const int FirstArrows = 1500;
        private bool firstArrowsGiven, runeHintTold;

        /// <summary>The first staff or wand is in the hands and there is no rune for it. Once in a game, for <see cref="AmmoWords.FirstRunesHint"/>.</summary>
        public event Action RunesMissing;

        /// <summary>Told once to every archer from before the update.</summary>
        public const string ArrowsNote = "New: bows need arrows now, and crossbows need bolts. Without them you do only half the damage and can lose fights you used to win. Make them with Woodworking or buy the first ones in the Shop, and put them in the Ammo slot. Every shot takes one arrow now. So one craft makes a big bundle, and you have ten times as many arrows as before.";

        private void WireAmmo()
        {
            Combat.IsAskedFor = Quests.WantsArrows;
            Combat.TookWeapon = style => { if (style != "magic") GiveFirstArrows(); else if (NeedsRuneHint()) RunesMissing?.Invoke(); };
        }

        private void GiveFirstArrows()
        {
            if (firstArrowsGiven || skillDatabase?.FindItem(Equipment.GetItemId("ranged", EquipmentSlot.Tool)) is not { } bow) return;
            foreach (var ammo in skillDatabase.GearFor("ranged", EquipmentSlot.Ammo))
            {
                if (ammo.RequiredSkillLevel > 1 || !ammo.AmmoFitsWeapon(bow)) continue;
                firstArrowsGiven = true;
                Inventory.PutBack(ammo.Id, FirstArrows); // also into a full bank
                Statistics.RecordFound(ammo.Id);
                if (string.IsNullOrEmpty(Equipment.GetItemId("ranged", EquipmentSlot.Ammo))) Equipment.TryEquip("ranged", EquipmentSlot.Ammo, ammo, Inventory);
                return;
            }
        }

        // Asked with every staff and wand, and answered with yes only for the first one.
        private bool NeedsRuneHint()
        {
            if (runeHintTold || string.IsNullOrEmpty(Equipment.GetItemId("magic", EquipmentSlot.Tool))) return false;
            runeHintTold = true;
            return !skillDatabase.GearFor("magic", EquipmentSlot.Ammo).Any(i => i.IsRune && Skills.GetLevel("magic") >= i.RequiredSkillLevel && Inventory.Count(i.Id) > 0);
        }

        // Before the fight is restored: the time away from before the update is paid as it was played. The runes came one version after the arrows, so each has marks of its own.
        private void RestoreAmmo(SaveData data)
        {
            RestoreArrows(data);
            runeHintTold = data.runeHintTold;
            if (data.runeRuleTold) return;
            bool wasMage = Skills.GetXp("magic") > 0;
            runeHintTold |= wasMage; // the note says it as well
            Combat.OldRuneRule = data.lastSavedUtcTicks > 0;
            if (wasMage) { LoadNotes.Add(AmmoWords.RunesNote); return; }
            if (NeedsRuneHint()) LoadNotes.Add(AmmoWords.FirstRunesHint); // a staff that no spell was cast with is in the hands already
        }

        private void RestoreArrows(SaveData data)
        {
            firstArrowsGiven = data.firstArrowsGiven;
            if (data.arrowRuleTold) return;
            bool wasArcher = Skills.GetXp("ranged") > 0;
            firstArrowsGiven |= wasArcher; // whoever shot before has had a first bow
            Combat.OldArrowRule = data.lastSavedUtcTicks > 0;
            if (wasArcher) LoadNotes.Add(ArrowsNote);
            else GiveFirstArrows(); // a bow that was never shot is in the hands already
        }
    }

    /// <summary>
    /// One arrow was good for several shots before version 35. Now every shot takes one, and all numbers of arrows and bolts in the game are ten times as high: what a
    /// craft makes, what quests, raids, the town and upgrades ask for, and through this everything a save holds. Done once: the save says so itself.
    /// </summary>
    internal static class ArrowCount
    {
        public const int Times = 10;

        public static void TenOfEach(SaveData data, SkillDatabase database)
        {
            if (data == null || database == null || data.arrowsAreShots) return;
            data.arrowsAreShots = true;
            bool Is(string id) => database.FindItem(ReplacedItems.NameNow(id ?? ""))?.IsAmmo == true;
            long Ten(long count) => count > long.MaxValue / Times ? long.MaxValue : count * Times;
            int TenOf(int count) => (int)Math.Min(int.MaxValue, Ten(count));
            void Items(List<ItemCountEntry> list)
            {
                for (int i = 0; i < (list?.Count ?? 0); i++)
                    if (Is(list[i].id)) list[i] = new ItemCountEntry { id = list[i].id, count = Ten(list[i].count) };
            }
            string Offer(string text)
            {
                if (string.IsNullOrEmpty(text) || !TradeRules.TryParse(text, out var offer)) return text;
                foreach (string id in offer.Items.Keys.Where(Is).ToList()) offer.Items[id] = Math.Min(TradeRules.MaxCount, Ten(offer.Items[id]));
                return offer.ToString();
            }

            Items(data.items);
            Items(data.pendingCombatLoot);
            // Trades: what is held here, and what the other side promised.
            Items(data.tradeHeldItems);
            Items(data.tradePendingItems);
            data.tradePendingGet = Offer(data.tradePendingGet);
            foreach (var trade in data.tradesAside ?? new List<HeldTrade>())
                if (trade != null) { Items(trade.items); trade.get = Offer(trade.get); }
            // Supplies of the raids, and gifts on their way.
            foreach (var line in (data.raidStock ?? new List<RaidStockLine>()).Concat(data.raidInUse?.stock ?? new List<RaidStockLine>()))
                if (line != null && Is(line.item)) line.count = TenOf(line.count);
            foreach (var line in (data.raidGifts ?? new List<RaidGiftLine>()).Concat(data.raidInUse?.gifts ?? new List<RaidGiftLine>()))
                if (line != null && Is(line.item)) line.count = TenOf(line.count);
            foreach (var gift in data.raidHeldGifts ?? new List<RaidHeldGift>()) if (gift != null && Is(gift.item)) gift.count = TenOf(gift.count);
            foreach (var gift in data.townHeldGifts ?? new List<TownHeldGift>()) if (gift != null && Is(gift.item)) gift.count = Ten(gift.count);
            foreach (var sale in data.soldLately ?? new List<Sale>()) if (sale != null && Is(sale.itemId)) sale.amount = Ten(sale.amount);
            // What was given to a building. A save that does not say how many it asked for then is read as a share anyway (TownState).
            for (int i = 0; i < (data.townDonations?.Count ?? 0); i++)
            {
                var gift = data.townDonations[i];
                if (gift.of <= 0 || gift.need < 0) continue;
                var needs = TownNeeds.For(gift.building, (data.town?.FirstOrDefault(b => b.id == gift.building).level ?? 0) + 1);
                if (gift.need >= needs.Count || !Is(needs[gift.need].ItemId)) continue;
                (gift.amount, gift.of, gift.guests) = (Ten(gift.amount), Ten(gift.of), Ten(gift.guests));
                data.townDonations[i] = gift;
            }
            foreach (var quest in data.quests ?? new List<QuestProgressEntry>())
                foreach (var part in quest?.parts ?? new List<QuestPartEntry>())
                    if (part?.key != null && part.key.StartsWith("bring:", StringComparison.Ordinal) && Is(part.key.Substring(6))) part.count = TenOf(part.count);
            // "Stop after 100 arrows".
            foreach (var goal in data.workGoals ?? new List<WorkGoal>())
                if (goal is { amount: > 0 } && database.FindAction(goal.id)?.Item is { IsAmmo: true }) (goal.amount, goal.done) = (Ten(goal.amount), Ten(goal.done));
        }
    }
}
