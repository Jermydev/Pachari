using System;
using System.Collections.Generic;
using System.Text;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What one side puts into a trade: some gold and some items. Item ids are sorted so two offers can be compared.</summary>
    public sealed class TradeOffer
    {
        public long Gold;
        public readonly SortedDictionary<string, long> Items = new(StringComparer.Ordinal);

        public bool IsEmpty => Gold <= 0 && Items.Count == 0;

        public TradeOffer Copy()
        {
            var copy = new TradeOffer { Gold = Gold };
            foreach (var pair in Items) copy.Items[pair.Key] = pair.Value;
            return copy;
        }

        /// <summary>"250|iron_bar*10,coal*4": the gold, then the items. The same text on both sides means the same offer.</summary>
        public override string ToString()
        {
            var text = new StringBuilder();
            text.Append(Gold).Append('|');
            bool first = true;
            foreach (var pair in Items)
            {
                if (!first) text.Append(',');
                first = false;
                text.Append(pair.Key).Append('*').Append(pair.Value);
            }
            return text.ToString();
        }
    }

    /// <summary>The rules for trading between campmates: the fee, and what an offer may hold.</summary>
    public static class TradeRules
    {
        public const int MaxStacks = 8;
        public const long MaxGold = 10_000_000_000_000L;
        public const long MaxCount = 1_000_000_000L;

        /// <summary>
        /// The fee the receiver pays, as a percent of the base value of what they receive, by rarity. Only the rarities that
        /// items really have are here (a test checks it): Valuable, Rare and Trophy. Everything else, with no rarity or
        /// another label such as Chest, Junk or Bait, is Common.
        /// </summary>
        private static readonly Dictionary<string, int> FeeByRarity = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Common"] = 5, ["Valuable"] = 8, ["Rare"] = 12, ["Trophy"] = 12,
        };

        /// <summary>True if the player has locked this item in the bank. Locked items cannot be traded.</summary>
        public static Func<GameSession, string, bool> IsLocked = (session, itemId) => session != null && session.IsLocked(itemId);

        /// <summary>True if the player has locked this item. The one hook for locking; the town and the trade window ask it.</summary>
        public static bool IsItemLocked(GameSession session, string itemId) => IsLocked != null && IsLocked(session, itemId);

        /// <summary>The plain sentence the town and trade screens show for a locked item.</summary>
        public static string LockedMessage(string itemName) => $"{itemName} is locked. Unlock it in the Bank first.";

        /// <summary>The rarities that have a fee of their own.</summary>
        public static IEnumerable<string> FeeRarities => FeeByRarity.Keys;

        public static int FeePercent(ItemDefinition item) =>
            item != null && !string.IsNullOrEmpty(item.Rarity) && FeeByRarity.TryGetValue(item.Rarity, out int percent) ? percent : FeeByRarity["Common"];

        /// <summary>
        /// Uncommon, rare and legendary gear has a fixed fee for each piece instead, so it can be given to a friend but never
        /// cheaply. The gold leaves the game, so passing gear around makes nobody rich. 0 for everything else.
        /// </summary>
        public static long FixedFee(ItemDefinition item) => item?.GearRarity switch
        {
            GearRarity.Uncommon => 100_000, GearRarity.Rare => 1_500_000, GearRarity.Legendary => 15_000_000, _ => 0,
        };

        /// <summary>
        /// What the receiver pays for these items: the fee on each stack's base value added up, rounded to the
        /// nearest gold, and at least 1 gold when any item is received. Gold carries no fee.
        /// </summary>
        public static long Fee(IEnumerable<KeyValuePair<string, long>> items, SkillDatabase database)
        {
            double fee = 0;
            bool any = false;
            foreach (var pair in items)
            {
                if (pair.Value <= 0) continue;
                any = true;
                var item = database?.FindItem(pair.Key);
                if (item == null) continue;
                long each = FixedFee(item);
                fee += each > 0 ? (double)each * pair.Value : (double)item.BaseValue * pair.Value * FeePercent(item) / 100.0;
            }
            if (!any) return 0;
            return Math.Max(1, (long)Math.Round(fee, MidpointRounding.AwayFromZero));
        }

        // ---- Strong potions for a friend who cannot brew them ----

        /// <summary>Who cannot brew a strong health potion pays the friend who gives it at least this percent of the shop price.</summary>
        public const int FriendPercent = 70;

        /// <summary>A health potion that the shop sells only to people who could brew it: a friend who cannot has to pay for it, so nobody skips Alchemy.</summary>
        public static bool IsOnlyForBrewers(SkillDatabase database, ItemDefinition item, int alchemyOfReceiver) =>
            PotionPlaces.BrewLevel(database, item) is var level && level >= GameSession.PotionsForAll && alchemyOfReceiver < level;

        /// <summary>The least gold for these items from somebody with this level in Alchemy; 0 when they may be given away.</summary>
        public static long LeastGold(TradeOffer offer, int alchemyOfReceiver, SkillDatabase database)
        {
            long least = 0;
            foreach (var pair in offer.Items)
                if (database?.FindItem(pair.Key) is { } item && IsOnlyForBrewers(database, item, alchemyOfReceiver))
                    least += ((ShopCatalog.PotionPrice(database, item) ?? 0) * (long)FriendPercent + 99) / 100 * pair.Value;
            return least;
        }

        /// <summary>
        /// The gold that is still missing from an offer for the strong potions in the other one. Gold that the other side gives back in the same
        /// trade does not count as paid. Both games work it out from the same two offers and levels, so they always agree.
        /// </summary>
        public static long MissingGold(TradeOffer own, int ownAlchemy, TradeOffer other, int otherAlchemy, SkillDatabase database)
        {
            long least = LeastGold(other, ownAlchemy, database);
            if (least == 0) return 0;
            long comesBack = Math.Max(0, other.Gold - LeastGold(own, otherAlchemy, database));
            return Math.Max(0, least + comesBack - own.Gold);
        }

        /// <summary>"Grand Health Potions", or "these potions" when there are several kinds.</summary>
        public static string BrewersPotions(TradeOffer offer, int alchemyOfReceiver, SkillDatabase database)
        {
            var names = new List<string>();
            foreach (string id in offer.Items.Keys)
                if (database?.FindItem(id) is { } item && IsOnlyForBrewers(database, item, alchemyOfReceiver)) names.Add(item.DisplayName + "s");
            return names.Count == 1 ? names[0] : "these potions";
        }

        /// <summary>Reads "gold|id*count,id*count". False for anything out of range, repeated or badly formed.</summary>
        public static bool TryParse(string text, out TradeOffer offer)
        {
            offer = null;
            if (text == null) return false;
            int bar = text.IndexOf('|');
            if (bar < 0 || !long.TryParse(text.Substring(0, bar), out long gold) || gold < 0 || gold > MaxGold) return false;
            var parsed = new TradeOffer { Gold = gold };
            string list = text.Substring(bar + 1);
            if (list.Length > 0)
            {
                foreach (string part in list.Split(','))
                {
                    int star = part.IndexOf('*');
                    if (star <= 0 || star > 64) return false;
                    string id = part.Substring(0, star);
                    foreach (char c in id) if (!(char.IsLetterOrDigit(c) || c == '_' || c == '.')) return false;
                    if (!long.TryParse(part.Substring(star + 1), out long count) || count < 1 || count > MaxCount) return false;
                    if (parsed.Items.ContainsKey(id) || parsed.Items.Count >= MaxStacks) return false;
                    parsed.Items[id] = count;
                }
            }
            offer = parsed;
            return true;
        }

        /// <summary>Whether every item in an offer is a real, tradable item of this game.</summary>
        public static bool AllItemsExist(TradeOffer offer, SkillDatabase database)
        {
            foreach (var id in offer.Items.Keys) if (database?.FindItem(id) == null) return false;
            return true;
        }
    }
}
