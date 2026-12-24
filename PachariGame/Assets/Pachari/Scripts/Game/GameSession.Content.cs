using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The solo content that sits beside the core session: running totals, daily bounties, companions and
    /// achievements. They are kept here so GameSession itself only gets a few hook lines.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Running totals by name. Raids, trading and the town add to their own counters here.</summary>
        public GameStats Stats { get; } = new();
        /// <summary>Today's three small jobs.</summary>
        public DailyBounties Bounties { get; private set; }
        /// <summary>Rare pets found while training; each helps in its own skill.</summary>
        public Companions Companions { get; set; } // settable so tests can give it known dice
        /// <summary>About 50 goals with small gold rewards; a Steam version can listen through AchievementListeners.</summary>
        public Achievements Achievements { get; private set; }
        /// <summary>Four steps by kills for every enemy; a finished area pays a little gold from its enemies.</summary>
        public MonsterBook Book { get; private set; }
        /// <summary>Themes of things to find (all logs, a tier of armour, a story): each finished set has a reward to claim in the journal.</summary>
        public ItemSets ItemSets { get; private set; }
        /// <summary>What the player has come across; everything else is "???" in the journal.</summary>
        public Finds Finds { get; private set; }
        /// <summary>Small things that happen now and then while training.</summary>
        public RandomEvents Events { get; private set; }
        /// <summary>Up to three pinned goals with the time left at the current speed.</summary>
        public GoalTracker Pins { get; private set; }
        /// <summary>Up to six named sets of fighting gear.</summary>
        public GearSets GearSets { get; private set; }
        /// <summary>The titles earned, the one shown beside the name and the badges.</summary>
        public Titles Titles { get; private set; }
        /// <summary>What stands at the camp for bosses beaten, skills mastered and sets finished.</summary>
        public Trophies Trophies { get; private set; }
        /// <summary>What the player asks their camp for, and gifts on their way to friends.</summary>
        public CampRequests Requests { get; private set; }
        /// <summary>What guests give to a host's town.</summary>
        public TownGifts TownGifts { get; private set; }
        /// <summary>The friends met at the fire, as they were last seen.</summary>
        public FriendBook Friends { get; private set; }
        /// <summary>The skill the player chose to show on their page (see FriendCard); empty until they choose one.</summary>
        public string CardSkill { get; set; } = "";
        public Contracts Contracts { get; private set; }
        private float achievementClock, campClock;
        internal SkillDatabase Skill => skillDatabase;
        private bool achievementsChecked;

        private HashSet<string> bossIds;

        private void WireContent(SkillDatabase database)
        {
            FollowRecords(database);
            Farming.Harvested += (_, quantity) => Stats.Add(GameStats.Harvests, quantity);
            Combat.EnemyDefeated += enemyId =>
            {
                if (IsBoss(database, enemyId)) Stats.Add(GameStats.BossKills, 1);
            };
            Combat.Died += (_, _) => Stats.Add(GameStats.Deaths, 1);
            Combat.HeavyBlowWithstood += struckBack => { Stats.Add(GameStats.Withstood, 1); if (struckBack) Stats.Add(GameStats.StruckBack, 1); };
            Combat.GoldenBeaten += (_, _) => { Stats.Add(GameStats.Golden, 1); FindGear(GoldenEnemies.Gear, GearFinds.AnyWork, fight: true); };
            Goals.Rewarded += _ => { if (!Goals.LastReward.again) Stats.Add(GameStats.CampGoalsDone, 1); };
            Raids.Joined += _ => Stats.Add(GameStats.RaidsJoined, 1);
            Raids.Won += _ => Stats.Add(GameStats.RaidsWon, 1);
            // The levels a town has gained, also those from before this counter. Putting a building back takes nothing away.
            Town.LevelChanged += (_, _) => CountTownLevels();
            Trade.TradeFinished += RecordTrade;

            Bounties = new DailyBounties(Skills, database, Inventory, AddGold, (item, count) => Trade.GiveBack(item, count)) { Mark = TimeMark }; // the one list of things that wait for room
            Runner.Completed += Bounties.RecordAction;
            Combat.EnemyDefeated += Bounties.RecordKill;
            Bounties.Claimed += job => Stats.Add(job != null ? GameStats.BountiesDone : GameStats.BountyDays, 1);
            Bounties.Tick(DateTime.Now);

            Companions = new Companions(Skills) { LuckPercent = () => Tools.SharedSum(UpgradeKind.PetLuck), GearLuckPercent = id => GearPerkOf(id, GearPerk.Companion), WorkedHours = id => WorkedSeconds(id) / 3600 };
            // Crops left growing count as work: a harvest stands for its growing time, shared by the plots.
            Farming.HarvestCompleted += (crop, rounds, _) => RecordFarmRounds(crop.ProduceItem.Id, rounds);

            Achievements = new Achievements(this, amount => AddGold(amount));
            ItemSets = new ItemSets(this, database, amount => AddGold(amount));
            Finds = new Finds(this, database);
            Pins = new GoalTracker(this, database);
            Events = new RandomEvents(this, database, AddGold);
            GearSets = new GearSets(this, database);
            Titles = new Titles(this, database);
            Trophies = new Trophies(this, database);
            Requests = new CampRequests(this, database);
            TownGifts = new TownGifts(this, database);
            Friends = new FriendBook(database);
            Book = new MonsterBook(database, Combat.DefeatedCount);
            Combat.GoldBonusPercent = Book.GoldPercent;
            WireLevelGoals();
            LowCards = new LowCards(this);
            Contracts = new Contracts(this, database, AddGold);
            WireLate(database);
            // After the growing (see WireLate), so a pet that joins in a long stretch away does not grow by the hours before it came.
            Runner.Completed += (action, completions) => { if (action?.Skill != null) Companions.Work(action.Skill.Id, completions * (double)action.Duration); };
            Combat.EnemyDefeated += enemyId => Companions.Defeat(Combat.ActiveSkillId, EnemyLevelOf(enemyId));
            Quests.Changed += OpenThePlacesOfTheStory;
            Quests.Changed += GiveTheActOnePet;
        }

        // The records page counts finished actions and defeated enemies per skill: the counters read them there.
        private void FollowRecords(SkillDatabase database)
        {
            long Done(string skillId) => Statistics.ForSkill(skillId).ActionsCompleted;
            Stats.Follow(GameStats.Kills, () => RaidFighter.Styles.Sum(Done));
            // Fights and harvests have their own counters, so they are not actions here.
            var working = (database?.Skills ?? Enumerable.Empty<SkillDefinition>()).Where(s => s != null).Select(s => s.Id)
                .Where(id => id != "defence" && id != "farming" && !RaidFighter.Styles.Contains(id)).Distinct().ToArray();
            foreach (string id in working) Stats.Follow(GameStats.ActionsIn(id), () => Done(id));
            Stats.Follow(GameStats.Actions, () => working.Sum(Done));
        }

        private void CountTownLevels() =>
            Stats.RaiseTo(GameStats.TownUpgrades, Town.TotalLevels - TownCatalog.Buildings.Sum(b => b.StartLevel));

        /// <summary>A trade with a campmate is done: called once for each side by its trade vault.</summary>
        private void RecordTrade(TradeOffer received)
        {
            Stats.Add(GameStats.TradesDone, 1);
            foreach (string id in received.Items.Keys) Statistics.RecordFound(id);
        }

        /// <summary>Called every frame by the game loop: the date moving on gives new bounties.</summary>
        public void TickContent(float deltaSeconds)
        {
            Bounties.Tick(DateTime.Now);
            TickComfort(deltaSeconds);
            Pins.Tick(deltaSeconds);
            Trade.Tick();
            // Camp time: minutes spent in the camp with at least one other player.
            if (Goals.InCamp)
            {
                campClock += deltaSeconds;
                if (campClock >= 60f) { Stats.Add(GameStats.CampMinutes, (long)(campClock / 60f)); campClock %= 60f; }
            }
            achievementClock += deltaSeconds;
            if (achievementClock >= 1f || !achievementsChecked)
            {
                achievementClock = 0;
                achievementsChecked = true;
                Achievements.Check();
                ItemSets.Check();
                Stories.Check();
                Secrets.Check();
                Titles.Check();
                Trophies.Check();
                Quests.TakeNext(); // a new profile, or one from when quests had to be accepted
                OpenThePlacesOfTheStory();
                GiveTheActOnePet(); // for a profile that finished the act before there was one
            }
        }

        private void GiveTheActOnePet()
        {
            if (!Companions.FreeGiven && Quests.IsActFinished(1)) Companions.GiveFree();
        }

        // The act that goes up to Starfall Summit.
        private const int SummitAct = 11;

        // The story never waits for a lucky drop: when a quest sends the player to a place, its people know the way. The Hollow Throne
        // opens with the last quest and stays open after it.
        private void OpenThePlacesOfTheStory()
        {
            var finale = Quests.GetProgress(LastAct.Finale);
            if (finale != null && (finale.accepted || finale.claimed)) Combat.Note(LastAct.DungeonOpenRecord);
            foreach (var quest in Quests.GetActiveOrAvailable()) Combat.ShowTheWayTo(quest.TargetEnemyId);
            if (Quests.CurrentActNumber >= SummitAct) Combat.Note("summit_map");
        }

        private bool IsBoss(SkillDatabase database, string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId) || database == null) return false;
            bossIds ??= new HashSet<string>(database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                .Where(e => e != null && e.IsBoss).Select(e => e.Id));
            return bossIds.Contains(enemyId);
        }

        /// <summary>
        /// Crops left growing count as work for the farming pet: every finished round stands for its growing time, shared
        /// by the plots. Hook the farming harvest event (crop, rounds) to this; a long time away is many rounds.
        /// </summary>
        public void RecordFarmRounds(string produceItemId, long rounds)
        {
            var crop = Farming.Crops.FirstOrDefault(c => c?.ProduceItem?.Id == produceItemId);
            if (crop == null || rounds <= 0) return;
            double seconds = crop.GrowthHours * 3600.0 * rounds / Math.Max(1, Farming.UnlockedPlotCount);
            Companions.Grow("farming", seconds);
            Companions.Work("farming", seconds);
        }


        /// <summary>A profile from before the counters existed starts them from the kills the combat records already hold, once.</summary>
        internal void SeedKillsFromRecords()
        {
            long kills = 0, bosses = 0;
            foreach (var pair in Combat.Records)
            {
                if (!IsEnemyId(pair.Key)) continue;
                kills += pair.Value;
                if (IsBoss(skillDatabase, pair.Key)) bosses += pair.Value;
            }
            Stats.RaiseTo(GameStats.Kills, kills);
            Stats.RaiseTo(GameStats.BossKills, bosses);
        }

        private Dictionary<string, int> enemyLevels;
        private int EnemyLevelOf(string id)
        {
            if (enemyLevels == null)
            {
                enemyLevels = new Dictionary<string, int>();
                if (skillDatabase != null)
                    foreach (var enemy in skillDatabase.CombatAreas.SelectMany(a => a.Enemies).Concat(skillDatabase.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))))
                        if (enemy != null) enemyLevels[enemy.Id] = enemy.Level;
            }
            return id != null && enemyLevels.TryGetValue(id, out int level) ? level : 1000;
        }

        private HashSet<string> enemyIds;
        private bool IsEnemyId(string id)
        {
            if (skillDatabase == null || string.IsNullOrEmpty(id)) return false;
            enemyIds ??= new HashSet<string>(skillDatabase.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(skillDatabase.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))).Where(e => e != null).Select(e => e.Id));
            return enemyIds.Contains(id);
        }

        private void RestoreContent(SaveData data)
        {
            Stats.Restore(data);
            if (data?.gameStats == null || data.gameStats.Count == 0) SeedKillsFromRecords(); // no counters yet: an older profile
            // Every finished round of Alchemy made at least one potion: that much is known about work from before this counter.
            Stats.RaiseTo(GameStats.PotionsBrewed, Stats.Get(GameStats.ActionsIn(Game.Cauldrons.SkillId)));
            CountTownLevels();
            Bounties.Restore(data, data != null && data.lastSavedUtcTicks > 0 ? data.LastSavedUtc.ToLocalTime() : DateTime.Now);
            Companions.Restore(data);
            Achievements.Restore(data);
            ItemSets.Restore(data);
            Pins.Restore(data);
            Events.Restore(data);
            GearSets.Restore(data);
            Titles.Restore(data);
            Trophies.Restore(data);
            Requests.Restore(data);
            TownGifts.Restore(data);
            Friends.Restore(data);
            CardSkill = data?.cardSkill ?? "";
            RestoreGear(data);
            Maxed.Restore(data);
            Combat.Specials.Restore(data);
            Contracts.Restore(data);
            RestoreLate(data);
            RestoreLevelGoals(data);
            LowCards.Restore(data);
            OpenThePlacesOfTheStory();
        }

        private void SaveContent(SaveData data)
        {
            Stats.Save(data);
            Bounties.Save(data);
            Companions.Save(data);
            Achievements.Save(data);
            ItemSets.Save(data);
            Pins.Save(data);
            Events.Save(data);
            GearSets.Save(data);
            Titles.Save(data);
            Trophies.Save(data);
            Requests.Save(data);
            TownGifts.Save(data);
            Friends.Save(data);
            data.cardSkill = CardSkill;
            SaveGear(data);
            Maxed.Save(data);
            Combat.Specials.Save(data);
            Contracts.Save(data);
            SaveLate(data);
            SaveLevelGoals(data);
            LowCards.Save(data);
        }
    }
}

