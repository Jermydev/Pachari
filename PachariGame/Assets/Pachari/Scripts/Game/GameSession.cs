using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Live state for one profile and its save conversion.</summary>
    public partial class GameSession
    {
        public int Slot { get; }
        public string ProfileName { get; }
        /// <summary>A random name for this profile that never changes. Trades and raid supplies name the host's profile by it, because one player may host with several.</summary>
        public string ProfileId { get; private set; }
        // Which PCs wrote this profile and how often (see SaveSystem). Every save shares this list, so the count goes on.
        private List<SaveWriterEntry> writtenBy = new();
        public DateTime CreatedUtc { get; }
        public PlayerSkills Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public ProfileStatistics Statistics { get; } = new();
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
        /// <summary>The latest time ever seen on the clock: daily and weekly rewards and time away count only past it.</summary>
        public ClockMark TimeMark { get; } = new();
        /// <summary>The time crops go by, planted and harvested. Never the bare clock: put back, it would let the time away ripen new crops at once.</summary>
        public DateTime CropTimeUtc => TimeMark.Observe(DateTime.UtcNow);
        /// <summary>Weekend raids: trophies, the camp's supplies and the fight the player is in.</summary>
        public Raids Raids { get; }
        /// <summary>The Endless Tower: alone, floor after floor, for pride.</summary>
        public EndlessTower Tower { get; }
        /// <summary>Permanent tool upgrades bought in the shop.</summary>
        public ToolUpgrades Tools { get; } = new();
        /// <summary>Outfits and dyes: looks only.</summary>
        public Wardrobe Wardrobe { get; } = new();
        /// <summary>The beginner tips of a new profile.</summary>
        public BeginnerGuide Guide { get; } = new();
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
            Slot = slot; ProfileName = HeroNames.Plain(profileName); CreatedUtc = createdUtc;
            ProfileId = Guid.NewGuid().ToString("N").Substring(0, 16);
            skillDatabase = database;
            Skills.XpChanged += OnSkillXpChanged;
            Inventory.SellsOnArrival = ShouldSellOnArrival;
            Inventory.ArrivalHandler = SellOnArrival;
            SkillEvents = new SkillEventManager(database);
            Camp = new CampTraining(Skills, database);
            Raids = new Raids(this, database, AddGold) { Mark = TimeMark };
            Tower = new EndlessTower(this, database, AddGold) { Mark = TimeMark };
            Goals.Mark = TimeMark;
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
            Combat.Upgrades = Tools;
            Combat.PotionWays = potion => PotionPlaces.Ways(this, database, potion);
            Combat.PassingSpeedBonus = skill => SkillEvents.SpeedBonusFor(skill) + Camp.SpeedBonusFor(skill);
            WireGear();
            WireMaxedSkills();
            WireComfort();
            WireAlchemy();
            Merchant = new TravelingMerchant(database, this);
            Quests = new QuestJournal(Skills, Inventory, database, amount => AddGold(amount + amount * TownBonuses.QuestGoldPercent(Town) / 100),
                countToGive: CountToGive) { TowerFloor = () => Tower.BestFloor, FullCauldrons = () => Cauldrons.All.Count(c => c.State != CauldronState.Empty), IsInUse = IsInUse, TownLevel = Town.GetLevel };
            Cauldrons.Filled += Quests.CheckStanding;
            Town.LevelChanged += (_, _) => Quests.CheckStanding();
            Inventory.ItemAdded += (id, _, _) => Statistics.RecordFound(id);
            Inventory.Marks.Sold += (id, _, _) => Statistics.RecordFound(id); // sold on arrival: it never reaches the bank, but it was found
            Farming.HarvestCompleted += (crop, cycles, seedsReturned) =>
            {
                Statistics.RecordActions("farming", cycles);
                Statistics.RecordFound(crop.ProduceItem.Id, "farming");
                if (seedsReturned) Statistics.RecordFound(crop.SeedItem.Id, "farming");
            };
            Runner.Completed += Quests.RecordAction;
            Runner.Completed += (action, count) => Statistics.RecordActions(action.Skill.Id, count);
            Runner.Completed += Goals.RecordAction;
            Runner.CurrentChanged += _ => actionPaidOff = false;
            Runner.Completed += (_, _) => actionPaidOff = true;
            Runner.ResourcesChanged += (action, _, deltas) =>
            {
                if (action == null) return;
                foreach (var change in deltas)
                {
                    if (change.Value.Gained <= 0) continue;
                    Statistics.RecordFound(change.Key, action.Skill.Id);
                }
                // Potions made by hand count like those from a cauldron.
                if (action.Skill.Id == Game.Cauldrons.SkillId && action.Item != null && deltas.TryGetValue(action.Item.Id, out var made)) Stats.Add(GameStats.PotionsBrewed, made.Gained);
            };
            Combat.EnemyDefeated += enemy =>
            {
                Quests.RecordEnemyDefeat(enemy, Combat.ActiveSkillId);
                Statistics.RecordActions(Combat.ActiveSkillId, 1);
            };
            Combat.EnemyEncountered += enemy => Statistics.RecordMonster(enemy, Combat.ActiveSkillId);
            Combat.LootDiscovered += item => Statistics.RecordFound(item, Combat.ActiveSkillId);
            Combat.DefenceTrained += () => Statistics.RecordActions("defence", 1);
            WireContent(database);
        }
        /// <summary>Plain lines about what loading an older save changed in the gear worn, for the welcome window.</summary>
        public List<string> LoadNotes { get; } = new();
        public const string ArmourByStyleNote = "Armor asks for your level in its own fighting style now: Melee for metal, Ranged for leather, Magic for cloth. "
            + "What you wear stays on. If you take it off, you need that level to put it on again.";

        public const string StarterPotionId = "tiny_health_potion";
        public const int StarterPotionCount = 25;

        public static GameSession CreateNew(int slot, string profileName, DateTime nowUtc, SkillDatabase database = null)
        {
            var session = new GameSession(slot, profileName, nowUtc, database);
            if (slot >= 0) StoryNames.For(session); // not the made-up friends of a test party
            session.Guide.Start(); // only new profiles get the beginner tips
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
            StoryNames.For(session);
            session.TimeMark.Restore(Math.Max(data.clockMarkUtcTicks, data.lastSavedUtcTicks));
            if (!string.IsNullOrEmpty(data.profileId)) session.ProfileId = data.profileId;
            if (data.writtenBy != null) session.writtenBy = new List<SaveWriterEntry>(data.writtenBy);
            session.Gold = Math.Max(0, data.gold);
            session.Statistics.Restore(data.statistics);
            session.RestoreFoodBuff(data);
            session.Wardrobe.Restore(data.ownedLooks, data.wornOutfit, data.wornDye);
            session.Tools.Restore(session.UpgradesNow(data), database, data.potionLimitLess); // before the items: it says how big the bank is
            session.FitBank();
            if (BankSpace.OldGoldSpent(data.extraBankSlots, data.toolUpgradeIds) is > 0 and var paidBack)
            {
                session.GiveGold(paidBack);
                session.LoadNotes.Add($"Bank space is new: your bank has {session.Inventory.Capacity} slots now, and gathering and crafting skills give you more in the Shop. Your old slots were paid back: {paidBack:N0} gold.");
            }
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
                    if (database?.FindItem(id) is { } item) session.Combat.RestoreLoot(item, (int)Math.Min(int.MaxValue, entry.count * each));
                    else session.Trade.GiveBack(entry.id, entry.count); // not a loot item any more: paid out or banked like the rest
                }
            session.RestoreEarnedSkillMastery(data.permanentSkillUpgradeIds);
            double awaySeconds = data.lastSavedUtcTicks > 0
                ? Math.Max(0, (session.TimeMark.Observe(DateTime.UtcNow) - data.LastSavedUtc).TotalSeconds) : 0;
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
                    int level = session.Combat.WornLevel(owner, item);
                    if (session.Equipment.Restore(owner, entry.slot, itemId, database, level)) continue;
                    if (RetiredItems.Contains(itemId) && item == null)
                    {
                        session.AddGold(RetiredItems.ValueOf(itemId));
                        continue;
                    }
                    if (entry.slot == EquipmentSlot.Potion || entry.slot == EquipmentSlot.Bait || entry.slot == EquipmentSlot.Ammo) continue; // a pick of which stack to use, not an item
                    // Old saves may contain level-gated gear that was equipped before the requirement existed.
                    if (item != null && item.Fits(owner, entry.slot))
                    {
                        session.Inventory.Set(item.Id, session.Inventory.Count(item.Id) + 1);
                        string needs = CombatManager.EquipmentLevelSkill(owner, item);
                        session.LoadNotes.Add($"Your {item.DisplayName} needs {database.Get(needs)?.DisplayName ?? needs} level {item.RequiredSkillLevel}, so it is in your bank now.");
                    }
                }
            if (!data.armourByStyleTold && session.Combat.WearsAboveLevel) session.LoadNotes.Add(ArmourByStyleNote);
            if (!data.stancesTold && session.Skills.GetLevel("defence") >= GuardRules.ToldFrom) session.LoadNotes.Add(GuardRules.Note);
            session.LoadNotes.AddRange(session.Combat.TidyHands());
            // A mark goes with the item when its name was replaced. Names nothing knows any more are dropped.
            List<string> MarkedNow(List<string> ids) => ids?.Select(ReplacedItems.NameNow)
                .Where(id => database == null || database.FindItem(id) != null).ToList();
            session.Inventory.Marks.Restore(MarkedNow(data.lockedItemIds), MarkedNow(data.autoSellItemIds));
            session.Guide.Restore(data.guideOn, data.guideStep, data.guideTip);
            session.Quests.Restore(data.quests, data.storyFrom, data.storyPlan);
            bool isOldStory = data.storyPlan < QuestJournal.TwelveActs;
            session.Quests.RestoreActNews(isOldStory ? QuestJournal.ActNow(data.actNews) : data.actNews);
            session.Quests.RestoreLastAct(data.lastActWaits);
            if (isOldStory && session.Quests.IsActFinished(1))
                session.LoadNotes.Add("The main story is longer now: twelve acts. You go on after the last boss you beat, and all you finished stays finished. Your journal tells it from the beginning.");
            session.Town.Restore(data.town);
            if (session.Town.RestoreDonations(data.townDonations) is > 0 and var sigils)
            {
                session.Trade.GiveBack(TownNeeds.Sigil, sigils);
                session.LoadNotes.Add($"The town needs fewer Hobgoblin Sigils now, so you got {sigils:N0} back.");
            }
            if (session.Town.GiftsConverted) session.LoadNotes.Add("The town asks for other goods now. What you gave counts in full.");
            session.RestoreContent(data);
            session.Raids.Restore(data);
            session.Tower.Restore(data);
            session.TellWhatWasCutShort(data);
            session.CatchUpLate();
            session.Trade.Restore(data);
            session.Farming.RestoreYieldLeftover(data.farmingYieldLeftover);
            session.Farming.PlotsTold = data.farmPlotsTold;
            session.RestoreAlchemy(data);
            if (data.version < 10) session.Farming.DropOldSurgeSpeed();
            if (data.version < 9)
            {
                var starterCrop = database?.Get("farming")?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
                if (starterCrop?.SeedItem != null && session.Inventory.Count(starterCrop.SeedItem.Id) == 0 && session.Inventory.CanAdd(starterCrop.SeedItem.Id))
                    session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            }
            if (data.statistics == null || data.version < SaveData.StatisticsVersion) session.SeedLegacyStatistics();
            var action = database != null ? database.FindAction(data.currentActionId) ?? ReplacementFor(data.currentActionId, database) : null;
            session.SupplyOldBrew(data, action, awaySeconds);
            if (action != null) session.Runner.TryResume(action, data.actionElapsed);
            // An area or dungeon fight carries on from where it stopped.
            session.Combat.FillHealth();
            session.Combat.RestoreFight(data);
            session.RestoreComfort(data);
            session.Merchant.Restore(data, awaySeconds);
            session.TellNewFightNumbers(data);
            session.NoteWhatIsOwned(data);
            return session;
        }

        /// <summary>
        /// Older versions did not write down everything the player found. What the save itself still tells of is noted now, so
        /// that selling it does not make it unknown again.
        /// </summary>
        private void NoteWhatIsOwned(SaveData data)
        {
            void Had(string id)
            {
                id = ReplacedItems.NameNow(id ?? "");
                if (skillDatabase?.FindItem(id) != null) Statistics.RecordFound(id);
            }
            foreach (var (id, _) in Inventory.All) Had(id);
            foreach (var worn in Equipment.All) Had(worn.itemId);
            if (data.soldLately != null) foreach (var sale in data.soldLately) Had(sale?.itemId);
            if (data.gearSets != null) foreach (var set in data.gearSets) if (set?.pieces != null) foreach (var piece in set.pieces) Had(piece.itemId);
        }

        private string leftDungeonAtClose = "";
        private string GroupDungeonName => Raids.Fighter?.Boss is { IsDungeon: true } dungeon ? dungeon.Name : null;

        /// <summary>Called right before the game lets go of the camp, which ends a dungeon with friends: the last save still names it.</summary>
        internal void NoteGroupDungeon() => leftDungeonAtClose = GroupDungeonName ?? leftDungeonAtClose;

        // A dungeon with friends and a climb in the tower end when the game is closed: the next start says so, and what was kept.
        private void TellWhatWasCutShort(SaveData data)
        {
            if (!string.IsNullOrEmpty(data.closedInDungeon))
                LoadNotes.Add($"The game was closed or the PC slept while you were in {data.closedInDungeon} with your friends, so you left that fight. It paid you nothing, and you lost nothing but the potions you drank.");
            if (data.closedInTower)
                LoadNotes.Add("The game was closed or the PC slept during your climb in the Endless Tower, so that climb is over. " + (data.closedAfterFloors == 0 ? "You had not beaten a floor yet, and you lost nothing."
                    : $"You keep the gold, the XP and the rewards of the {(data.closedAfterFloors == 1 ? "floor" : $"{data.closedAfterFloors} floors")} you beat."));
        }

        private void SeedLegacyStatistics()
        {
            foreach (var (id, _) in Inventory.All) Statistics.RecordFound(id);
            foreach (var entry in Equipment.All) Statistics.RecordFound(entry.itemId, entry.skillId);
            foreach (var pending in Combat.PendingLoot) Statistics.RecordFound(pending.item.Id, "combat");
            if (skillDatabase == null) return;

            foreach (var plot in Farming.AllPlots)
            {
                var seed = Farming.GetCrop(plot.cropId)?.SeedItem;
                if (seed != null) Statistics.RecordFound(seed.Id, "farming");
            }

            var knownItems = new HashSet<string>(Statistics.FoundItemIds, StringComparer.Ordinal);
            foreach (var skill in skillDatabase.Skills)
            {
                if (skill == null) continue;
                void AttributeOwned(ItemDefinition item)
                {
                    if (item != null && knownItems.Contains(item.Id)) Statistics.RecordFound(item.Id, skill.Id);
                }
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    AttributeOwned(action.Item);
                    foreach (var drop in action.Byproducts) AttributeOwned(drop.item);
                    foreach (var drop in action.ChanceDrops) AttributeOwned(drop.item);
                    foreach (var table in action.RodTables)
                        foreach (var entry in table.catches) AttributeOwned(entry.item);
                }
                foreach (var crop in skill.Crops)
                {
                    AttributeOwned(crop?.SeedItem);
                    AttributeOwned(crop?.ProduceItem);
                }
            }

            var enemies = skillDatabase.CombatAreas.SelectMany(area => area.Enemies)
                .Concat(skillDatabase.Dungeons.SelectMany(dungeon => dungeon.Waves.Select(wave => wave.Enemy)));
            foreach (var enemyId in enemies.Where(enemy => enemy != null).Select(enemy => enemy.Id).Distinct())
                if (!string.IsNullOrEmpty(enemyId) && Combat.Records.TryGetValue(enemyId, out long kills))
                    Statistics.RecordMonster(enemyId, count: kills);
        }

        public void TrackOnlineTime(double seconds)
        {
            Statistics.RecordPlaytime(seconds);
            string active = ActiveSkillId;
            Statistics.RecordTime(active, seconds, offline: false);
            if (Combat.IsActive) Statistics.RecordTime("defence", seconds, offline: false);
            if (active != "farming" && Farming.HasPlantedPlots) Statistics.RecordTime("farming", seconds, offline: false);
        }

        public OfflineReport ApplyOfflineProgress(DateTime lastSavedUtc, DateTime nowUtc)
        {
            // At each midnight on the way the day's bounties and camp tasks change, so work counts for the day it was done.
            var maxed = WatchMaxedWhileAway(lastSavedUtc, nowUtc);
            var closest = WatchClosestFight();
            Brews.Asleep = true; // they wait while the game is closed
            OfflineReport report;
            try { report = OfflineProgress.Apply(Runner, Skills, Inventory, lastSavedUtc, nowUtc, Combat, NewDayAway); }
            finally { Brews.Asleep = false; }
            BrewWhileAway(report);
            report.StoppedFight = StoppedFight;
            StoppedFight = null; // told once
            Bounties.Tick(nowUtc.ToLocalTime());
            Goals.NewDayAway(nowUtc);
            string actionSkill = report.Action?.Skill?.Id;
            Statistics.RecordTime(actionSkill, report.TimeActive.TotalSeconds, offline: true);
            if (report.Fight is { } fight)
            {
                Statistics.RecordTime(fight.Style, fight.SecondsFought, offline: true);
                Statistics.RecordTime("defence", fight.SecondsFought, offline: true);
            }
            if (Farming.HasPlantedPlots && actionSkill != "farming")
                Statistics.RecordTime("farming", report.TimeAway.TotalSeconds, offline: true);
            void OnHarvest(string itemId, long amount) => report.AddHarvest(itemId, amount);
            Farming.Harvested += OnHarvest;
            try { Farming.Tick(nowUtc); }
            finally { Farming.Harvested -= OnHarvest; }
            maxed(report);
            closest(report);
            return report;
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

        /// <summary>The player sold something or bought something from a shop or the merchant (for a sound).</summary>
        public event System.Action Traded;

        public bool SellItem(string itemId, long quantity, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || item.BaseValue <= 0 || quantity <= 0 || Inventory.Count(itemId) < quantity) return false;
            if (Inventory.IsLocked(itemId)) return false; // a locked item never sells
            long value = SellPrice(quantity, item.BaseValue);
            if (!Inventory.TryRemove(itemId, quantity)) return false;
            AddGold(value);
            SoldLately.Record(itemId, quantity, value, DateTime.UtcNow);
            HasSold = true;
            Traded?.Invoke();
            return true;
        }

        /// <summary>Something was sold by hand since the profile was opened (for the beginner tip about selling).</summary>
        public bool HasSold { get; private set; }

        /// <summary>True if the player locked this item. Selling, trading and donating must check it.</summary>
        public bool IsLocked(string itemId) => Inventory.IsLocked(itemId);

        // Automatic selling is off while the player is buying, so a purchase always reaches the bank.
        private bool buying;

        internal bool AddBought(string itemId, long quantity)
        {
            buying = true;
            try { return Inventory.CanAdd(itemId) && Inventory.Add(itemId, quantity); }
            finally { buying = false; }
        }

        /// <summary>
        /// Whether a new arrival of this item turns into gold: it is marked, not locked, not worn, and the bank has as many as
        /// the quests of now still need.
        /// </summary>
        public bool ShouldSellOnArrival(string itemId) => IsForSaleOnArrival(itemId) && Quests.MissingOf(itemId) == 0;

        private bool IsForSaleOnArrival(string itemId)
        {
            if (buying || !Inventory.Marks.IsAutoSell(itemId) || Inventory.IsLocked(itemId)) return false;
            var item = skillDatabase?.FindItem(itemId);
            if (item == null || item.BaseValue <= 0) return false;
            return !Equipment.Wears(itemId);
        }

        /// <summary>
        /// What goods from an older save are now: a renamed item becomes the new one, and a retired one is sold for what it
        /// was worth. False when nothing is left to bank.
        /// </summary>
        internal bool BringUpToDate(ref string itemId, ref long count)
        {
            if (ReplacedItems.TryGet(itemId, out var now)) { itemId = now.id; count *= now.count; }
            if (!RetiredItems.Contains(itemId) || skillDatabase?.FindItem(itemId) != null) return true;
            AddGold(count * RetiredItems.ValueOf(itemId));
            return false;
        }

        internal bool IsQuestTarget(string itemId) => Quests.Wants(itemId);

        // Says how many were sold. Of a big arrival, such as a night's work, the quests keep what they still need.
        private long SellOnArrival(string itemId, long quantity)
        {
            if (!IsForSaleOnArrival(itemId)) return 0;
            long missing = Quests.MissingOf(itemId);
            if (missing > 0 && Inventory.IsFull && Inventory.Count(itemId) == 0) return 0; // no slot for what is kept: it all waits, as any other item does
            quantity -= missing;
            if (quantity <= 0) return 0;
            long gold = SellPrice(quantity, skillDatabase.FindItem(itemId).BaseValue); // with the Market, like any other sale
            AddGold(gold);
            Inventory.Marks.RecordSale(itemId, quantity, gold);
            SoldLately.Record(itemId, quantity, gold, DateTime.UtcNow, auto: true);
            return quantity;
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

        /// <summary>The next level of a building waits for nothing, and everything it still asks for lies in the bank and in the purse. What the player uses in a slot does not count: it is only given after a question.</summary>
        public bool CanPayBuilding(string buildingId)
        {
            var needs = Town.NextNeeds(buildingId);
            if (!TownConditions.MayRise(this, buildingId)) return false;
            for (int i = 0; i < needs.Count; i++)
            {
                long left = Town.Remaining(buildingId, i);
                if (left > 0 && (needs[i].IsGold ? Gold : TradeRules.IsItemLocked(this, needs[i].ItemId) || IsInUse(needs[i].ItemId) ? 0 : CountToGive(needs[i].ItemId)) < left) return false;
            }
            return needs.Count > 0;
        }

        /// <summary>
        /// How many of an item can go to the town, into an upgrade or to a quest: all in the bank, but for the last piece of gear that a saved
        /// gear set needs. (What is worn is not in the bank.)
        /// </summary>
        public long CountToGive(string itemId)
        {
            long count = Inventory.Count(itemId);
            if (count <= 0 || Equipment.Wears(itemId) || skillDatabase?.FindItem(itemId) is not { IsEquipment: true, IsAmmo: false, IsBait: false }) return count;
            foreach (var set in GearSets.All)
                foreach (var piece in set.Pieces)
                    if (piece.itemId == itemId) return count - 1;
            return count;
        }

        /// <summary>
        /// Gives gold or items from the bank toward a building's next need. Takes as much as the bank, the gold and the
        /// need allow, up to <paramref name="amount"/>; returns how much was given (0 when nothing could be).
        /// </summary>
        /// <param name="alsoInUse">The player said yes to giving the potions, arrows or bait in their slot.</param>
        public long DonateToTown(string buildingId, int need, long amount, bool alsoInUse = false)
        {
            var needs = Town.NextNeeds(buildingId);
            if (need < 0 || need >= needs.Count || amount <= 0 || !TownConditions.MayRise(this, buildingId)) return 0;
            if (!needs[need].IsGold && TradeRules.IsItemLocked(this, needs[need].ItemId)) return 0; // a locked item is never given away
            if (!needs[need].IsGold && !alsoInUse && IsInUse(needs[need].ItemId)) return 0;
            long give = Math.Min(amount, Town.Remaining(buildingId, need));
            give = Math.Min(give, needs[need].IsGold ? Gold : CountToGive(needs[need].ItemId));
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
            if (food == null || !food.HasSkillBuff || Inventory.Count(itemId) <= 0 || Inventory.IsLocked(itemId) || !Inventory.TryRemove(itemId, 1)) return false; // a locked meal is never eaten without asking
            FoodBuffSkillId = food.SkillBuffSkillId;
            FoodBuffXpPercent = food.SkillBuffXpPercent;
            FoodBuffActionSpeedPercent = food.SkillBuffActionSpeedPercent;
            FoodBuffRemainingSeconds = food.SkillBuffDurationSeconds * (100 + TownBonuses.MealLengthPercent(Town) + Tools.SharedSum(UpgradeKind.MealLength) + MealGearPercent(FoodBuffSkillId)) / 100f;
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
            Quests?.OnLevelUp();
            bool earnedNewMilestone = false;
            foreach (var milestone in SkillMasteryCatalog.ForSkill(skillDatabase, skillId))
            {
                if (milestone.RequiredLevel > newLevel || !earnedSkillMasteryIds.Add(milestone.Id)) continue;
                AddMasteryBonus(milestone);
                earnedNewMilestone = true;
            }
            if (earnedNewMilestone) SkillMasteryChanged?.Invoke();
        }

        /// <summary>
        /// The debug tools' reset: the skill goes back to level 1, and everything its level alone gave goes with it (Mastery, the
        /// bonuses chosen in it, the level goals with their dye and secret recipe, the card of level 99). Titles and achievements
        /// stay. Only the reset comes here: a level lost by falling takes nothing away.
        /// </summary>
        public void ResetSkill(string skillId)
        {
            Skills.SetXp(skillId, 0);
            foreach (var milestone in SkillMasteryCatalog.ForSkill(skillDatabase, skillId)) earnedSkillMasteryIds.Remove(milestone.Id);
            skillMasteryBonuses.Remove(skillId);
            Choices.Forget(skillId);
            LevelGoals.Forget(skillId);
            foreach (var recipe in SecretRecipes.All)
                if (recipe.Source == SecretSource.Level && recipe.Target == skillId) Skills.ForgetRecipe(recipe.Id);
            Maxed.Forget(skillId);
            SkillMasteryChanged?.Invoke();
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

        // Asked for with every bit of XP, so kept until a level changes.
        private int relicBonus, relicBonusVersion = -1;
        private int RelicBonus
        {
            get
            {
                if (relicBonusVersion == Skills.LevelsVersion) return relicBonus;
                relicBonusVersion = Skills.LevelsVersion;
                return relicBonus = PachariRelic.Bonus(Skills, skillDatabase);
            }
        }

        public int ExtraXpBonusPercent(string skillId) =>
            SkillEvents.XpBonusFor(skillId) + Goals.XpBonusFor(skillId) + Camp.XpBonusFor(skillId) + TownBonuses.SkillXpPercent(Town, skillId) + Raids.XpBonusFor(skillId)
            + (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.xp : 0)
            + Tools.XpBonusFor(skillId) + RelicBonus + Companions.XpBonusFor(skillId) + GoalPerkOf(skillId, GearPerk.Xp);

        public int ExtraActionSpeedBonusPercent(string skillId) =>
            SkillEvents.SpeedBonusFor(skillId) + Camp.SpeedBonusFor(skillId) + Brews.SpeedFor(skillId) + MasterySpeedBonusPercent(skillId)
            + (skillId == "woodcutting" && Skills.GetLevel(skillId) >= 72 ? 3 : 0);

        private int MasterySpeedBonusPercent(string skillId) =>
            (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.speed : 0) + Tools.SpeedBonusFor(skillId)
            + Companions.SpeedBonusFor(skillId) + GoalPerkOf(skillId, GearPerk.Speed);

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
            Add("Level goals", LevelGoals.Sum(skillId, GearPerk.Xp));
            Add("Mastery choice", Choices.Sum(skillId, GearPerk.Xp));
            Add("Pachari", RelicBonus);
            Add("Tool upgrades", Tools.XpBonusFor(skillId));
            Add("Companion", Companions.XpBonusFor(skillId));
            Add("Gear", Equipment.SkillXpBonusPercent(skillId, skillDatabase));
            Add("Meal", FoodXpBonusPercent(skillId));
            Add("Skill surge", SkillEvents.XpBonusFor(skillId));
            Add("Camp task", Goals.XpBonusFor(skillId));
            Add("Working with friends", Camp.XpBonusFor(skillId));
            Add(TownBonuses.SharedHelps(Town, skillId) ? "Town (with the host's)" : "Town", TownBonuses.SkillXpPercent(Town, skillId));
            Add("Raid trophies", Raids.XpBonusFor(skillId));
            return sources;
        }

        /// <summary>Why actions in this skill are faster than normal, in plain words: "Mastery", "gear", "campmate"...</summary>
        public List<string> SpeedBonusSources(string skillId)
        {
            var sources = new List<string>();
            if (skillMasteryBonuses.TryGetValue(skillId ?? "", out var mastery) && mastery.speed > 0) sources.Add("Mastery");
            if (Tools.SpeedBonusFor(skillId) > 0) sources.Add("tool upgrades");
            if (Companions.SpeedBonusFor(skillId) > 0) sources.Add("companion");
            if (Equipment.ActionSpeedBonusPercent(skillId, skillDatabase) > 0) sources.Add("gear");
            if (FoodActionSpeedBonusPercent(skillId) > 0) sources.Add("meal");
            if (Brews.SpeedFor(skillId) > 0) sources.Add("brew");
            if (SkillEvents.SpeedBonusFor(skillId) > 0) sources.Add("surge");
            if (Camp.SpeedBonusFor(skillId) > 0) sources.Add("campmate");
            return sources;
        }

        public int ExtraYieldBonusPercent(string skillId) =>
            (skillMasteryBonuses.TryGetValue(skillId ?? "", out var bonus) ? bonus.yield : 0) + Tools.YieldBonusFor(skillId)
            + TownBonuses.YieldPercent(Town, skillId) + GoalPerkOf(skillId, GearPerk.Yield);

        private void RestoreFoodBuff(SaveData data)
        {
            if (data == null || string.IsNullOrEmpty(data.foodBuffSkillId) || data.foodBuffRemainingSeconds <= 0) return;
            double elapsed = data.lastSavedUtcTicks > 0 ? Math.Max(0, (TimeMark.Observe(DateTime.UtcNow) - data.LastSavedUtc).TotalSeconds) : 0;
            FoodBuffRemainingSeconds = (float)Math.Max(0, data.foodBuffRemainingSeconds - elapsed);
            if (FoodBuffRemainingSeconds <= 0) return;
            FoodBuffSkillId = data.foodBuffSkillId;
            FoodBuffXpPercent = Math.Max(0, data.foodBuffXpPercent);
            FoodBuffActionSpeedPercent = Math.Max(0, data.foodBuffActionSpeedPercent);
        }

        public bool BuyShopOffer(string itemId, int purchaseCount, SkillDatabase database)
        {
            if (purchaseCount > 99) return false;
            return BuyPacks(ShopCatalog.FindOffer(itemId, database), purchaseCount);
        }

        // Any number of packs of one offer.
        private bool BuyPacks(ShopOffer offer, int purchaseCount)
        {
            if (purchaseCount <= 0 || offer?.Item == null || offer.GoldCost <= 0 || WhyNotSold(offer.Item).Length > 0) return false;
            string itemId = offer.Item.Id;
            if (offer.Item.IsEquipment)
            {
                if (purchaseCount != 1 || Inventory.Count(itemId) > 0 || Equipment.Wears(itemId)) return false;
            }
            if (offer.UnitsPerPurchase > long.MaxValue / purchaseCount || offer.GoldCost > long.MaxValue / purchaseCount) return false;
            int unitGold = ShopPrice(offer.GoldCost);
            long quantity = (long)offer.UnitsPerPurchase * purchaseCount;
            long cost = (long)unitGold * purchaseCount;
            if (Gold < cost || !AddBought(itemId, quantity)) return false;
            Gold -= cost;
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
            return true;
        }

        /// <summary>The level an upgrade is measured by: the skill's, or the total level for one that helps everything.</summary>
        public int UpgradeLevel(ToolUpgrade upgrade) =>
            upgrade.IsForEverything ? Skills.TotalLevel(skillDatabase.Skills) : Skills.GetLevel(upgrade.SkillId);

        /// <summary>Everything stopping an upgrade, in plain words; empty when it can be bought.</summary>
        public List<string> MissingFor(ToolUpgrade upgrade) =>
            Tools.WhatIsMissing(upgrade, upgrade == null ? 0 : UpgradeLevel(upgrade), Gold, Inventory, skillDatabase, CountToGive);

        /// <summary>Buys an upgrade from the shop: gold and any materials leave, the bonus is permanent. False (nothing changes) when anything is missing.</summary>
        /// <param name="alsoInUse">The player said yes to giving the potions or arrows in their slot.</param>
        public bool BuyToolUpgrade(string upgradeId, bool alsoInUse = false)
        {
            var upgrade = ToolUpgrades.Find(skillDatabase, upgradeId);
            if (upgrade == null || MissingFor(upgrade).Count > 0) return false;
            if (!alsoInUse && upgrade.Materials.Any(c => IsInUse(c.ItemId))) return false;
            // Gold is only taken once every material was really removed; otherwise give back what was taken.
            var taken = new List<ToolUpgradeCost>();
            foreach (var cost in upgrade.Materials)
            {
                if (!Inventory.TryRemove(cost.ItemId, cost.Count))
                {
                    foreach (var back in taken) Inventory.PutBack(back.ItemId, back.Count);
                    return false;
                }
                taken.Add(cost);
            }
            Gold -= upgrade.GoldCost;
            Tools.Grant(upgrade, skillDatabase);
            FitBank();
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
            return true;
        }

        /// <summary>Buys an outfit or a dye and puts it on. False (nothing changes) when it is owned already or the gold is missing.</summary>
        public bool BuyLook(string id)
        {
            var item = Wardrobe.Find(id);
            if (item == null || Wardrobe.IsHunterLook(item) || Wardrobe.IsGoalLook(item) || Wardrobe.Owns(id) || !TakeGold(item.GoldCost)) return false;
            Wardrobe.Add(id);
            Wardrobe.Wear(id);
            Traded?.Invoke();
            return true;
        }

        // The bank is as big as the bank space steps owned make it.
        private void FitBank() => Inventory.AddSlots(BankSpace.StartSlots + Tools.BankSlots - Inventory.Capacity);

        public bool BuyMerchantOffer(string itemId, int quantity, int goldCost, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || quantity <= 0 || quantity > 99 || goldCost <= 0 || WhyNotSold(item).Length > 0) return false;
            if (item.IsEquipment && (quantity != 1 || Inventory.Count(itemId) > 0 || Equipment.Wears(itemId))) return false;
            if (Gold < goldCost || !AddBought(itemId, quantity)) return false;
            Gold -= goldCost;
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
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

        /// <summary>Gold changing hands in a trade, or coming back from one: it counts as held, not as earned.</summary>
        internal void GiveGold(long amount)
        {
            if (amount <= 0) return;
            Gold = long.MaxValue - Gold < amount ? long.MaxValue : Gold + amount;
            GoldChanged?.Invoke(Gold);
        }

        private void AddGold(long amount)
        {
            if (amount <= 0) return;
            Stats.Add(GameStats.GoldEarned, amount);
            GiveGold(amount);
        }

        /// <summary>A copy of everything, as if it had been saved at this time: opening it pays the time since then.</summary>
        public SaveData SaveDataAsOf(long utcTicks)
        {
            var data = ToSaveData(DateTime.UtcNow);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = utcTicks;
            return UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(data));
        }

        public SaveData ToSaveData(DateTime nowUtc)
        {
            var data = new SaveData { profileName = ProfileName, profileId = ProfileId, createdUtcTicks = CreatedUtc.Ticks, gold = Gold,
                lastSavedUtcTicks = TimeMark.Observe(nowUtc).Ticks, clockMarkUtcTicks = TimeMark.Ticks, currentActionId = Runner.Current != null ? Runner.Current.Id : "",
                writtenBy = writtenBy,
                actionElapsed = Runner.Elapsed, foodBuffSkillId = FoodBuffSkillId, foodBuffXpPercent = FoodBuffXpPercent,
                foodBuffActionSpeedPercent = FoodBuffActionSpeedPercent, foodBuffRemainingSeconds = FoodBuffRemainingSeconds };
            foreach (var (id, xp) in Skills.All) data.skills.Add(new SkillXpEntry { id = id, xp = xp });
            foreach (var (id, count) in Inventory.All) data.items.Add(new ItemCountEntry { id = id, count = count });
            foreach (var pending in Combat.PendingLoot)
                data.pendingCombatLoot.Add(new ItemCountEntry { id = pending.item.Id, count = pending.quantity });
            foreach (var entry in Equipment.All) data.equipment.Add(entry);
            foreach (var pair in Combat.Records) data.combatRecords.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            foreach (var plot in Farming.AllPlots) data.farmingPlots.Add(plot);
            data.farmPlotsTold = Farming.PlotsTold;
            Cauldrons.Save(data);
            Brews.Save(data);
            data.fightNumbersTold = data.armourByStyleTold = data.stancesTold = true;
            foreach (var pair in Farming.YieldLeftover) if (pair.Value > 0) data.farmingYieldLeftover.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            foreach (var quest in Quests.AllProgress) data.quests.Add(quest);
            data.actNews = Quests.ActNews;
            data.lastActWaits = Quests.LastActWaits;
            data.storyFrom = Quests.StoryFrom;
            data.storyPlan = QuestJournal.StoryPlan;
            foreach (var building in Town.All) data.town.Add(building);
            foreach (var gift in Town.Donations) data.townDonations.Add(gift);
            // Keep the original JSON key so existing profiles retain previously earned milestones.
            data.permanentSkillUpgradeIds.AddRange(earnedSkillMasteryIds);
            data.toolUpgradeIds.AddRange(Tools.OwnedIds);
            data.potionLimitLess = Tools.PotionLimitLess;
            data.ownedLooks.AddRange(Wardrobe.OwnedIds);
            data.wornOutfit = Wardrobe.OutfitId;
            data.wornDye = Wardrobe.DyeId;
            data.lockedItemIds.AddRange(Inventory.Marks.LockedIds);
            data.autoSellItemIds.AddRange(Inventory.Marks.AutoSellIds);
            data.guideOn = Guide.Active;
            data.guideStep = Guide.Step;
            data.guideTip = Guide.Finished ? "" : BeginnerGuide.Tips[Guide.Step].Id;
            Trade.Save(data);
            Goals.Save(data);
            SaveContent(data);
            Raids.Save(data);
            Tower.Save(data);
            data.closedInDungeon = GroupDungeonName ?? leftDungeonAtClose;
            data.closedInTower = Tower.IsRunning;
            data.closedAfterFloors = Tower.IsRunning ? Tower.Floor.Number - 1 : 0;
            Combat.SaveFight(data);
            data.statistics = Statistics.Save();
            SaveComfort(data);
            Merchant.Save(data);
            return data;
        }
    }
}
