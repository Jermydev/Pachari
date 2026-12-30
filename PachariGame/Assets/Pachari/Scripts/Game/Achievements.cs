using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One goal that can be earned once per profile.</summary>
    public sealed class Achievement
    {
        public string Id { get; }
        /// <summary>The name a Steam version registers it under (ACH_...).</summary>
        public string SteamId { get; }
        public string Name { get; }
        /// <summary>The act of the story it is for; 0 for none.</summary>
        public int Act { get; private set; }
        /// <summary>Its name for this player: that of an act stays hidden until the story is there, as in the journal.</summary>
        public string NameFor(GameSession session) => Act > session.Quests.CurrentActNumber && !session.Achievements.IsEarned(Id) ? $"Act {Act}" : Name;
        internal static Achievement ForAct(int act, string id, string name, long gold) =>
            new(id, "Story", name, $"Finish Act {act} of the story.", 1, gold, s => IsClaimed(s, act) ? 1 : 0) { Act = act };
        // Its last reward was claimed. An older save that only stands behind the act has not finished it.
        private static bool IsClaimed(GameSession s, int act) =>
            s.Quests.Definitions.Any(q => q.ActNumber == act && q.IsActFinal && s.Quests.GetProgress(q.Id)?.claimed == true);
        public string Text { get; }
        public string Category { get; }
        public long Goal { get; }
        public long GoldReward { get; }
        public Func<GameSession, long> Progress { get; }
        private readonly Func<GameSession, long> goalOf;
        /// <summary>The goal for this profile: most are fixed, a few follow the game (for example the number of dungeons).</summary>
        public long GoalFor(GameSession session) => goalOf != null ? Math.Max(1, goalOf(session)) : Goal;

        public Achievement(string id, string category, string name, string text, long goal, long gold, Func<GameSession, long> progress, Func<GameSession, long> goalOf = null)
        { Id = id; SteamId = "ACH_" + id.ToUpperInvariant(); Category = category; Name = name; Text = text; Goal = goal; GoldReward = gold; Progress = progress; this.goalOf = goalOf; }
    }

    /// <summary>
    /// The place where a Steam version listens: register one and it hears every achievement the moment it is earned
    /// (and the ones found on load). The game itself makes no Steam calls.
    /// </summary>
    public interface IAchievementListener
    {
        void OnAchievementEarned(string steamId, string name);
    }

    public static class AchievementListeners
    {
        private static readonly List<IAchievementListener> Listeners = new();
        public static void Add(IAchievementListener listener) { if (listener != null && !Listeners.Contains(listener)) Listeners.Add(listener); }
        public static void Remove(IAchievementListener listener) => Listeners.Remove(listener);
        internal static void Notify(Achievement achievement) { foreach (var listener in Listeners.ToArray()) listener.OnAchievementEarned(achievement.SteamId, achievement.Name); }
    }

    public static class AchievementCatalog
    {
        // Nobody can earn these while the story is switched off. Who has them keeps them.
        private static readonly string[] OnlyWithStory = { "nights_all", "people_all" };
        /// <summary>Those that the lists show this player.</summary>
        public static IReadOnlyList<Achievement> ShownTo(Achievements board) => StorySwitch.IsOn ? All : All.Where(a => !OnlyWithStory.Contains(a.Id) || board?.IsEarned(a.Id) == true).ToList();

        public static readonly string[] Categories = { "Skills", "Fighting", "Story", "Wealth", "Companions", "Together" };
        private static readonly string[] GatheringSkills = { "woodcutting", "mining", "fishing", "herbalism", "hunting" };
        private static readonly string[] CraftingSkills = { "smithing", "cooking", "woodworking", "alchemy", "leatherworking", "weaving", "runecarving" };

        private static int StartTownLevels => TownCatalog.Buildings.Sum(b => b.StartLevel);
        private static long TownRaised(GameSession s) => Math.Max(s.Town.TotalLevels - StartTownLevels, s.Stats.Get(GameStats.TownUpgrades));

        private static long Best(GameSession s) => s.Skills.All.Select(pair => (long)s.Skills.GetLevel(pair.Key)).DefaultIfEmpty(1).Max();
        private static long Total(GameSession s) => s.Skills.All.Sum(pair => (long)s.Skills.GetLevel(pair.Key));
        private static long Clears(GameSession s) => s.Skill == null ? 0 : s.Skill.Dungeons.Count(d => s.Combat.DefeatedCount(d.Id) > 0);
        private static long Worked(GameSession s, string[] skills) => skills.Sum(id => s.Stats.Get(GameStats.ActionsIn(id)));
        // Checked every second, so a plain loop.
        private static long FullGrown(GameSession s)
        {
            long grown = 0;
            for (int i = 0; i < CompanionCatalog.All.Count; i++)
                if (s.Companions.StageOf(CompanionCatalog.All[i].Id) >= CompanionGrowth.Grown) grown++;
            return grown;
        }

        // The kinds of brew drunk once: counted from the day the counters began.
        private static long KindsDrunk(GameSession s)
        {
            long kinds = 0;
            for (int i = 0; i < BrewCatalog.All.Count; i++) if (s.Stats.Get(GameStats.DrunkOf(BrewCatalog.All[i].ItemId)) > 0) kinds++;
            return kinds;
        }
        // All four pieces of one crafted set of any fighting style: only crafting makes the pieces of these sets, and the set is known from what is worn.
        private static long WearsMadeArmour(GameSession s) => RaidFighter.Styles.Any(style => s.Equipment.ArmourSetFor(style) != null) ? 1 : 0;

        public static readonly IReadOnlyList<Achievement> All = new List<Achievement>
        {
            new("level_10", "Skills", "Getting the Hang of It", "Reach level 10 in any skill.", 10, 500, s => Best(s)),
            new("level_30", "Skills", "Skilled Hands", "Reach level 30 in any skill.", 30, 2000, s => Best(s)),
            new("level_60", "Skills", "Seasoned", "Reach level 60 in any skill.", 60, 10000, s => Best(s)),
            new("level_99", "Skills", "Master of One", "Reach level 99 in any skill.", 99, 100000, s => Best(s)),
            new("all_20", "Skills", "Jack of All Trades", "Reach level 20 in every skill.", 17, 5000, s => s.Skills.All.Count(p => s.Skills.GetLevel(p.Key) >= 20)),
            new("total_500", "Skills", "Well Rounded", "Reach 500 levels in all your skills together.", 500, 10000, s => Total(s)),
            new("total_1000", "Skills", "A Life's Work", "Reach 1,000 levels in all your skills together.", 1000, 50000, s => Total(s)),
            new("first_gather", "Skills", "First Haul", "Bring something home from the wild for the first time.", 1, 100, s => Worked(s, GatheringSkills)),
            new("first_craft", "Skills", "First Craft", "Make something with your own hands for the first time.", 1, 100, s => Worked(s, CraftingSkills)),
            new("first_harvest", "Skills", "Green Thumb", "Harvest a crop from your plots.", 1, 100, s => s.Stats.Get(GameStats.Harvests)),
            new("harvest_500", "Skills", "Field Hand", "Harvest 500 crops.", 500, 5000, s => s.Stats.Get(GameStats.Harvests)),
            new("actions_1000", "Skills", "Busy Hands", "Gather or make something 1,000 times.", 1000, 1000, s => s.Stats.Get(GameStats.Actions)),
            new("actions_25000", "Skills", "Never Idle", "Gather or make something 25,000 times.", 25000, 10000, s => s.Stats.Get(GameStats.Actions)),
            new("actions_250000", "Skills", "Tireless", "Gather or make something 250,000 times.", 250000, 100000, s => s.Stats.Get(GameStats.Actions)),
            new("brew_1", "Skills", "Something Is Bubbling", "Collect a brew from a cauldron.", 1, 500, s => s.Stats.Get(GameStats.CauldronsEmptied)),
            new("cauldrons_5", "Skills", "Five on the Fire", "Own all five cauldrons.", Cauldrons.Most, 50000, s => s.Cauldrons.Count),
            new("potions_5000", "Skills", "Bottled Up", "Brew 5,000 potions.", 5000, 25000, s => s.Stats.Get(GameStats.PotionsBrewed)),
            new("all_brews", "Skills", "A Sip of Everything", "Drink every kind of brew once.", 19, 25000, s => KindsDrunk(s), _ => BrewCatalog.All.Count),

            new("first_kill", "Fighting", "First Blood", "Defeat your first enemy.", 1, 100, s => s.Stats.Get(GameStats.Kills)),
            new("kills_100", "Fighting", "Monster Hunter", "Defeat 100 enemies.", 100, 500, s => s.Stats.Get(GameStats.Kills)),
            new("kills_1000", "Fighting", "Slayer", "Defeat 1,000 enemies.", 1000, 5000, s => s.Stats.Get(GameStats.Kills)),
            new("kills_10000", "Fighting", "Legion of One", "Defeat 10,000 enemies.", 10000, 50000, s => s.Stats.Get(GameStats.Kills)),
            new("first_boss", "Fighting", "Big Game", "Defeat your first boss.", 1, 5000, s => s.Stats.Get(GameStats.BossKills)),
            new("bosses_25", "Fighting", "Boss Rush", "Defeat 25 bosses.", 25, 25000, s => s.Stats.Get(GameStats.BossKills)),
            new("golden_1", "Fighting", "All That Glitters", "Defeat a golden enemy.", 1, 2000, s => s.Stats.Get(GameStats.Golden)),
            new("golden_25", "Fighting", "Golden Touch", "Defeat 25 golden enemies.", 25, 50000, s => s.Stats.Get(GameStats.Golden)),
            new("contract_1", "Fighting", "Hired Blade", "Finish a contract from the notice board in town.", 1, 1000, s => s.Stats.Get(GameStats.Contracts)),
            new("contract_50", "Fighting", "Garrick's Best", "Finish 50 contracts from the notice board in town.", 50, 50000, s => s.Stats.Get(GameStats.Contracts)),
            new("first_dungeon", "Fighting", "Delver", "Complete your first dungeon.", 1, 1000, s => Clears(s)),
            new("all_dungeons", "Fighting", "Vault Breaker", "Complete every dungeon.", 12, 50000, s => Clears(s), s => s.Skill?.Dungeons.Count ?? 12),
            new("combat_50", "Fighting", "Veteran", "Reach level 50 in Knight, Ranger, Mage or Defense.", 50, 5000, s => CombatManager.CombatLevelFor(s.Skills)),
            new("combat_99", "Fighting", "Warlord", "Reach level 99 in Knight, Ranger, Mage or Defense.", 99, 100000, s => CombatManager.CombatLevelFor(s.Skills)),
            new("first_fall", "Fighting", "Back on Your Feet", "Fall in battle once. Everyone does.", 1, 100, s => s.Stats.Get(GameStats.Deaths)),
            new("withstood_1", "Fighting", "Not Today", "Block a heavy blow with your stance.", 1, 500, s => s.Stats.Get(GameStats.Withstood)),
            new("withstood_1000", "Fighting", "Like a Wall", "Block 1,000 heavy blows with your stance.", 1000, 25000, s => s.Stats.Get(GameStats.Withstood)),
            new("struck_back_100", "Fighting", "Right Back at You", "Block a heavy blow and strike back, 100 times.", 100, 10000, s => s.Stats.Get(GameStats.StruckBack)),
            new("own_armor", "Fighting", "Made It Myself", "Wear all four pieces of an armor set that you made.", 1, 2000, s => WearsMadeArmour(s)),

            Achievement.ForAct(1, "act_1", "One Fire", 2000),
            Achievement.ForAct(4, "act_2", "Five Boats", 5000),
            Achievement.ForAct(8, "act_3", "Are You Warm Enough?", 25000),
            Achievement.ForAct(12, "act_4", "The Top Button", 100000),
            new("quests_10", "Story", "Contract Worker", "Finish 10 quests from the Quest Board.", 10, 3000, s => s.Quests.GetCompleted().Count()),
            new("quests_all", "Story", "Guild Legend", "Finish every quest on the Quest Board.", 1, 50000, s => s.Quests.GetCompleted().Count() >= s.Quests.Definitions.Count ? 1 : 0),
            new("bounty_1", "Story", "Odd Jobs", "Finish a daily bounty from the Quest Board.", 1, 500, s => s.Stats.Get(GameStats.BountiesDone)),
            new("bounty_30", "Story", "Reliable Hand", "Finish 30 daily bounties from the Quest Board.", 30, 10000, s => s.Stats.Get(GameStats.BountiesDone)),
            new("bounty_sweep", "Story", "Clean Sweep", "Finish all three daily bounties from the Quest Board in one day.", 1, 2000, s => s.Stats.Get(GameStats.BountyDays)),
            new("bounty_days_10", "Story", "Regular", "Finish all three daily bounties on 10 different days.", 10, 25000, s => s.Stats.Get(GameStats.BountyDays)),
            new("stories", "Story", "Lost Pages", "Find every story page for your journal.", 25, 50000, s => s.Stories?.FoundCount ?? 0, _ => Stories.PageCount),
            new("nights_all", "Story", "Night Owl", "See every campfire night in the story.", 11, 25000, s => s.Fire?.NightsSeen ?? 0, s => s.Fire?.NightCount ?? 11),
            new("people_all", "Story", "I Know These People", "Read the page of every person in your journal.", 19, 10000, s => s.People?.FullyReadCount ?? 0, s => s.People?.PeopleCount ?? 19),

            new("gold_10k", "Wealth", "Pocket Money", "Earn 10,000 gold.", 10000, 500, s => s.Stats.Get(GameStats.GoldEarned)),
            new("gold_1m", "Wealth", "Fortune", "Earn 1,000,000 gold.", 1000000, 10000, s => s.Stats.Get(GameStats.GoldEarned)),
            new("gold_100m", "Wealth", "Dragon's Hoard", "Earn 100,000,000 gold.", 100000000, 100000, s => s.Stats.Get(GameStats.GoldEarned)),
            new("map_1", "Wealth", "X Marks the Spot", "Put a treasure map together and dig up its treasure.", 1, 5000, s => s.Stats.Get(GameStats.Treasures)),

            new("pet_1", "Companions", "A Friend for the Road", "Find your first companion.", 1, 2000, s => s.Companions.FoundCount),
            new("pet_grown", "Companions", "All Grown Up", "Raise a companion until it is fully grown.", 1, 25000, s => FullGrown(s)),

            new("town_1", "Together", "First Wall Up", "Upgrade or build your first building.", 1, 1000, s => TownRaised(s)),
            new("town_10", "Together", "Builders", "Upgrade your town by 10 levels.", 10, 10000, s => TownRaised(s)),
            new("town_all", "Together", "Town Reborn", "Upgrade every building in town to its highest level.", Math.Max(1, TownCatalog.Buildings.Count * TownCatalog.MaxLevel - StartTownLevels), 200000, s => TownRaised(s)),
            new("camp_goal", "Together", "Pulling Together", "Finish one of the daily camp tasks.", 1, 2000, s => s.Stats.Get(GameStats.CampGoalsDone)),
            new("camp_goals_25", "Together", "Camp Hero", "Finish 25 daily camp tasks.", 25, 25000, s => s.Stats.Get(GameStats.CampGoalsDone)),
            new("camp_10h", "Together", "Good Company", "Spend 10 hours in camp with other players.", 600, 5000, s => s.Stats.Get(GameStats.CampMinutes)),
            new("camp_100h", "Together", "Campfire Veteran", "Spend 100 hours in camp with other players.", 6000, 50000, s => s.Stats.Get(GameStats.CampMinutes)),
            new("camp_full", "Together", "Full House", "Be in a full camp with three other players.", 1, 5000, s => s.Stats.Get(GameStats.FullCamps)),
            new("raid_joined", "Together", "Into the Fray", "Join a weekend raid.", 1, 5000, s => s.Stats.Get(GameStats.RaidsJoined)),
            new("raid_1", "Together", "Raid Victor", "Win a weekend raid.", 1, 20000, s => s.Stats.Get(GameStats.RaidsWon)),
            new("raid_10", "Together", "Raid Veteran", "Win 10 weekend raids.", 10, 100000, s => s.Stats.Get(GameStats.RaidsWon)),
            new("trade_1", "Together", "Fair Trade", "Trade with another player at your camp.", 1, 1000, s => s.Stats.Get(GameStats.TradesDone)),
            new("trade_25", "Together", "Merchant Prince", "Trade with other players at your camp 25 times.", 25, 20000, s => s.Stats.Get(GameStats.TradesDone)),
        };

        public static Achievement Find(string id) => All.FirstOrDefault(a => a.Id == id);
        /// <summary>Those that only the main story gives.</summary>
        internal static bool IsOfTheStory(Achievement a) => a.Act > 0 || a.Id is "quests_10" or "quests_all" || OnlyWithStory.Contains(a.Id);
    }

    /// <summary>
    /// A profile's achievements. They are checked about once a second. The first check after a profile opens is
    /// quiet: everything earned before this feature (or while away) is given at once, with one summary instead of a
    /// pop-up each. Later ones are announced one by one. Each pays a little gold once.
    /// </summary>
    public sealed class Achievements
    {
        private readonly GameSession session;
        private readonly Action<long> awardGold;
        private readonly HashSet<string> earned = new(StringComparer.Ordinal);
        private bool caughtUp;

        public IReadOnlyCollection<string> Earned => earned;
        public int EarnedCount => earned.Count;
        public bool IsEarned(string id) => earned.Contains(id ?? "");

        /// <summary>One just earned, with the gold it paid.</summary>
        public event Action<Achievement> Unlocked;
        /// <summary>Several found at once on opening a profile: how many, and the gold they paid altogether.</summary>
        public event Action<int, long> CaughtUp;
        public event Action Changed;

        public Achievements(GameSession session, Action<long> awardGold) { this.session = session; this.awardGold = awardGold; }

        public static long ProgressOf(Achievement achievement, GameSession session) => Math.Min(achievement.GoalFor(session), Math.Max(0, achievement.Progress(session)));

        public void Check()
        {
            List<Achievement> fresh = null;
            foreach (var achievement in AchievementCatalog.All)
                if (!earned.Contains(achievement.Id) && achievement.Progress(session) >= achievement.GoalFor(session))
                    (fresh ??= new List<Achievement>()).Add(achievement);
            bool quiet = !caughtUp;
            caughtUp = true;
            if (fresh == null) return;
            long gold = 0;
            foreach (var achievement in fresh)
            {
                earned.Add(achievement.Id);
                gold += achievement.GoldReward;
                awardGold?.Invoke(achievement.GoldReward);
                AchievementListeners.Notify(achievement);
                if (!quiet) Unlocked?.Invoke(achievement);
            }
            if (quiet) CaughtUp?.Invoke(fresh.Count, gold);
            Changed?.Invoke();
        }

        /// <summary>Developer tool: the story was moved. What belongs to it is earned or open as it stands now, without gold and without a word.</summary>
        internal void FollowTheStory()
        {
            foreach (var achievement in AchievementCatalog.All.Where(AchievementCatalog.IsOfTheStory))
                if (achievement.Progress(session) >= achievement.GoalFor(session)) earned.Add(achievement.Id);
                else earned.Remove(achievement.Id);
            Changed?.Invoke();
        }

        public void Save(SaveData data) => data.achievementsEarned = earned.ToList();

        /// <summary>Known ids come back as earned; a profile that never had any starts the quiet first check from nothing.</summary>
        public void Restore(SaveData data)
        {
            earned.Clear();
            caughtUp = false;
            if (data?.achievementsEarned == null) return;
            foreach (string id in data.achievementsEarned)
                if (AchievementCatalog.Find(id) != null) earned.Add(id);
        }
    }
}