namespace Pachari.Game
{
    /// <summary>
    /// Listens while time away is played out and puts what it found (companions, finished bounties, bounties paid at
    /// a new day) into the welcome back summary, because the screens are not listening yet when it happens.
    /// </summary>
    public sealed class AwayNotes
    {
        private readonly GameSession session;
        private readonly System.Collections.Generic.List<string> pets = new(), jobs = new();
        private readonly System.Collections.Generic.List<ItemDefinition> gear = new();

        public AwayNotes(GameSession session)
        {
            this.session = session;
            session.Companions.Found += OnPet;
            session.Bounties.Finished += OnJob;
            session.GearFound += gear.Add;
            session.Contracts.Finished += OnContract;
            session.Maps.PieceFound += OnMapPiece;
            session.Companions.Grew += OnGrew;
            session.Stories.Found += OnStoryPage;
            session.LevelGoals.Reached += OnGoal;
            open = OpenChoices();
        }

        private readonly System.Collections.Generic.List<string> contracts = new();
        private void OnContract(Contract job) => contracts.Add(session.Contracts.LastMessage);

        private int mapPieces;
        private void OnMapPiece() => mapPieces++;

        private readonly System.Collections.Generic.List<string> grown = new();
        private void OnGrew(Companion pet, CompanionGrowth.Step step) => grown.Add(MainText.Grew(pet, step));

