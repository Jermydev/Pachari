using System;
using System.Linq;
using System.Collections.Generic;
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
        public PassiveFarming Farming { get; }
        public CombatManager Combat { get; }

        public string CampStyle
        {
            get
            {
                if (Combat.IsActive) return Combat.ActiveSkillId;
                int best = -1;
                string style = "melee";
                foreach (var id in CampStyles)
                {
                    int score = Skills.GetLevel(id);
                    if (!string.IsNullOrEmpty(Equipment.GetItemId(id, EquipmentSlot.Tool))) score += 100;
                    if (score <= best) continue;
                    best = score;
                    style = id;
                }
                return style;
            }
        }
        private static readonly string[] CampStyles = { "melee", "ranged", "magic" };
        public TravelingMerchant Merchant { get; }
        public QuestJournal Quests { get; }
        public TownState Town { get; } = new();
        /// <summary>Items and gold set aside while in a trade with a campmate.</summary>
        public TradeVault Trade { get; }
        public ActionRunner Runner { get; }
        public SkillEventManager SkillEvents { get; }
        /// <summary>Shared XP and working together, while campmates are in the lobby. Never saved.</summary>
        public CampTraining Camp { get; }
        /// <summary>Today's goals for the whole camp, and the XP bonus they pay.</summary>
        public CampGoals Goals { get; } = new(DateTime.UtcNow);
        /// <summary>Permanent tool upgrades bought in the shop.</summary>
        public ToolUpgrades Tools { get; } = new();
        public long Gold { get; private set; }
        public event Action<long> GoldChanged;
        public event Action SkillMasteryChanged;
        private readonly SkillDatabase skillDatabase;
        private readonly HashSet<string> earnedSkillMasteryIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (int xp, int speed, int yield)> skillMasteryBonuses = new(StringComparer.Ordinal);
        public string FoodBuffSkillId { get; private set; } = "";
        public int FoodBuffXpPercent { get; private set; }
        public int FoodBuffActionSpeedPercent { get; private set; }
        public float FoodBuffRemainingSeconds { get; private set; }
        public event Action FoodBuffChanged;

        private GameSession(int slot, string profileName, DateTime createdUtc, SkillDatabase database,
            System.Collections.Generic.IEnumerable<FarmingPlotEntry> farmingPlots = null)
        {
            Slot = slot; ProfileName = profileName; CreatedUtc = createdUtc;
            skillDatabase = database;
            Skills.XpChanged += OnSkillXpChanged;
            SkillEvents = new SkillEventManager(database);
            Camp = new CampTraining(Skills, database);
            Trade = new TradeVault(this);
            Runner = new ActionRunner(Skills, Inventory, Equipment, database, () => Combat?.Stop(),
                FoodXpBonusPercent, FoodActionSpeedBonusPercent, ExtraXpBonusPercent, ExtraActionSpeedBonusPercent,
                ExtraYieldBonusPercent);
            Farming = new PassiveFarming(Skills, Inventory, Equipment, database, farmingPlots,
                ExtraXpBonusPercent, MasterySpeedBonusPercent, ExtraYieldBonusPercent); // a surge speeds up growing crops itself
            Combat = new CombatManager(Skills, Inventory, Equipment, database, AddGold, Runner,
                ExtraXpBonusPercent, ExtraActionSpeedBonusPercent, extraDamageBonus: SkillEvents.DamageBonusFor);
            SkillEvents.DurationBonusPercent = () => TownBonuses.SurgeLengthPercent(Town);
            Combat.DeathLossPercent = () => TownBonuses.DeathLossPercent(Town);
            Combat.HealBonusPercent = () => TownBonuses.HealPercent(Town);
            Combat.LootBonusPercent = () => TownBonuses.LootPercent(Town);
            Merchant = new TravelingMerchant(database, this);
            Quests = new QuestJournal(Skills, Inventory, database, amount => AddGold(amount + amount * TownBonuses.QuestGoldPercent(Town) / 100));
            Farming.Harvested += Quests.RecordItemProduced;
            Runner.Completed += Quests.RecordAction;
            Runner.Completed += Goals.RecordAction;
            Runner.CurrentChanged += _ => actionPaidOff = false;
            Runner.Completed += (_, _) => actionPaidOff = true;
            // A cast's catch isn't its action's item, so "catch N trout" quests count what came up.
            Runner.ResourcesChanged += (action, _, deltas) =>
            {
                if (action == null || !action.CatchesFromTool) return;
                foreach (var change in deltas)
                    if (change.Value.Gained > 0) Quests.RecordItemProduced(change.Key, change.Value.Gained);
            };
            Combat.EnemyDefeated += enemy => Quests.RecordEnemyDefeat(enemy, Combat.ActiveSkillId);
        }
        public const string StarterPotionId = "tiny_health_potion";
        public const int StarterPotionCount = 25;

        public static GameSession CreateNew(int slot, string profileName, DateTime nowUtc, SkillDatabase database = null)
        {
            var session = new GameSession(slot, profileName, nowUtc, database);
            var farming = database?.Get("farming");
            var starterCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
            if (starterCrop?.SeedItem != null) session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            var potatoCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "potato");
            if (potatoCrop?.SeedItem != null) session.Inventory.Add(potatoCrop.SeedItem.Id, 5);
            // Some healing to start with, already in the potion slot, so the first fights are not a one-way trip.
            var starterPotion = database?.FindItem(StarterPotionId);
            if (starterPotion != null && session.Inventory.Add(starterPotion.Id, StarterPotionCount))
                session.Equipment.TryEquip("combat", EquipmentSlot.Potion, starterPotion, session.Inventory);
            return session;
        }

        public static GameSession FromSave(int slot, SaveData data, SkillDatabase database)
        {
            var session = new GameSession(slot, data.profileName, data.CreatedUtc, database, data.farmingPlots);
            session.Gold = Math.Max(0, data.gold);
            session.RestoreFoodBuff(data);
            if (data.skills != null) foreach (var entry in data.skills) session.Skills.SetXp(entry.id, entry.xp);
            if (data.items != null)
            {
                foreach (var entry in data.items)
                {
                    if (ReplacedItems.Contains(entry.id)) continue; // below, so nothing overwrites them
                    // Retired materials and gear are sold on load for what they were worth.
                    if (RetiredItems.Contains(entry.id) && database?.FindItem(entry.id) == null)
                        session.AddGold(Math.Max(0, entry.count) * RetiredItems.ValueOf(entry.id));
                    else session.Inventory.Set(entry.id, entry.count);
                }
                foreach (var entry in data.items)
                    if (ReplacedItems.TryGet(entry.id, out var now))
                        session.Inventory.Set(now.id, session.Inventory.Count(now.id) + Math.Max(0, entry.count) * now.count);
            }
            if (data.combatRecords != null)
                foreach (var record in data.combatRecords)
                    if (!string.IsNullOrEmpty(record.id)) session.Combat.Records[record.id] = record.count;
            if (data.pendingCombatLoot != null)
                foreach (var entry in data.pendingCombatLoot)
                {
                    var (id, each) = ReplacedItems.TryGet(entry.id, out var now) ? now : (entry.id, 1);
                    session.Combat.RestoreLoot(database?.FindItem(id), (int)Math.Min(int.MaxValue, entry.count * each));
                }
            session.RestoreEarnedSkillMastery(data.permanentSkillUpgradeIds);
            session.Tools.Restore(data.toolUpgradeIds, database);
            double awaySeconds = data.lastSavedUtcTicks > 0
                ? Math.Max(0, (DateTime.UtcNow - data.LastSavedUtc).TotalSeconds) : 0;
            session.Goals.Restore(data, awaySeconds);
            // Surges are session-only. Ignore legacy saved effects during offline catch-up.
            if (data.equipment != null)
                foreach (var entry in data.equipment)
                {
                    string itemId = ReplacedItems.TryGet(entry.itemId, out var now) ? now.id : entry.itemId;
                    var item = database?.FindItem(itemId);
                    // Old profiles stored both plate and leather under Defence. Map the item to its
                    // class loadout and apply the current equip gate before restoring it.
                    string owner = entry.skillId == "defence" && item?.ArmourStyle != null
                        ? item.ArmourStyle : entry.skillId;
                    int level = session.Combat.EquipLevel(owner, item);
                    if (session.Equipment.Restore(owner, entry.slot, itemId, database, level)) continue;
                    if (RetiredItems.Contains(itemId) && item == null)
                    {
                        session.AddGold(RetiredItems.ValueOf(itemId));
                        continue;
                    }
                    if (entry.slot == EquipmentSlot.Potion || entry.slot == EquipmentSlot.Bait || entry.slot == EquipmentSlot.Ammo) continue; // a pick of which stack to use, not an item
                    // Old saves may contain level-gated gear that was equipped before the requirement existed.
                    if (item != null && item.Fits(owner, entry.slot))
                        session.Inventory.Set(item.Id, session.Inventory.Count(item.Id) + 1);
                }
            session.Quests.Restore(data.quests);
            session.Town.Restore(data.town);
            session.Town.RestoreDonations(data.townDonations);
            session.Trade.Restore(data, id => database == null || database.FindItem(id) != null);
            if (data.version < 10) session.Farming.DropOldSurgeSpeed();
            if (data.version < 9)
            {
                var starterCrop = database?.Get("farming")?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
                if (starterCrop?.SeedItem != null && session.Inventory.Count(starterCrop.SeedItem.Id) == 0 && session.Inventory.CanAdd(starterCrop.SeedItem.Id))
                    session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            }
            var action = database != null ? database.FindAction(data.currentActionId) ?? ReplacementFor(data.currentActionId, database) : null;
            if (action != null) session.Runner.TryResume(action, data.actionElapsed);
            // An area or dungeon fight carries on from where it stopped.
            session.Combat.RestoreFight(data);
            return session;
        }

        /// <summary>
        /// An action a save was running that no longer exists: fishing used to be one action per fish
        /// ("fishing.trout"), and those saves carry on casting with whatever rod is equipped.
        /// </summary>
        internal static SkillAction ReplacementFor(string actionId, SkillDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(actionId)) return null;
            int dot = actionId.IndexOf('.');
            if (dot <= 0) return null;
            // "herbalism.silkgrass" carries on as "herbalism.frostlace".
            if (ReplacedItems.TryGet(actionId.Substring(dot + 1), out var now) &&
                database.FindAction(actionId.Substring(0, dot + 1) + now.id) is { } successor) return successor;
            var skill = database.Get(actionId.Substring(0, dot));
            return skill?.Actions.FirstOrDefault(a => a != null && a.CatchesFromTool);
        }

        public bool SellItem(string itemId, long quantity, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || item.BaseValue <= 0 || quantity <= 0 || Inventory.Count(itemId) < quantity) return false;
            long value = SellPrice(quantity, item.BaseValue);
            if (!Inventory.TryRemove(itemId, quantity)) return false;
            AddGold(value);
            return true;
        }

        /// <summary>What selling this many of an item pays, with the Market's bonus. Never overflows.</summary>
        public long SellPrice(long quantity, long baseValue)
        {
            long value = quantity > long.MaxValue / Math.Max(1, baseValue) ? long.MaxValue : quantity * baseValue;
            int percent = TownBonuses.SellPercent(Town);
            return percent <= 0 || value > long.MaxValue / 200 ? value : (value * (100 + percent) + 50) / 100;
        }

        /// <summary>What a shop offer costs after the Market's discount (never below 1).</summary>
        public int ShopPrice(int baseCost)
        {
            int percent = TownBonuses.ShopDiscountPercent(Town);
            return percent <= 0 ? baseCost : Math.Max(1, (int)(((long)baseCost * (100 - percent) + 50) / 100));
        }

        /// <summary>
        /// Gives gold or items from the bank toward a building's next need. Takes as much as the bank, the gold and the
        /// need allow, up to <paramref name="amount"/>; returns how much was given (0 when nothing could be).
        /// </summary>
        public long DonateToTown(string buildingId, int need, long amount)
        {
            var needs = Town.NextNeeds(buildingId);
            if (need < 0 || need >= needs.Count || amount <= 0) return 0;
            if (!needs[need].IsGold && TradeRules.IsItemLocked(this, needs[need].ItemId)) return 0; // a locked item is never given away
            long give = Math.Min(amount, Town.Remaining(buildingId, need));
            give = Math.Min(give, needs[need].IsGold ? Gold : Inventory.Count(needs[need].ItemId));
            if (give <= 0) return 0;
            if (needs[need].IsGold)
            {
                Gold -= give;
                GoldChanged?.Invoke(Gold);
            }
            else if (!Inventory.TryRemove(needs[need].ItemId, give)) return 0;
            return Town.Give(buildingId, need, give);
        }

        public bool ConsumeFood(string itemId, SkillDatabase database)
        {
            var food = database != null ? database.FindItem(itemId) : null;
            if (food == null || !food.HasSkillBuff || Inventory.Count(itemId) <= 0 || !Inventory.TryRemove(itemId, 1)) return false;
            FoodBuffSkillId = food.SkillBuffSkillId;
            FoodBuffXpPercent = food.SkillBuffXpPercent;
            FoodBuffActionSpeedPercent = food.SkillBuffActionSpeedPercent;
            FoodBuffRemainingSeconds = food.SkillBuffDurationSeconds * (100 + TownBonuses.MealLengthPercent(Town)) / 100f;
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

        /// <summary>What the player is training now: the running action, a fight, or crops left growing. "" when idle.</summary>
        public string ActiveSkillId
        {
            get
            {
                string skillId = Runner.Current?.Skill?.Id;
                if (string.IsNullOrEmpty(skillId) && Combat.IsActive) skillId = Combat.ActiveSkillId;
                if (string.IsNullOrEmpty(skillId) && Farming.HasPlantedPlots) skillId = "farming";
                return skillId ?? "";
            }
        }

        // True once the running action has finished at least once since it was started.
        private bool actionPaidOff;

        /// <summary>
        /// The level campmates learn at from the player: their level in the skill they are training. 0 for
        /// combat and farming, and until the running action has finished once, so one that is always
        /// started over teaches nobody.
        /// </summary>
        public int TeachingLevel =>
            actionPaidOff && CampTraining.IsShared(Runner.Current?.Skill?.Id) ? Skills.GetLevel(Runner.Current.Skill.Id) : 0;

        private int FoodXpBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffXpPercent : 0;

        private int FoodActionSpeedBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffActionSpeedPercent : 0;

        public bool HasSkillMastery(string milestoneId) =>
            !string.IsNullOrEmpty(milestoneId) && earnedSkillMasteryIds.Contains(milestoneId);

        private void OnSkillXpChanged(string skillId, int oldLevel, int newLevel)
        {
            if (newLevel <= oldLevel || skillDatabase == null) return;
            bool earnedNewMilestone = false;
            foreach (var milestone in SkillMasteryCatalog.ForSkill(skillDatabase, skillId))
            {
                if (milestone.RequiredLevel > newLevel || !earnedSkillMasteryIds.Add(milestone.Id)) continue;
                AddMasteryBonus(milestone);
                earnedNewMilestone = true;
            }
            if (earnedNewMilestone) SkillMasteryChanged?.Invoke();
        }

        private void RestoreEarnedSkillMastery(IEnumerable<string> legacyEarnedIds)
        {
            if (legacyEarnedIds == null || skillDatabase == null) return;
            foreach (string id in legacyEarnedIds)
            {
                var milestone = SkillMasteryCatalog.Find(skillDatabase, id);
                if (milestone == null || !earnedSkillMasteryIds.Add(milestone.Id)) continue;
                AddMasteryBonus(milestone);
            }
        }

        private void AddMasteryBonus(SkillMasteryMilestone milestone)
        {
            skillMasteryBonuses.TryGetValue(milestone.SkillId, out var current);
            skillMasteryBonuses[milestone.SkillId] = (current.xp + milestone.XpBonusPercent,
                current.speed + milestone.SpeedBonusPercent, current.yield + milestone.YieldBonusPercent);
        }

        public int ExtraXpBonusPercent(string skillId) =>
            SkillEvents.XpBonusFor(skillId) + Goals.XpBonusFor(skillId) + TownBonuses.SkillXpPercent(Town, skillId) + (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.xp : 0)
            + Tools.XpBonusFor(skillId);

        public int ExtraActionSpeedBonusPercent(string skillId) =>
            SkillEvents.SpeedBonusFor(skillId) + Camp.SpeedBonusFor(skillId) + MasterySpeedBonusPercent(skillId)
            + (skillId == "woodcutting" && Skills.GetLevel(skillId) >= 72 ? 3 : 0);

        private int MasterySpeedBonusPercent(string skillId) =>
            (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.speed : 0) + Tools.SpeedBonusFor(skillId);

        /// <summary>Moves the surge on; in a farming surge the planted crops grow faster for exactly as long as it runs.</summary>
        public void TickSkillEvents(float deltaSeconds, string activeSkillId)
        {
            var surge = SkillEvents.Current;
            float before = surge?.RemainingSeconds ?? 0f;
            SkillEvents.Tick(deltaSeconds, activeSkillId);
            if (surge?.SkillId == "farming") Farming.GrowDuringSurge(before - surge.RemainingSeconds, surge.GrowthRate);
        }

        /// <summary>How many times as fast crops are growing right now (1 without a farming surge).</summary>
        public double CropGrowthRate => SkillEvents.IsActive && SkillEvents.Current.SkillId == "farming" ? SkillEvents.Current.GrowthRate : 1;

        /// <summary>Real time until a plot is ripe, allowing for the surge ending first.</summary>
        public TimeSpan TimeUntilRipe(int plotIndex, DateTime nowUtc)
        {
            double growth = TimeSpan.FromTicks(Farming.GetPlot(plotIndex).nextHarvestUtcTicks - nowUtc.ToUniversalTime().Ticks).TotalSeconds;
            double rate = CropGrowthRate;
            if (growth <= 0 || rate <= 1) return TimeSpan.FromSeconds(Math.Max(0, growth));
            double surge = SkillEvents.Current.RemainingSeconds;
            return TimeSpan.FromSeconds(growth <= surge * rate ? growth / rate : growth - surge * (rate - 1));
        }

        /// <summary>Where this skill's XP boost comes from, with each part's percent, for tooltips.</summary>
        public List<(string source, int percent)> XpBonusSources(string skillId)
        {
            var sources = new List<(string, int)>();
            void Add(string name, int percent) { if (percent > 0) sources.Add((name, percent)); }
            Add("Mastery", skillMasteryBonuses.TryGetValue(skillId ?? "", out var mastery) ? mastery.xp : 0);
            Add("Tool upgrades", Tools.XpBonusFor(skillId));
            Add("Gear", Equipment.SkillXpBonusPercent(skillId, skillDatabase));
            Add("Meal", FoodXpBonusPercent(skillId));
            Add("Skill surge", SkillEvents.XpBonusFor(skillId));
            Add("Camp goal", Goals.XpBonusFor(skillId));
            Add(TownBonuses.SharedHelps(Town, skillId) ? "Town (with the host's)" : "Town", TownBonuses.SkillXpPercent(Town, skillId));
            return sources;
        }

        /// <summary>Why actions in this skill are faster than normal, in plain words: "Mastery", "gear", "campmate"...</summary>
        public List<string> SpeedBonusSources(string skillId)
        {
            var sources = new List<string>();
            if (skillMasteryBonuses.TryGetValue(skillId ?? "", out var mastery) && mastery.speed > 0) sources.Add("Mastery");
            if (Tools.SpeedBonusFor(skillId) > 0) sources.Add("tool upgrades");
            if (Equipment.ActionSpeedBonusPercent(skillId, skillDatabase) > 0) sources.Add("gear");
            if (FoodActionSpeedBonusPercent(skillId) > 0) sources.Add("meal");
            if (SkillEvents.SpeedBonusFor(skillId) > 0) sources.Add("surge");
            if (Camp.SpeedBonusFor(skillId) > 0) sources.Add("campmate");
            return sources;
        }

        public int ExtraYieldBonusPercent(string skillId) =>
            (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.yield : 0) + Tools.YieldBonusFor(skillId)
            + TownBonuses.YieldPercent(Town, skillId);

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
            int unitGold = ShopPrice(offer.GoldCost);
            long quantity = (long)offer.UnitsPerPurchase * purchaseCount;
            long cost = (long)unitGold * purchaseCount;
            if (Gold < cost || !Inventory.CanAdd(itemId) || !Inventory.Add(itemId, quantity)) return false;
            Gold -= cost;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        /// <summary>Buys the next tool upgrade rank of a skill: gold and the materials leave, the bonus is permanent. False (nothing changes) when anything is missing.</summary>
        public bool BuyToolUpgrade(string upgradeId)
        {
            var upgrade = ToolUpgrades.Find(skillDatabase, upgradeId);
            if (upgrade == null || Tools.WhatIsMissing(upgrade, Skills.GetLevel(upgrade.SkillId), Gold, Inventory, skillDatabase).Count > 0) return false;
            // Gold is only taken once every material was really removed; otherwise give back what was taken.
            var taken = new List<ToolUpgradeCost>();
            foreach (var cost in upgrade.Materials)
            {
                if (!Inventory.TryRemove(cost.ItemId, cost.Count))
                {
                    foreach (var back in taken) Inventory.AddSilently(back.ItemId, back.Count);
                    return false;
                }
                taken.Add(cost);
            }
            Gold -= upgrade.GoldCost;
            Tools.Grant(upgrade.Id);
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

        /// <summary>Takes gold out of the bank for the trade vault. False (nothing taken) if there is not that much.</summary>
        internal bool TakeGold(long amount)
        {
            if (amount < 0 || Gold < amount) return false;
            if (amount == 0) return true;
            Gold -= amount;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        /// <summary>Gold coming back to the player (a cancelled offer, a trade): not earned, so it must never go through AddGold, which counts as earnings.</summary>
        internal void GiveGold(long amount)
        {
            if (amount <= 0) return;
            Gold = long.MaxValue - Gold < amount ? long.MaxValue : Gold + amount;
            GoldChanged?.Invoke(Gold);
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
                actionElapsed = Runner.Elapsed, foodBuffSkillId = FoodBuffSkillId, foodBuffXpPercent = FoodBuffXpPercent,
                foodBuffActionSpeedPercent = FoodBuffActionSpeedPercent, foodBuffRemainingSeconds = FoodBuffRemainingSeconds };
            foreach (var (id, xp) in Skills.All) data.skills.Add(new SkillXpEntry { id = id, xp = xp });
            foreach (var (id, count) in Inventory.All) data.items.Add(new ItemCountEntry { id = id, count = count });
            foreach (var pending in Combat.PendingLoot)
                data.pendingCombatLoot.Add(new ItemCountEntry { id = pending.item.Id, count = pending.quantity });
            foreach (var entry in Equipment.All) data.equipment.Add(entry);
            foreach (var pair in Combat.Records) data.combatRecords.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            foreach (var plot in Farming.AllPlots) data.farmingPlots.Add(plot);
            foreach (var quest in Quests.AllProgress) data.quests.Add(quest);
            foreach (var building in Town.All) data.town.Add(building);
            foreach (var gift in Town.Donations) data.townDonations.Add(gift);
            // Keep the original JSON key so existing profiles retain previously earned milestones.
            data.permanentSkillUpgradeIds.AddRange(earnedSkillMasteryIds);
            data.toolUpgradeIds.AddRange(Tools.OwnedIds);
            Trade.Save(data);
            Goals.Save(data);
            Combat.SaveFight(data);
            return data;
        }
    }
}
