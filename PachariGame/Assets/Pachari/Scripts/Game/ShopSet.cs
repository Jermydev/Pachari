using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The gear on a skill's shop tab, bought and put on with one click. Only what is still missing, can be worn at the player's
    /// level and is better than what is worn; with too little gold, as many pieces as it pays for.
    /// </summary>
    public sealed class ShopSet
    {
        /// <summary>The pieces that lie in the bank already and would help: they are put on, too.</summary>
        public IReadOnlyList<ShopOffer> Lying { get; private set; }
        /// <summary>The pieces that would help and are not there yet, the cheapest first.</summary>
        public IReadOnlyList<ShopOffer> Missing { get; private set; }
        /// <summary>The ones there is gold for.</summary>
        public IReadOnlyList<ShopOffer> Payable { get; private set; }
        /// <summary>What the payable ones cost, with the Market's discount.</summary>
        public long Gold { get; private set; }

        public static ShopSet For(GameSession session, SkillDatabase database, ShopTab tab)
        {
            var helpful = tab?.Skill == null || session == null || database == null ? new List<ShopOffer>()
                : tab.Gear.Where(o => !session.Equipment.Wears(o.Item.Id) && Helps(session, database, tab.Skill, o)).OrderBy(o => o.GoldCost).ToList();
            var lying = helpful.Where(o => session.Inventory.Count(o.Item.Id) > 0).ToList();
            var missing = helpful.Except(lying).ToList();
            var payable = new List<ShopOffer>();
            long gold = 0;
            foreach (var offer in missing)
            {
                long price = session.ShopPrice(offer.GoldCost);
                if (gold + price > session.Gold) break;
                gold += price;
                payable.Add(offer);
            }
            return new ShopSet { Lying = lying, Missing = missing, Payable = payable, Gold = gold };
        }

        private static bool Helps(GameSession session, SkillDatabase database, SkillDefinition skill, ShopOffer offer)
        {
            var item = offer.Item;
            bool fights = skill.Group == SkillGroup.Combat;
            if ((fights ? session.Combat.EquipLevel(skill.Id, item) : session.Skills.GetLevel(skill.Id)) < item.RequiredSkillLevel) return false;
            var worn = database.FindItem(session.Equipment.GetItemId(skill.Id, item.EquipmentSlot));
            if (worn == null) return true;
            return fights ? GearPath.Helps(session, database, skill.Id, item) : SkillGear.IsBetter(session, database, skill.Id, item, worn);
        }

        /// <summary>Buys the payable pieces and puts each on, with what lies in the bank. Returns how many were put on; it buys no more when the bank has no room.</summary>
        public int Buy(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            int worn = 0;
            foreach (var offer in Lying.Concat(Payable))
            {
                if (session.Inventory.Count(offer.Item.Id) == 0 && !session.BuyShopOffer(offer.Item.Id, 1, database)) break;
                if (skill.Group == SkillGroup.Combat ? session.Combat.TryEquipItem(skill.Id, offer.Item.EquipmentSlot, offer.Item)
                    : session.Equipment.TryEquip(skill.Id, offer.Item.EquipmentSlot, offer.Item, session.Inventory, session.Skills.GetLevel(skill.Id))) worn++;
            }
            return worn;
        }
    }
}
