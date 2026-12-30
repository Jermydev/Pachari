using System;

namespace Pachari.Save
{
    [Serializable]
    public class SaveData
    {
        public const int StatisticsVersion = 11;
        /// <summary>
        /// Raise this with every release that adds or changes something here. An older game then leaves the save alone
        /// (SaveSystem.NeedsNewerGame) instead of dropping what it does not know.
        /// </summary>
        public const int CurrentVersion = 36;
        public int version = CurrentVersion;
        public string profileName;
        // A random name for this profile that never changes, so others can tell it from the player's other profiles.
        // Missing in older saves: they get one on loading.
        public string profileId;
        public long createdUtcTicks;
        public long lastSavedUtcTicks;
        // The latest time ever seen on the clock. Later than the time of the save only when the clock was more than three days
        // behind since (see ClockMark and PassiveFarming.FollowTheClock). 0 in older saves.
        public long clockMarkUtcTicks;
        // How often each PC has written this save, and which did so last (random names, see SaveSystem). With Steam Cloud this
        // tells a save that goes on from another one from two that went separate ways. Empty in older saves.
        public System.Collections.Generic.List<SaveWriterEntry> writtenBy = new();
        public string lastPc;
        public long gold;
        // Null in saves created before statistics tracking.
        public ProfileStatisticsData statistics;
        public System.Collections.Generic.List<SkillXpEntry> skills = new();
        public System.Collections.Generic.List<ItemCountEntry> items = new();
        public System.Collections.Generic.List<ItemCountEntry> combatRecords = new();
        public System.Collections.Generic.List<ItemCountEntry> pendingCombatLoot = new();
        public System.Collections.Generic.List<EquipmentEntry> equipment = new();
        public System.Collections.Generic.List<FarmingPlotEntry> farmingPlots = new();
        // How many plots were open when the player was last told about a new one. 0 in older saves: an empty plot is named once.
        public int farmPlotsTold;
        // Ripe crops wait for the player (save version 35). Missing in older saves: those are paid by the old rule once, see PassiveFarming.OldRule.cs.
        public bool cropsWait;
        // Alchemy: what is in each cauldron (see Cauldrons), and the brews that work with their seconds left (see ActiveBrews). Missing in older saves: all empty.
        public System.Collections.Generic.List<CauldronEntry> cauldrons = new();
        public string fightBrew = "", workBrew = "";
        public float fightBrewSeconds, workBrewSeconds;
        // The player was told that fighting has new numbers (GameSession.NewNumbers). False in saves from before them.
        public bool fightNumbersTold;
        // Hundredths of a crop from the yield bonus that have not made a whole one yet, by crop.
        public System.Collections.Generic.List<ItemCountEntry> farmingYieldLeftover = new();
        public System.Collections.Generic.List<QuestProgressEntry> quests = new();
        // Town building levels. Missing in older saves: every building then keeps its start level.
        public System.Collections.Generic.List<TownBuildingEntry> town = new();
        // What has been given toward each building's next level. Missing in older saves: nothing given.
        public System.Collections.Generic.List<TownDonationEntry> townDonations = new();
        // Things that were set aside for a trade when the profile was saved. They go back to the bank on loading.
        public System.Collections.Generic.List<ItemCountEntry> tradeHeldItems = new();
        public long tradeHeldGold;
        // A trade this player accepted and has not heard the end of (they quit or crashed first). The goods stay held until that host says if it finished.
        public string tradePendingId;
        public string tradePendingHost;
        public string tradePendingGet;
        public long tradePendingGold;
        public long tradePendingFee;
        public long tradePendingUtcTicks; // when it was accepted; only for looking at a save, nothing goes by it
        public System.Collections.Generic.List<ItemCountEntry> tradePendingItems = new();
        public string tradePendingHostName, tradePendingPartner;
        public Pachari.Game.HeldWait tradePendingWait = new();
        // Older trades like that one, which made room for newer ones.
        public System.Collections.Generic.List<Pachari.Game.HeldTrade> tradesAside = new();
        // Trades this player, as host, decided: kept so a guest who was cut off can ask how it ended. Also the number of
        // the last trade, and up to which number finished trades have dropped out of the list.
        public System.Collections.Generic.List<string> tradeFinishedIds = new();
        public long tradeNumber, tradeForgotten;
        public string currentActionId;
        public double actionElapsed;
        public string foodBuffSkillId;
        public int foodBuffXpPercent;
        public int foodBuffActionSpeedPercent;
        public float foodBuffRemainingSeconds;
        // Legacy JSON key retained; it now stores skill mastery milestones earned automatically.
        public System.Collections.Generic.List<string> permanentSkillUpgradeIds = new();
        // Tool upgrades bought in the shop (see ToolUpgrades). Missing in older saves: none bought.
        public System.Collections.Generic.List<string> toolUpgradeIds = new();
        // The upgrades the player has seen in the shop when they could be bought. Without the mark (older saves) all of them count as seen.
        public bool shopSeenKept;
        public System.Collections.Generic.List<string> shopSeenIds = new();
        // How far below the potion belt's highest setting the player put it. Missing in older saves: at the highest.
        public int potionLimitLess;
        // Read only: bank slots an older version sold one by one. They are paid back on loading and saved as 0 (see BankSpace).
        public int extraBankSlots;
        // Outfits and dyes the player bought, and the ones they have on (see Wardrobe). Missing in older saves: none.
        public System.Collections.Generic.List<string> ownedLooks = new();
        public string wornOutfit, wornDye;
        // Bank marks: items the player locked, and items that turn into gold on arrival. Missing in older saves: none.
        public System.Collections.Generic.List<string> lockedItemIds = new();
        public System.Collections.Generic.List<string> autoSellItemIds = new();
        // Beginner tips: on for new profiles only, and which tip is next. Missing in older saves: off.
        public bool guideOn;
        public int guideStep;
        public string guideTip; // its name, so the tips can change their order. Missing in older saves: the number counts.
        // A surge uses remaining time so it continues naturally across a save/load boundary.
        public string activeSkillEventId;
        public float activeSkillEventRemainingSeconds;
        public float activeSkillEventDurationSeconds;
        public int activeSkillEventSpeedBonusPercent;
        public int activeSkillEventXpBonusPercent;
        public int activeSkillEventDamageBonusPercent;
        // The camp's goals: the day they are for (see CampGoalCalendar), the player's part in each,
        // and, for camps they host, what the others did.
        public long campGoalDay;
        public float campGoalBonusSeconds;
        public System.Collections.Generic.List<CampGoalEntry> campGoals = new();
        public System.Collections.Generic.List<CampGoalHelperEntry> campGoalHelpers = new();
        // The area or dungeon fight that was running, so it can carry on while the game is closed. Empty style: none.
        public string fightStyle, fightAreaId, fightDungeonId, fightEnemyId;
        public int fightWave, fightEnemiesLeft, fightHealth;
        public bool fightAwaitingRespawn;
        // The part of the full health that was missing (0 to 1), and since when it comes back. Nothing missing in older saves.
        public double healthLost;
        public long healthUtcTicks;
        // Raids: trophies, the last weekend the player was told about, the giants they fought, and, for the camp they
        // host, the supplies and this weekend's giant. All empty in older saves.
        public System.Collections.Generic.List<string> raidTrophies = new();
        public System.Collections.Generic.List<Pachari.Game.RaidFoughtGiant> raidFoughtGiants = new();
        public int raidNoticedWeekend, raidGiantWeekend, raidGiantId;
        public string raidBoss;
        /// <summary>The role this player takes in raids and dungeons with friends (GroupRoles); empty for none.</summary>
        public string raidRole;
        public System.Collections.Generic.List<Pachari.Game.RaidStockLine> raidStock = new();
        public System.Collections.Generic.List<Pachari.Game.RaidGiftLine> raidGifts = new();
        public bool raidGiantSupplied, raidGiantDown;
        public System.Collections.Generic.List<Pachari.Game.RaidGiantPart> raidGiantParts = new();
        public System.Collections.Generic.List<Pachari.Game.RaidOwedLine> raidOwed = new();
        // Supplies this player gave to a camp whose host has not answered yet, and, as host, the last answer to each giver.
        public System.Collections.Generic.List<Pachari.Game.RaidHeldGift> raidHeldGifts = new();
        public System.Collections.Generic.List<Pachari.Game.RaidAnsweredGift> raidAnsweredGifts = new();
        // The Endless Tower: the best floor ever, the highest floor whose first reward was paid, and the week (its Monday)
        // the player was last there in with the best floor of that week. All 0 in older saves.
        public int towerBest, towerPaidFloor, towerWeek, towerWeekBest;
        // As host: the supplies of a raid that was still going on when this was saved. They go back to the camp on loading.
        public Pachari.Game.RaidSuppliesInUse raidInUse = new();
        // Styles set to the guarding stance.
        public System.Collections.Generic.List<string> guardedStyles = new();
        /// <summary>Styles in which the guard only goes up for heavy blows. A game from before that sees them in the attack stance.</summary>
        public System.Collections.Generic.List<string> heavyGuardStyles = new();
        /// <summary>The player was told about the three stances (false in older saves).</summary>
        public bool stancesTold;
        /// <summary>The points on the arrows and the element of the mage, by name. Empty in older saves: Needle and fire.</summary>
        public string arrowPoints, element;
        /// <summary>What waits for the next enemy: weapons and shield by id, in the order of CombatManager.Hands and "" for nothing, and points and element by name. Empty in older saves.</summary>
        public System.Collections.Generic.List<string> nextWeapons = new();
        public string nextArrowPoints = "", nextElement = "";
        /// <summary>The player was told about the kinds of damage (false in older saves).</summary>
        public bool damageTypesTold;
        /// <summary>The player was told that enemies dodge (false in older saves, and as long as they do not).</summary>
        public bool dodgeTold;
        /// <summary>The game that wrote this knew that a bow without arrows does half the damage. False in older saves: the time away from then is paid by the old rule, and the player is told.</summary>
        public bool arrowRuleTold;
        /// <summary>The first bow or crossbow came with its arrows (false in older saves, but see GameSession.Ammo).</summary>
        public bool firstArrowsGiven;
        /// <summary>Arrows are counted one for each shot here. False in older saves, where one was as good as ten: loading makes ten of each (see ArrowCount).</summary>
        public bool arrowsAreShots;
        /// <summary>The same for the runes of a mage, which came one version later: a save can know the arrows and not the runes. And whether a new mage was told where the first ones come from.</summary>
        public bool runeRuleTold, runeHintTold;
        // The player does not want other health potions drunk when the kind in the slot runs out. Unset in older saves: they are.
        public bool onlyWornPotion;
        // What the dungeon runs that go on now have brought so far. Empty in older saves: it counts from then on.
        public RunHaul runHaul = new();
        // The dungeon with friends, or the floors beaten in the tower, that the game was closed in: told at the next start. Empty (0) when it was in neither, and in older saves.
        public string closedInDungeon = "";
        public bool closedInTower;
        public int closedAfterFloors;
        // The act whose ending has not been shown yet; 0 for none, also in older saves.
        public int actNews;
        // The last act waits on the Quest Board until the player opens it. False in older saves: there it had begun by itself (but see QuestJournal.RestoreLastAct).
        public bool lastActWaits;
        /// <summary>Quests before this stop hold nothing up (see QuestJournal.StoryFrom); -1 in a save from before it was kept.</summary>
        public int storyFrom = -1;
        /// <summary>The player was told that armour asks for the level of its fighting style (false in older saves).</summary>
        public bool armourByStyleTold;
        /// <summary>The plan of the main story this was written with (QuestJournal.StoryPlan); 0 in older saves.</summary>
        public int storyPlan;
        // The fight that was begun last, for "enough potions for 10 hours". Empty in older saves until the next fight.
        public string lastFightStyle, lastFightEnemyId, lastFightDungeonId;
        // Running totals by name (see GameStats), and the state of bounties, companions and achievements.
        public System.Collections.Generic.List<ItemCountEntry> gameStats = new();
        public System.Collections.Generic.List<string> achievementsEarned = new();
        // Sets whose reward was taken (see ItemSets), and whether that was the higher reward of today; false in older saves.
        public System.Collections.Generic.List<string> itemSetsDone = new();
        public bool setRewardsRaised;
        /// <summary>Finished sets whose reward still waits. They stay finished when the set grows later.</summary>
        public System.Collections.Generic.List<string> itemSetsReady = new();
        /// <summary>False in a file from before version 33: itemSetsReady says nothing there, so the sets are asked for the gear of that time only (FirstTreasure).
        /// Its name is from the first gear that joined finished sets. Later gear needs nothing new here.</summary>
        public bool setsKnowSecondWeapons;
        public System.Collections.Generic.List<string> pinnedGoals = new();
        public System.Collections.Generic.List<string> companionsFound = new();
        public string companionActive; // one companion was chosen by hand once; old saves still hold it and nothing uses it
        // Rare and legendary gear that was found but not shown yet (see GameSession.Gear). Missing in older saves: none.
        public System.Collections.Generic.List<string> gearUnseen = new();
        // Titles and badges (see Titles). Missing in older saves: worked out again from what the profile has done.
        public System.Collections.Generic.List<string> titlesEarned = new(), badgesShown = new();
        public string titleShown;
        // The trophies put up at the camp (see Trophies). Missing in older saves: none.
        public string campTrophies;
        // Saved gear sets (see GearSets). Missing in older saves: none.
        public System.Collections.Generic.List<GearSetEntry> gearSets = new();
        public long bountyDay;
        // Which jobs of the last days were paid, as "day:bits;day:bits", so a day shown again by the clock pays nothing twice. Empty in older saves.
        public string bountyClaimLog = "";
        public System.Collections.Generic.List<BountyEntry> bounties = new();
        // Random events: training time until the next one, the last one seen, and the one waiting for an answer with its dice
        // (see RandomEvents). Missing in older saves: a new waiting time is picked.
        public float randomEventNextIn, randomEventSecondsLeft;
        public string randomEventLast, randomEventId, randomEventAction;
        public int randomEventRoll, randomEventKeepsake;
        // Skills at level 99: when, after how many hours, and if the party was held (see MaxedSkills). Missing in older saves: none.
        public System.Collections.Generic.List<Pachari.Game.MaxedSkill> maxedSkills = new();
        // The camp request board: what this player asks for, gifts on their way to a friend who has not answered, and the gifts
        // they took themselves (see CampRequests). All empty in older saves.
        public System.Collections.Generic.List<Pachari.Game.CampRequest> campRequests = new();
        public System.Collections.Generic.List<Pachari.Game.CampHeldGift> campHeldGifts = new();
        public System.Collections.Generic.List<Pachari.Game.CampTakenGift> campTakenGifts = new();
        // Goods this player gave to a host's town whose game has not said yet that they are there, and, as host, the gifts that were counted.
        public System.Collections.Generic.List<Pachari.Game.TownHeldGift> townHeldGifts = new();
        public System.Collections.Generic.List<Pachari.Game.CampTakenGift> townTakenGifts = new();
        // Friends as they were when last seen at the fire (see FriendBook). Empty in older saves.
        public System.Collections.Generic.List<Pachari.Game.FriendCardEntry> friendCards = new();
        // The one skill whose gear the player shows on their page (see GameSession.CardSkill). Empty in older saves: the highest one.
        public string cardSkill = "";
        // "Stop after" goals for the work that runs (see WorkGoals). Missing in older saves: none.
        public System.Collections.Generic.List<Pachari.Skills.WorkGoal> workGoals = new();
        // The player's own bank tabs (see BankTabs). Missing in older saves: none.
        public System.Collections.Generic.List<Pachari.Items.BankTab> bankTabs = new();
        // The last sales, to buy back (see SoldLately). Missing in older saves: none.
        public System.Collections.Generic.List<Pachari.Items.Sale> soldLately = new();
        // XP, gold and time of each of the last 60 days (see ProgressLog). Missing in older saves: the charts begin empty.
        public Pachari.Game.ProgressSave progress = new();
        // The special attacks the player chose for each style (see SpecialLoadout). Missing in older saves: the game picks.
        public System.Collections.Generic.List<string> specialPicks = new();
        /// <summary>The enemy in front of the player (or the next one) is a golden one.</summary>
        public bool fightGolden;
        // Garrick's contracts (see Contracts): marks, what was bought for them, the job taken and the ones on offer.
        public long contractMarks;
        public string contractLast = "";
        public System.Collections.Generic.List<string> contractGoods = new();
        public System.Collections.Generic.List<ContractEntry> contractJobs = new();
        // Treasure maps (see TreasureMaps): pieces held, where the map on top leads, work seconds until the next piece, maps dug up.
        public int mapPieces, mapsDug;
        public string mapPlace = "";
        // Places dug up for nothing on the map on top. Missing in older saves: none yet.
        public System.Collections.Generic.List<string> mapWrong = new();
        public double mapNextPiece;
        // Seconds of work each companion was along, for growing up (see CompanionGrowth). Missing in older saves: all still small.
        public System.Collections.Generic.List<ItemCountEntry> companionGrowth = new();
        // The companion that came for finishing Act 1 ("none": all were there already), and whether the player still has to be told. Missing in older saves: not given yet.
        public string companionFree;
        public bool companionFreeNews;
        // The companion that sits beside the player at the camp ("none": nobody). Empty in older saves: the newest one.
        public string companionAtCamp = "";
        // Story pages found (see Stories).
        public System.Collections.Generic.List<string> storyPages = new();
        // Paragraphs about the people of the story that were read, "wren.4" (see PeopleBook). Missing in older saves: none read yet.
        public System.Collections.Generic.List<string> peopleRead = new();
        /// <summary>The people whose first page is open because the player has met them (ids of PeoplePages).</summary>
        public System.Collections.Generic.List<string> peopleMet = new();
        // The pages of the story beside the quests that were seen, "fire." and when they come (see FireNights). In saves from before the story was
        // written anew, those that have come already count as seen.
        public const int NewStoryVersion = 24;
        public System.Collections.Generic.List<string> fireSeen = new();
        // Those that such an older save had gone past already: they wait in the journal and do not count as read until they are read there.
        public System.Collections.Generic.List<string> firePassed = new();
        // Secret recipes found (see SecretRecipes).
        public System.Collections.Generic.List<string> secretRecipes = new();
        // Smithing and Woodworking recipes the player may go on making although their level is higher now (see CraftLevels). An older save does not know the
        // new levels yet: on loading, all that was open at its levels goes in here.
        public bool craftLevelsKnown;
        public System.Collections.Generic.List<string> keptRecipes = new();
        // Level goals reached ("mining.25") and which of two bonuses was chosen at a step of Mastery ("mining.2", 1 or 2). Missing in older saves: worked out from the levels, nothing chosen.
        public System.Collections.Generic.List<string> levelGoals = new();
        public System.Collections.Generic.List<ItemCountEntry> masteryChoices = new();
        /// <summary>Skills whose low cards the player folded away (see LowCards).</summary>
        public System.Collections.Generic.List<string> lowCardsHidden = new();
        // The Gloam Peddler (see TravelingMerchant): seconds until he comes, seconds left of a visit that goes on, and what he has
        // with him. merchantSaved is false in older saves: he then comes after a short while.
        public bool merchantSaved, merchantWaited;
        public int merchantArrivalIn, merchantVisitLeft;
        public System.Collections.Generic.List<MerchantOfferEntry> merchantOffers = new();
        public DateTime LastSavedUtc => new(lastSavedUtcTicks, DateTimeKind.Utc);
        /// <summary>
        /// From when on time counts as time away. A save written on a clock that was far behind begins where the time had been before that: the years in between
        /// are no time away, and would be paid again at every change of the clock.
        /// </summary>
        public DateTime AwaySince(DateTime nowUtc) => clockMarkUtcTicks > lastSavedUtcTicks && nowUtc.Ticks >= clockMarkUtcTicks ? new DateTime(clockMarkUtcTicks, DateTimeKind.Utc) : LastSavedUtc;
        public DateTime CreatedUtc => new(createdUtcTicks, DateTimeKind.Utc);
    }