        private readonly System.Collections.Generic.List<string> storyPages = new();
        private void OnStoryPage(StoryPage page) => storyPages.Add(page.Id);
        private readonly System.Collections.Generic.List<string> goals = new();
        private readonly System.Collections.Generic.HashSet<MasteryChoice> open;
        private System.Collections.Generic.HashSet<MasteryChoice> OpenChoices() => new(MasteryChoiceCatalog.All.Where(session.Choices.IsOpen));
        private void OnGoal(LevelGoal goal) => goals.Add(goal.Id);

        private void OnPet(Companion pet) => pets.Add(pet.Id);
        private void OnJob(Bounty bounty) => jobs.Add(BountyCalendar.Describe(bounty));

        public void Finish(Pachari.Save.OfflineReport report)
        {
            session.Companions.Found -= OnPet;
            session.Bounties.Finished -= OnJob;
            session.GearFound -= gear.Add;
            session.Contracts.Finished -= OnContract;
            session.Maps.PieceFound -= OnMapPiece;
            session.Companions.Grew -= OnGrew;
            session.Stories.Found -= OnStoryPage;
            session.LevelGoals.Reached -= OnGoal;
            if (report == null) return;
            report.ContractsFinished.AddRange(contracts);
            report.MapPieces = mapPieces;
            report.PetsGrown.AddRange(grown);
            report.StoryPages.AddRange(storyPages);
            report.GoalsReached.AddRange(goals);
            report.ChoicesOpened.AddRange(OpenChoices().Where(c => !open.Contains(c)).Select(c => c.SkillId));
            foreach (var pieces in gear.GroupBy(p => p)) report.Produced.Add((pieces.Key, pieces.Count()));
            report.PetsFound.AddRange(pets);
            report.BountiesFinished.AddRange(jobs);
            report.BountiesPaid = session.Bounties.LastPaidJobs;
            report.BountyGoldPaid = session.Bounties.LastPaidGold;
            report.BountyItemsWait = session.Bounties.LastPaidItemsWait;
        }
    }
}
