using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum ShopGroup { Gathering, Crafting, Combat, ForAll }

    /// <summary>
    /// The shop has four groups, and each skill's tab stands in one of them. Here is what the head and the tabs say about them:
    /// what can be bought on a tab now, and one plain line on what the player's gold is good for there.
    /// </summary>
    public static class ShopGroups
    {
        public static readonly IReadOnlyList<ShopGroup> All = new[] { ShopGroup.Gathering, ShopGroup.Crafting, ShopGroup.Combat, ShopGroup.ForAll };

        public static string NameOf(ShopGroup group) => group == ShopGroup.ForAll ? "For all" : group.ToString();

        public static ShopGroup Of(ShopTab tab) => tab?.Skill == null ? ShopGroup.ForAll
            : tab.Skill.Group == SkillGroup.Combat ? ShopGroup.Combat : tab.Skill.Group == SkillGroup.Crafting ? ShopGroup.Crafting : ShopGroup.Gathering;

        /// <summary>The upgrades that stand on this tab. The page of the bank space shows the steps that are on the skills' tabs.</summary>
        public static IEnumerable<ToolUpgrade> UpgradesOn(SkillDatabase database, ShopTab tab) =>
            tab.Kind == ShopTabKind.BankSpace ? ToolUpgrades.All(database).Where(u => u.IsBankSpace) : tab.Upgrades;

        /// <summary>The ids of what is worth buying here now. Seeds, potions and looks can nearly always be bought and are no news.</summary>
        public static IEnumerable<string> ReadyOn(GameSession session, SkillDatabase database, ShopTab tab) =>
            UpgradesOn(database, tab).Where(u => ShopOrder.RankOf(session, u) == ShopRank.Now).Select(u => u.Id)
                .Concat(tab.Gear.Where(o => ShopOrder.RankOf(session, database, o) == ShopRank.Now).Select(o => o.Item.Id));

        /// <summary>One line for the head of the shop: the player's gold, and what it can buy on this tab.</summary>
        public static string GoldLine(GameSession session, SkillDatabase database, ShopTab tab)
        {
            int buyable = 0;
            bool isLeft = false, isFull = false;
            long cheapest = long.MaxValue;
            void See(long price, bool canBuy)
            {
                isLeft = true;
                cheapest = Math.Min(cheapest, price);
                if (canBuy) buyable++;
            }
            foreach (var offer in tab.Offers)
            {
                char state = ShopOrder.StateOf(session, offer);
                if (state == 'o') continue;
                isLeft = true;
                if (state == 'l') continue; // not sold to this player yet: its price helps nobody
                long price = session.ShopPrice(offer.GoldCost);
                See(price, state == 'y');
                isFull |= state == 'f' && session.Gold >= price;
            }
            foreach (var upgrade in UpgradesOn(database, tab).Where(u => !session.Tools.Owns(u.Id))) See(upgrade.GoldCost, session.MissingFor(upgrade).Count == 0);
            if (tab.Kind == ShopTabKind.Outfits)
                foreach (var look in Wardrobe.Items.Where(l => !session.Wardrobe.Owns(l.Id))) See(look.GoldCost, session.Gold >= look.GoldCost);

            string gold = $"You have {session.Gold:N0} gold.";
            return !isLeft ? "You have everything that is sold here."
                : buyable == 1 ? $"{gold} You can buy 1 thing here."
                : buyable > 1 ? $"{gold} You can buy {buyable} things here."
                : isFull ? "Your bank is full. Sell something first."
                : cheapest != long.MaxValue && cheapest > session.Gold ? $"{gold} The cheapest thing here costs {cheapest:N0} gold."
                : $"{gold} What is left here needs a higher level or more materials.";
        }
    }
}