    /// <summary>One cauldron: the recipe in it, its rounds and how many are done, and what was in it last.</summary>
    [Serializable]
    public class CauldronEntry
    {
        public string recipe = "", lastRecipe = "";
        public int rounds, lastPotions;
        public double done;
    }

    [Serializable]
    public sealed class ProfileStatisticsData
    {
        public double playtimeSeconds;
        public System.Collections.Generic.List<SkillStatisticsData> skills = new();
        public System.Collections.Generic.List<string> foundItemIds = new();
        public System.Collections.Generic.List<ItemCountEntry> monstersFought = new();
    }

    [Serializable]
    public sealed class SkillStatisticsData
    {
        public string skillId;
        public double onlineSeconds, offlineSeconds;
        public long actionsCompleted;
        public System.Collections.Generic.List<string> foundItemIds = new();
        public System.Collections.Generic.List<ItemCountEntry> monstersFought = new();
    }

    [Serializable] public struct SaveWriterEntry { public string pc; public long count; }
    [Serializable] public struct SkillXpEntry { public string id; public long xp; }
    [Serializable] public struct ItemCountEntry { public string id; public long count; }
    [Serializable] public struct EquipmentEntry { public string skillId; public Pachari.Items.EquipmentSlot slot; public string itemId; }
    [Serializable] public class GearSetEntry { public string name, style; /* the points or the element that go with it; empty in older saves: Needle or fire */ public string damageType; public System.Collections.Generic.List<EquipmentEntry> pieces = new(); }
    [Serializable] public struct TownBuildingEntry { public string id; public int level; }
    [Serializable] public struct TownDonationEntry { public string building; public int need; public long amount; /* how much the need asked for then, so a gift counts in full when the town asks for other goods later; 0 in older saves */ public long of; /* how many goods the level asked for then, and how much of the amount came from guests; 0 in older saves */ public int goods; public long guests; }
    [Serializable] public struct FarmingPlotEntry { public int index; public string cropId; public long nextHarvestUtcTicks; public long growthDurationTicks; /* the rest only counts in saves without cropsWait: the plot did not plant itself again, */ public bool noReplant; /* another crop was wanted here after the next harvest, */ public string nextCropId; /* and when that was asked for */ public long nextAskedUtcTicks; }
    /// <summary>What the runs of one dungeon brought since the player went in.</summary>
    [Serializable] public class RunHaul
    {
        public string dungeonId = "";
        public int runs, chests;
        // The map these runs turned up; empty for none.
        public string map = "";
        public long gold, styleXp, defenceXp;
        // The XP at the start, to count from.
        public long styleXpFrom, defenceXpFrom;
    }
    [Serializable] public struct BountyEntry
    {
        public string kind, targetId, rewardItemId;
        public int goal, progress, minLevel, rewardItemCount;
        public long gold;
        public bool claimed;
    }
    [Serializable] public struct MerchantOfferEntry { public string id, rarity, detail; public int cost, units, stock; }
    [Serializable] public struct ContractEntry { public string enemyId; public int goal, progress, marks; public long gold, xp; public bool taken; }
    [Serializable] public struct CampGoalEntry { public int done, alone; public bool reached, rewarded, rewardedAlone; }
    [Serializable] public struct CampGoalHelperEntry { public string playerId; public System.Collections.Generic.List<int> done; }
    [Serializable] public class QuestProgressEntry
    {
        public string id;
        public int progress;
        public bool accepted;
        public bool claimed;

        public string rewardStyle;
        /// <summary>For a quest with parts: how far each of them is.</summary>
        public System.Collections.Generic.List<QuestPartEntry> parts = new();
        public QuestProgressEntry Copy() => new() { rewardStyle = rewardStyle, id = id, progress = progress, accepted = accepted, claimed = claimed, parts = parts.ConvertAll(p => p.Copy()) };
    }

    [Serializable] public class QuestPartEntry
    {
        public string key;
        public int count;
        public QuestPartEntry Copy() => new() { key = key, count = count };
    }
}
