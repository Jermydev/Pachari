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
                _ => FarmingXpBonusPercent, MasterySpeedBonusPercent, ExtraYieldBonusPercent); // a surge speeds up growing crops itself. A meal of minutes gives only XP: hours of growing are set when a crop is planted
            Combat = new CombatManager(Skills, Inventory, Equipment, database, AddGold, Runner,
                ExtraXpBonusPercent, ExtraActionSpeedBonusPercent, extraDamageBonus: SkillEvents.DamageBonusFor) { Meal = skill => (FoodXpBonusPercent(skill), FoodActionSpeedBonusPercent(skill)) };
            SkillEvents.DurationBonusPercent = () => TownBonuses.SurgeLengthPercent(Town);
            Combat.DeathLossPercent = () => TownBonuses.DeathLossPercent(Town);
            Combat.HealBonusPercent = () => TownBonuses.HealPercent(Town);
            Combat.LootBonusPercent = () => TownBonuses.LootPercent(Town);
            Combat.Upgrades = Tools;
            Combat.Clock = () => CropTimeUtc;
            // What this says holds for weapon, points and element alike. In a raid only the class changes on the way; in the tower the rest between two floors is open.
            Combat.FightsElsewhere = () => Raids?.IsFighting == true || Tower?.IsFixed == true;
            Combat.PotionWays = potion => PotionPlaces.Ways(this, database, potion);
            Combat.PotionInReach = potion => PotionPlaces.IsInReach(this, database, potion);
            Combat.ArmourInReach = style => GearPath.NextArmour(GearPath.For(this, database, style)) is { Step: GearStep.Wear or GearStep.Make or GearStep.Materials };
            Combat.SurgeXpBonus = SkillEvents.XpBonusFor;
            Combat.PassingSpeedBonus = skill => SkillEvents.SpeedBonusFor(skill) + Camp.SpeedBonusFor(skill) + FoodActionSpeedBonusPercent(skill);
            WireGear();
            WireMaxedSkills();
            WireComfort();
            WireAlchemy();
            Merchant = new TravelingMerchant(database, this);
            Quests = new QuestJournal(Skills, Inventory, database, amount => AddGold(amount + amount * TownBonuses.QuestGoldPercent(Town) / 100),
                countToGive: CountToGive) { TowerFloor = () => Tower.BestFloor, FullCauldrons = () => Cauldrons.All.Count(c => c.State != CauldronState.Empty), IsInUse = IsInUse, TownLevel = Town.GetLevel };
            WireArrows();
            Cauldrons.Filled += Quests.CheckStanding;
            Town.LevelChanged += (_, _) => Quests.CheckStanding();
            Inventory.ItemAdded += (id, _, _) => Statistics.RecordFound(id);
            Inventory.Marks.Sold += (id, _, _) => Statistics.RecordFound(id); // sold on arrival: it never reaches the bank, but it was found
            Farming.HarvestCompleted += (crop, cycles, _) =>
            {
                Statistics.RecordActions("farming", cycles);
                Statistics.RecordFound(crop.ProduceItem.Id, "farming");
                Statistics.RecordFound(crop.SeedItem.Id, "farming");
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
        public const string ArmourByStyleNote = "Armor asks for your level in its own class now: Knight for metal, Ranger for leather, Mage for cloth. "
            + "What you wear stays on. If you take it off, you need that level to put it on again.";

        public void TrackOnlineTime(double seconds)
        {
            Statistics.RecordPlaytime(seconds);
            string active = ActiveSkillId;
            Statistics.RecordTime(active, seconds, offline: false);
            if (Combat.IsActive) Statistics.RecordTime("defence", seconds, offline: false);
            if (active != "farming" && Farming.HasGrowingPlots) Statistics.RecordTime("farming", seconds, offline: false);
        }

        /// <summary>True if the player locked this item. Selling, trading and donating must check it.</summary>
        public bool IsLocked(string itemId) => Inventory.IsLocked(itemId);

        /// <summary>What the player is training now: the running action, a fight, or crops left growing. "" when idle.</summary>
        public string ActiveSkillId
        {
            get
            {
                string skillId = Runner.Current?.Skill?.Id;
                if (string.IsNullOrEmpty(skillId) && Combat.IsActive) skillId = Combat.ActiveSkillId;
                if (string.IsNullOrEmpty(skillId) && Farming.HasGrowingPlots) skillId = "farming";
                return skillId ?? "";
            }
        }

        // True once the running action has finished at least once since it was started.
        private bool actionPaidOff;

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

        /// <summary>
        /// Moves the crops on in the open game. While the clock is behind the latest time seen they stand still. Once it has caught up, after three days at most
        /// (<see cref="ClockMark"/>), it is believed: only then do crops come closer that an older version of the game left months away. Any sooner, and a clock
        /// that is years behind for five minutes would pay the harvests of all those years.
        /// </summary>
        public void TickFarming(DateTime nowUtc)
        {
            var now = TimeMark.Observe(nowUtc);
            if (now <= nowUtc.ToUniversalTime()) Farming.NoneLongerThanItGrows(now);
            Farming.Tick(now);
        }

        /// <summary>Real time until a plot is ripe, allowing for the surge ending first. Never more than the crop takes to grow, also with a wrong clock.</summary>
        public TimeSpan TimeUntilRipe(int plotIndex, DateTime nowUtc)
        {
            var plot = Farming.GetPlot(plotIndex);
            long left = plot.nextHarvestUtcTicks - nowUtc.ToUniversalTime().Ticks;
            double growth = TimeSpan.FromTicks(plot.growthDurationTicks > 0 ? Math.Min(left, plot.growthDurationTicks) : left).TotalSeconds;
            double rate = CropGrowthRate;
            if (growth <= 0 || rate <= 1) return TimeSpan.FromSeconds(Math.Max(0, growth));
            double surge = SkillEvents.Current.RemainingSeconds;
            return TimeSpan.FromSeconds(growth <= surge * rate ? growth / rate : growth - surge * (rate - 1));
        }
    }
}
