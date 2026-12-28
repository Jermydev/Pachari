using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>How near a player is to buying something: what can be bought now, what only gold, material or room is missing for,
    /// what waits for a level or an earlier step, and what is theirs already.</summary>
    public enum ShopRank { Now, Soon, Later, Owned }

    /// <summary>The parts of a skill's shop tab.</summary>
    public enum ShopPartKind { Gear, Ammo, Seeds, Upgrades, BankSpace }

    /// <summary>
    /// Keeps every list of the shop as it stood when the player first saw it on this visit, so nothing slips away under the mouse
    /// after a purchase. The next visit sorts anew.
    /// </summary>
    public sealed class ShopShelf
    {
        private readonly Dictionary<string, List<string>> places = new();

        public void Clear() => places.Clear();

        /// <param name="list">A name for the list, one for each tab and part.</param>
        /// <param name="sorted">The order it would have now. Something new goes to the end.</param>
        public List<T> Keep<T>(string list, IEnumerable<T> sorted, System.Func<T, string> idOf)
        {
            var now = sorted.ToList();
            if (!places.TryGetValue(list, out var order)) places[list] = order = new List<string>();
            foreach (var one in now)
                if (!order.Contains(idOf(one))) order.Add(idOf(one));
            return now.OrderBy(one => order.IndexOf(idOf(one))).ToList();
        }
    }

    /// <summary>
    /// The order on a shop tab: what the player can buy now comes first, whatever it is. The shop itself decides nothing, it
    /// asks here (which part first, which row first) and draws.
    /// </summary>
    public static class ShopOrder
    {
        /// <summary>What a buy button says: y can buy, n not enough gold, f bank full, o owned, l not sold to this player yet.</summary>
        public static char StateOf(GameSession session, ShopOffer offer)
        {
            if (session.WhyNotSold(offer.Item).Length > 0) return 'l';
            bool owned = offer.Item.IsEquipment && !offer.Item.IsAmmo && (session.Inventory.Count(offer.Item.Id) > 0 || session.Equipment.All.Any(e => e.itemId == offer.Item.Id));
            if (owned) return 'o';
            if (!session.Inventory.CanAdd(offer.Item.Id)) return 'f';
            return session.Gold >= session.ShopPrice(offer.GoldCost) ? 'y' : 'n';
        }

        /// <summary>The level at which it can be used: gear is worn and a seed is planted from it. 1 when there is none.</summary>
        public static int LevelOf(SkillDatabase database, ShopOffer offer) =>
            offer.IsSeed ? database.Get(offer.SkillId)?.Crops.FirstOrDefault(c => c != null && c.SeedItem == offer.Item)?.RequiredLevel ?? 1
            : offer.Item.IsEquipment ? offer.Item.RequiredSkillLevel : 1;

        /// <summary>It can be bought, but not used yet, so nothing points at it.</summary>
        public static bool IsTooEarly(GameSession session, SkillDatabase database, ShopOffer offer) =>
            offer.SkillId != null && session.Skills.GetLevel(offer.SkillId) < LevelOf(database, offer);

        public static ShopRank RankOf(GameSession session, SkillDatabase database, ShopOffer offer)
        {
            char state = StateOf(session, offer);
            return state == 'o' ? ShopRank.Owned : state == 'l' || IsTooEarly(session, database, offer) ? ShopRank.Later : state == 'y' ? ShopRank.Now : ShopRank.Soon;
        }

        public static ShopRank RankOf(GameSession session, ToolUpgrade upgrade)
        {
            if (session.Tools.Owns(upgrade.Id)) return ShopRank.Owned;
            // What only the potions or arrows in a slot could pay is no news: it can be bought, but after a question.
            if (session.MissingFor(upgrade).Count == 0) return upgrade.Materials.Any(c => session.IsInUse(c.ItemId)) ? ShopRank.Soon : ShopRank.Now;
            bool waits = session.UpgradeLevel(upgrade) < upgrade.RequiredLevel || upgrade.PreviousId != null && !session.Tools.Owns(upgrade.PreviousId);
            return waits ? ShopRank.Later : ShopRank.Soon;
        }

        /// <summary>Outfits and dyes. The ones for contract marks and level goals are not sold for gold.</summary>
        public static ShopRank RankOf(GameSession session, LookItem look) => session.Wardrobe.Owns(look.Id) ? ShopRank.Owned
            : Wardrobe.IsHunterLook(look) || Wardrobe.IsGoalLook(look) ? ShopRank.Later : session.Gold >= look.GoldCost ? ShopRank.Now : ShopRank.Soon;

        /// <summary>Gear and potions keep their own order within a rank. Of the seeds you can plant the best crop comes first.</summary>
        public static List<ShopOffer> Offers(GameSession session, SkillDatabase database, IEnumerable<ShopOffer> offers) =>
            offers.Select(offer => (offer, rank: RankOf(session, database, offer))).OrderBy(o => o.rank)
                .ThenByDescending(o => o.offer.IsSeed && o.rank != ShopRank.Later ? LevelOf(database, o.offer) : 0).Select(o => o.offer).ToList();

        public static List<ToolUpgrade> Upgrades(GameSession session, IEnumerable<ToolUpgrade> upgrades) =>
            upgrades.OrderBy(upgrade => RankOf(session, upgrade)).ToList();

        /// <summary>The parts of a tab that hold anything: the ones with something to buy now first, then in their usual order.</summary>
        public static List<ShopPartKind> Parts(GameSession session, SkillDatabase database, ShopTab tab)
        {
            var parts = new List<(ShopPartKind kind, ShopRank rank)>();
            void Add(ShopPartKind kind, IEnumerable<ShopRank> ranks)
            {
                var all = ranks.ToList();
                if (all.Count > 0) parts.Add((kind, all.Min()));
            }
            Add(ShopPartKind.Gear, tab.Gear.Select(o => RankOf(session, database, o)));
            Add(ShopPartKind.Ammo, tab.Ammo.Select(o => RankOf(session, database, o)));
            Add(ShopPartKind.Seeds, tab.Seeds.Select(o => RankOf(session, database, o)));
            Add(ShopPartKind.Upgrades, tab.Upgrades.Where(u => !u.IsBankSpace).Select(u => RankOf(session, u)));
            Add(ShopPartKind.BankSpace, tab.Upgrades.Where(u => u.IsBankSpace).Select(u => RankOf(session, u)));
            return parts.OrderBy(p => p.rank).Select(p => p.kind).ToList();
        }

        /// <summary>True when there is something useful to buy on a skill's tab (or the Everything tab) right now.</summary>
        public static bool HasSomethingNow(GameSession session, SkillDatabase database, ShopTab tab) =>
            tab.Upgrades.Any(u => RankOf(session, u) == ShopRank.Now) || tab.Gear.Any(o => RankOf(session, database, o) == ShopRank.Now);

        /// <summary>The tab the shop opens on: the skill the player comes from, else the tab they looked at last, and the first time the
        /// first tab where something can be bought now.</summary>
        public static string FirstTab(GameSession session, SkillDatabase database, string skillId, string lastKey = null)
        {
            var tabs = ShopTabs.All(database);
            return (tabs.FirstOrDefault(t => t.Key == skillId) ?? tabs.FirstOrDefault(t => t.Key == lastKey) ?? tabs.FirstOrDefault(t => HasSomethingNow(session, database, t)) ?? tabs.FirstOrDefault())?.Key;
        }
    }
}
