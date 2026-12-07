using System;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Live state for one profile and its save conversion.</summary>
    public class GameSession
    {
        public int Slot { get; }
        public string ProfileName { get; }
        public DateTime CreatedUtc { get; }
        public PlayerSkills Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public EquipmentLoadout Equipment { get; } = new();
        public PassiveFarming Farming { get; private set; }
        public CombatManager Combat { get; }
        public TravelingMerchant Merchant { get; }
        public QuestJournal Quests { get; }
        public TownState Town { get; } = new();
        public ActionRunner Runner { get; }
        public long Gold { get; private set; }
        public event Action<long> GoldChanged;

        private GameSession(int slot, string profileName, DateTime createdUtc, SkillDatabase database)
        {
            Slot = slot; ProfileName = profileName; CreatedUtc = createdUtc;
            Runner = new ActionRunner(Skills, Inventory, Equipment, database, () => Combat?.Stop());
            Farming = new PassiveFarming(Skills, Inventory, Equipment, database);
            Combat = new CombatManager(Skills, Inventory, Equipment, database, AddGold, Runner);
            Merchant = new TravelingMerchant(database);
            Quests = new QuestJournal(Skills, AddGold);
            Runner.Completed += Quests.RecordAction;
            Combat.EnemyDefeated += Quests.RecordEnemyDefeat;
        }
        public static GameSession CreateNew(int slot, string profileName, DateTime nowUtc, SkillDatabase database = null)
        {
            var session = new GameSession(slot, profileName, nowUtc, database);
            var farming = database?.Get("farming");
            var starterCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
            if (starterCrop?.SeedItem != null) session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            var potatoCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "potato");
            if (potatoCrop?.SeedItem != null) session.Inventory.Add(potatoCrop.SeedItem.Id, 5);
            return session;
        }

        public static GameSession FromSave(int slot, SaveData data, SkillDatabase database)
        {
            var session = new GameSession(slot, data.profileName, data.CreatedUtc, database);
            session.Gold = Math.Max(0, data.gold);
            if (data.skills != null) foreach (var entry in data.skills) session.Skills.SetXp(entry.id, entry.xp);
            if (data.items != null) foreach (var entry in data.items) session.Inventory.Set(entry.id, entry.count);
            if (data.equipment != null)
                foreach (var entry in data.equipment)
                {
                    int level = entry.skillId == "combat" ? session.Combat.CombatLevel : session.Skills.GetLevel(entry.skillId);
                    if (session.Equipment.Restore(entry.skillId, entry.slot, entry.itemId, database, level)) continue;
                    if (entry.slot == EquipmentSlot.Potion) continue;
                    var item = database != null ? database.FindItem(entry.itemId) : null;
                    // Old saves may contain level-gated gear that was equipped before the requirement existed.
                    if (item != null && item.Fits(entry.skillId, entry.slot))
                        session.Inventory.Set(item.Id, session.Inventory.Count(item.Id) + 1);
                }
            session.Quests.Restore(data.quests);
            session.Town.Restore(data.town);
            session.Farming = new PassiveFarming(session.Skills, session.Inventory, session.Equipment, database, data.farmingPlots);
            if (data.version < SaveData.CurrentVersion)
            {
                var starterCrop = database?.Get("farming")?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
                if (starterCrop?.SeedItem != null && session.Inventory.Count(starterCrop.SeedItem.Id) == 0 && session.Inventory.CanAdd(starterCrop.SeedItem.Id))
                    session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            }
            var action = database != null ? database.FindAction(data.currentActionId) : null;
            if (action != null) session.Runner.TryResume(action, data.actionElapsed);
            return session;
        }

        public bool SellItem(string itemId, long quantity, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || item.BaseValue <= 0 || quantity <= 0 || Inventory.Count(itemId) < quantity) return false;
            long value = quantity > long.MaxValue / item.BaseValue ? long.MaxValue : quantity * item.BaseValue;
            if (!Inventory.TryRemove(itemId, quantity)) return false;
            AddGold(value);
            return true;
        }

        public bool BuyShopOffer(string itemId, int purchaseCount, SkillDatabase database)
        {
            if (purchaseCount <= 0 || purchaseCount > 99) return false;
            var offer = ShopCatalog.FindOffer(itemId, database);
            if (offer?.Item == null || offer.GoldCost <= 0) return false;
            if (offer.Item.IsEquipment)
            {
                if (purchaseCount != 1 || Inventory.Count(itemId) > 0 || Equipment.All.Any(entry => entry.itemId == itemId)) return false;
            }
            if (offer.UnitsPerPurchase > long.MaxValue / purchaseCount || offer.GoldCost > long.MaxValue / purchaseCount) return false;
            long quantity = (long)offer.UnitsPerPurchase * purchaseCount;
            long cost = (long)offer.GoldCost * purchaseCount;
            if (Gold < cost || !Inventory.CanAdd(itemId) || !Inventory.Add(itemId, quantity)) return false;
            Gold -= cost;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        public bool BuyMerchantOffer(string itemId, int quantity, int goldCost, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || quantity <= 0 || quantity > 99 || goldCost <= 0) return false;
            if (item.IsEquipment && (quantity != 1 || Inventory.Count(itemId) > 0 || Equipment.All.Any(entry => entry.itemId == itemId))) return false;
            if (Gold < goldCost || !Inventory.CanAdd(itemId) || !Inventory.Add(itemId, quantity)) return false;
            Gold -= goldCost;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        private void AddGold(long amount)
        {
            if (amount <= 0) return;
            Gold = long.MaxValue - Gold < amount ? long.MaxValue : Gold + amount;
            GoldChanged?.Invoke(Gold);
        }

        public SaveData ToSaveData(DateTime nowUtc)
        {
            var data = new SaveData { profileName = ProfileName, createdUtcTicks = CreatedUtc.Ticks, gold = Gold,
                lastSavedUtcTicks = nowUtc.Ticks, currentActionId = Runner.Current != null ? Runner.Current.Id : "",
                actionElapsed = Runner.Elapsed };
            foreach (var (id, xp) in Skills.All) data.skills.Add(new SkillXpEntry { id = id, xp = xp });
            foreach (var (id, count) in Inventory.All) data.items.Add(new ItemCountEntry { id = id, count = count });
            foreach (var entry in Equipment.All) data.equipment.Add(entry);
            foreach (var plot in Farming.AllPlots) data.farmingPlots.Add(plot);
            foreach (var quest in Quests.AllProgress) data.quests.Add(quest);
            foreach (var building in Town.All) data.town.Add(building);
            return data;
        }
    }
}
