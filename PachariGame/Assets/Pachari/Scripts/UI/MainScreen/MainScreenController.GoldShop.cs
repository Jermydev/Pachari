using System;
using System.Linq;
using System.Text;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The shop pages that gold is for: which tabs there are and when they are redrawn.</summary>
    public partial class MainScreenController
    {
        private const string BankSpaceCategory = ShopTabs.BankSpaceKey;
        private string goldShopKey;

        private bool IsGoldShopPage => shopSelectedCategory != ShopTabs.PotionsKey; // the potion tab alone is an ordinary list

        /// <summary>Fills the list for one of these pages; false for an ordinary shop tab.</summary>
        private bool AddGoldShopPage()
        {
            if (!IsGoldShopPage) return false;
            if (shopSelectedCategory == BankSpaceCategory) AddBankSpaceRows();
            else if (shopSelectedCategory == OutfitsCategory) AddOutfitRows();
            else if (SelectedShopTab is { } tab) AddSkillShopPage(tab);
            goldShopKey = GoldShopKey();
            return true;
        }

        /// <summary>
        /// True while one of these pages is open and nothing on it would look different. Gold and items change all the time
        /// while the player works, and redrawing then would swallow clicks.
        /// </summary>
        private bool GoldShopUnchanged() => goldShopKey == GoldShopKey();

        // The potions: the price of each pack and whether it can be paid, and what is said about the last fight.
        private string PotionShopKey(StringBuilder key)
        {
            var potions = SelectedShopTab.Potions;
            foreach (var offer in potions)
            {
                long price = currentSession.ShopPrice(offer.GoldCost);
                key.Append(OfferState(offer)).Append(price).Append(currentSession.WhyNotSold(offer.Item));
                foreach (int packs in PackChoices) key.Append(currentSession.Gold >= price * packs ? 'y' : 'n');
            }
            if (!currentSession.KnowsPotionToBuy(potions) || currentSession.PotionToBuy(potions) is not { } best) return key.Append('?').ToString();
            key.Append(best.Item.Id).Append(currentSession.Combat.LastFightName).Append(currentSession.Combat.LastFightName != null && currentSession.Combat.CanBeCrushedInLastFight);
            return key.Append(!currentSession.KnowsPotionAdvice(best.Item) ? "?" : currentSession.Combat.LastFightName != null ? currentSession.PotionAdvice(best.Item) : "").ToString();
        }

        private string GoldShopKey()
        {
            var key = new StringBuilder(shopSelectedCategory).Append('/').Append(inventory.Capacity);
            foreach (var goal in currentSession.Pins.Goals) key.Append(goal.Key);
            if (shopSelectedCategory == ShopTabs.PotionsKey) return PotionShopKey(key);
            if (shopSelectedCategory == OutfitsCategory)
            {
                var tried = Wardrobe.Find(triedLookId);
                key.Append(Wardrobe.Items.Count(i => currentSession.Gold >= i.GoldCost)).Append('/'); // the ones that can be paid stand first
                return key.Append(triedLookId).Append(currentSession.Wardrobe.Look).Append(tried != null && currentSession.Gold >= tried.GoldCost ? 'y' : 'n')
                    .Append(CampView.CharacterFor(LocalCampStyle, LocalCampLevel(LocalCampStyle))).ToString();
            }
            if (shopSelectedCategory == BankSpaceCategory)
            {
                key.Append('/').Append(inventory.UsedSlots);
                foreach (var step in ToolUpgrades.All(database).Where(u => u.IsBankSpace))
                    key.Append(currentSession.Gold >= step.GoldCost ? 'y' : 'n').Append(currentSession.UpgradeLevel(step));
                return key.ToString();
            }
            key.Append('/').Append(currentSession.Tools.OwnedCount).Append('/').Append(currentSession.Tools.PotionLimitLess);
            key.Append(GoldUsesKey(GoldUses.For(currentSession, database)));
            foreach (var upgrade in ToolUpgrades.All(database))
            {
                if (currentSession.Tools.Owns(upgrade.Id)) continue;
                bool shown = ShopTabs.KeyFor(upgrade) == shopSelectedCategory;
                key.Append(currentSession.Gold >= upgrade.GoldCost && currentSession.UpgradeLevel(upgrade) >= upgrade.RequiredLevel ? 'y' : 'n');
                if (shown) key.Append(currentSession.UpgradeLevel(upgrade));
                foreach (var cost in upgrade.Materials) key.Append(shown ? inventory.Count(cost.ItemId) : inventory.Count(cost.ItemId) >= cost.Count ? 1 : 0).Append(',');
            }
            // Gear and seeds: whether each can be bought, is owned, or the bank is full.
            foreach (var tab in ShopTabs.All(database).Where(t => t.IsSkill))
            {
                foreach (var offer in tab.Gear.Concat(tab.Seeds)) key.Append(OfferState(offer));
                foreach (var offer in tab.Ammo) // in packs, as the potions
                {
                    key.Append(OfferState(offer));
                    foreach (int packs in PackChoices) key.Append(currentSession.Gold >= currentSession.ShopPrice(offer.GoldCost) * packs ? 'y' : 'n');
                }
            }
            return key.ToString();
        }

        /// <summary>Gold moved: a page that shows what can be bought follows it.</summary>
        private void RefreshGoldShopIfNeeded()
        {
            RefreshBankMoreButton();
            if (shopView == null || currentSession == null || shopView.style.display != DisplayStyle.Flex) return;
            if (!GoldShopUnchanged()) RefreshShopView();
            else RefreshShopLine();
        }
    }
}
