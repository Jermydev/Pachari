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
        public string FoodBuffSkillId { get; private set; } = "";
        public int FoodBuffXpPercent { get; private set; }
        public int FoodBuffActionSpeedPercent { get; private set; }
        public float FoodBuffRemainingSeconds { get; private set; }
        public event Action FoodBuffChanged;

        private GameSession(int slot, string profileName, DateTime createdUtc, SkillDatabase database)
        {
            Slot = slot; ProfileName = profileName; CreatedUtc = createdUtc;
            Runner = new ActionRunner(Skills, Inventory, Equipment, database, () => Combat?.Stop(),
                FoodXpBonusPercent, FoodActionSpeedBonusPercent);
            Farming = new PassiveFarming(Skills, Inventory, Equipment, database);
            Combat = new CombatManager(Skills, Inventory, Equipment, database, AddGold, Runner);
            Merchant = new TravelingMerchant(database);
            Quests = new QuestJournal(Skills, Inventory, database, AddGold);
            Farming.Harvested += Quests.RecordItemProduced;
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
            session.RestoreFoodBuff(data);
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
            session.Farming.Harvested -= session.Quests.RecordItemProduced;
            session.Farming = new PassiveFarming(session.Skills, session.Inventory, session.Equipment, database, data.farmingPlots);
            session.Farming.Harvested += session.Quests.RecordItemProduced;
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

        public bool ConsumeFood(string itemId, SkillDatabase database)
        {
            var food = database != null ? database.FindItem(itemId) : null;
            if (food == null || !food.HasSkillBuff || Inventory.Count(itemId) <= 0 || !Inventory.TryRemove(itemId, 1)) return false;
            FoodBuffSkillId = food.SkillBuffSkillId;
            FoodBuffXpPercent = food.SkillBuffXpPercent;
            FoodBuffActionSpeedPercent = food.SkillBuffActionSpeedPercent;
            FoodBuffRemainingSeconds = food.SkillBuffDurationSeconds;
            FoodBuffChanged?.Invoke();
            return true;
        }

        public void TickFoodBuff(float deltaSeconds)
        {
            if (FoodBuffRemainingSeconds <= 0 || deltaSeconds <= 0) return;
            FoodBuffRemainingSeconds = Math.Max(0, FoodBuffRemainingSeconds - deltaSeconds);
            if (FoodBuffRemainingSeconds > 0) return;
            FoodBuffSkillId = "";
            FoodBuffXpPercent = FoodBuffActionSpeedPercent = 0;
            FoodBuffChanged?.Invoke();
        }

        public string FoodBuffSummary(SkillDatabase database)
        {
            if (FoodBuffRemainingSeconds <= 0 || string.IsNullOrEmpty(FoodBuffSkillId)) return "No active meal buff";
            string skillName = database?.Get(FoodBuffSkillId)?.DisplayName ?? FoodBuffSkillId;
            var remaining = TimeSpan.FromSeconds(Math.Ceiling(FoodBuffRemainingSeconds));
            return $"Active meal: +{FoodBuffXpPercent}% {skillName} XP · {FoodBuffActionSpeedPercent}% faster · {remaining.Minutes:D2}:{remaining.Seconds:D2} left";
        }

        private int FoodXpBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffXpPercent : 0;

        private int FoodActionSpeedBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffActionSpeedPercent : 0;

        private void RestoreFoodBuff(SaveData data)
        {
            if (data == null || string.IsNullOrEmpty(data.foodBuffSkillId) || data.foodBuffRemainingSeconds <= 0) return;
            double elapsed = data.lastSavedUtcTicks > 0 ? Math.Max(0, (DateTime.UtcNow - data.LastSavedUtc).TotalSeconds) : 0;
            FoodBuffRemainingSeconds = (float)Math.Max(0, data.foodBuffRemainingSeconds - elapsed);
            if (FoodBuffRemainingSeconds <= 0) return;
            FoodBuffSkillId = data.foodBuffSkillId;
            FoodBuffXpPercent = Math.Max(0, data.foodBuffXpPercent);
            FoodBuffActionSpeedPercent = Math.Max(0, data.foodBuffActionSpeedPercent);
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

        /// <summary>Developer-only test grant; the UI that exposes this is hidden outside debug builds.</summary>
        public void AddTestGold(long amount) => AddGold(amount);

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
                actionElapsed = Runner.Elapsed, foodBuffSkillId = FoodBuffSkillId, foodBuffXpPercent = FoodBuffXpPercent,
                foodBuffActionSpeedPercent = FoodBuffActionSpeedPercent, foodBuffRemainingSeconds = FoodBuffRemainingSeconds };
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
