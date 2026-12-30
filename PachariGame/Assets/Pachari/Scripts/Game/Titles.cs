using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A title to show beside the name, and its picture as a badge. Looks only: it changes no numbers.</summary>
    public sealed class Title
    {
        public string Id { get; }
        public string Name { get; }
        /// <summary>How to earn it, for the list.</summary>
        public string How { get; }
        /// <summary>Skills, Fighting, Adventure or Collections.</summary>
        public string Group { get; }
        /// <summary>Where its badge picture comes from: "skill:mining", "trophy:boss", "sign:tower" or "item:pine_logs".</summary>
        public string Picture { get; }
        /// <summary>True for the titles of item sets. The message about the set names those already.</summary>
        public bool IsFromSet { get; }
        /// <summary>True for the titles of level goals, which are named in the message about the goal.</summary>
        public bool IsFromGoal { get; }
        internal readonly Func<GameSession, bool> IsEarned;

        internal Title(string id, string name, string how, string group, string picture, Func<GameSession, bool> isEarned, bool fromSet = false, bool fromGoal = false)
        { Id = id; Name = name; How = how; Group = group; Picture = picture; IsEarned = isEarned; IsFromSet = fromSet; IsFromGoal = fromGoal; }
    }

    /// <summary>
    /// Every title there is, in one list: skills at 50 and 99, achievements, raid trophies, the monster book, the tower, companions
    /// and the item sets. Campmates only send ids, so a name on screen always comes from this list.
    /// </summary>
    public sealed class TitleCatalog
    {
        /// <summary>The most characters a message about title and badges may have.</summary>
        public const int LongestText = 200;
        public const int MostBadges = 3;

        private static readonly Dictionary<string, string> Masters = new()
        {
            ["woodcutting"] = "Master Woodcutter", ["mining"] = "Master Miner", ["fishing"] = "Master Angler", ["herbalism"] = "Master Herbalist",
            ["farming"] = "Master Farmer", ["hunting"] = "Master Hunter", ["smithing"] = "Master Smith", ["woodworking"] = "Master Woodworker",
            ["cooking"] = "Master Cook", ["alchemy"] = "Master Alchemist", ["leatherworking"] = "Master Leatherworker", ["weaving"] = "Master Weaver",
            ["runecarving"] = "Master Runecarver",
            ["melee"] = "Master Knight", ["ranged"] = "Master Ranger", ["magic"] = "Master Mage", ["defence"] = "Master Defender",
        };

        private static SkillDatabase builtFor;
        private static TitleCatalog built;
        private readonly Dictionary<string, Title> byId = new(StringComparer.Ordinal);

        public IReadOnlyList<Title> All { get; }
        public Title Find(string id) => id != null && byId.TryGetValue(id, out var title) ? title : null;

        /// <summary>The list for this game data; made once.</summary>
        public static TitleCatalog For(SkillDatabase database)
        {
            if (built == null || builtFor != database) { built = new TitleCatalog(database); builtFor = database; }
            return built;
        }

        private TitleCatalog(SkillDatabase database)
        {
            var all = new List<Title>();
            All = all;
            if (database == null) return;
            var skills = database.Skills.Where(s => s != null).ToList();
            foreach (var skill in skills)
            {
                string id = skill.Id;
                all.Add(new Title("skill." + id, Masters.TryGetValue(id, out string name) ? name : skill.DisplayName + " Master", $"Reach level {XpTable.MaxLevel} {CombatManager.InSkill(skill)}.",
                    "Skills", "skill:" + id, s => s.Skills.GetLevel(id) >= XpTable.MaxLevel));
            }
            // The halfway titles of the level goals: their own message names them.
            foreach (var (id, name, picture) in LevelGoalCatalog.Titles)
                if (skills.Find(k => k.Id == id) is { } trained)
                    all.Add(new Title(LevelGoalCatalog.TitleIdFor(id), name, $"Reach level 50 {CombatManager.InSkill(trained)}.", "Skills", picture, s => s.LevelGoals.IsReached(id, 50), fromGoal: true));
            all.Add(new Title("skills.all", "Grandmaster", $"Reach level {XpTable.MaxLevel} in every skill.", "Skills", "sign:title_grandmaster",
                s => skills.All(k => s.Skills.GetLevel(k.Id) >= XpTable.MaxLevel)));

            void FromAchievement(string id, string name, string group)
            {
                if (AchievementCatalog.Find(id) is { } achievement)
                    all.Add(new Title("feat." + id, name, achievement.Text, group, "sign:goal_" + id, s => s.Achievements.IsEarned(id)));
            }
            FromAchievement("all_20", "Jack of All Trades", "Skills");
            FromAchievement("total_1000", "The Learned", "Skills");
            FromAchievement("actions_250000", "The Tireless", "Skills");
            FromAchievement("kills_10000", "Legion of One", "Fighting");
            FromAchievement("bosses_25", "Boss Breaker", "Fighting");
            FromAchievement("all_dungeons", "Vault Breaker", "Fighting");
            foreach (var boss in RaidCatalog.Bosses)
            {
                string id = boss.Id;
                all.Add(new Title("raid." + id, $"Bane of {ItemCatalog.InText(boss.Name)}", $"Win the weekend raid against {ItemCatalog.InText(boss.Name)}.", "Fighting", "trophy:" + id, s => s.Raids.HasTrophy(id)));
            }
            FromAchievement("raid_10", "Raid Veteran", "Fighting");
            foreach (var (floor, name, picture) in new[] { (20, "Tower Climber", "sign:tower"), (40, "Above the Clouds", "sign:tower_above_the_clouds") })
                all.Add(new Title($"tower.{floor}", name, $"Beat floor {floor} of the Endless Tower.", "Fighting", picture, s => s.Tower.BestFloor >= floor));
            all.Add(new Title("book.5", "Monster Scholar", "Finish 5 places in the monster book.", "Fighting", "sign:title_monster_scholar", s => s.Book.FinishedPlaces >= 5));
            all.Add(new Title("book.all", "Monster Sage", "Finish every place in the monster book.", "Fighting", "sign:title_monster_sage", s => s.Book.Places.Count > 0 && s.Book.FinishedPlaces >= s.Book.Places.Count));
            FromAchievement("act_4", "Lightbringer", "Adventure");
            FromAchievement("quests_all", "Guild Legend", "Adventure");
            FromAchievement("gold_100m", "Dragon's Heir", "Adventure");
            FromAchievement("town_all", "Town Founder", "Adventure");
            FromAchievement("camp_goals_25", "Camp Hero", "Adventure");
            FromAchievement("trade_25", "Merchant Prince", "Adventure");
            // These two had an achievement once and keep their ids, so whoever wears one goes on wearing it.
            all.Add(new Title("feat.pet_5", "Friend of Beasts", "Find 5 companions.", "Adventure", "item:goose_feather", s => s.Companions.FoundCount >= 5));
            all.Add(new Title("feat.pet_all", "Pack Leader", "Find every companion.", "Adventure", "item:cow_leather", s => s.Companions.FoundCount >= CompanionCatalog.All.Count));

            foreach (var (story, picture) in new[] { ("fall_of_pachari", "starfall_core"), ("five_keepers", "sealkeepers_lantern"), ("old_road", "cow_leather_boots"), ("great_beasts", "mirejaw_shard"), ("forgotten_crowns", "crown_of_golden_wheat") })
                if (Stories.FindStory(story) is { } tale)
                    all.Add(new Title("story." + story, tale.Title, $"Find all {tale.Pages.Count} pages of the story {tale.Name}.", "Adventure", "item:" + picture, s => s.Stories.IsWhole(tale)));

            foreach (var set in ItemSetCatalog.Build(database))
            {
                string id = set.Id;
                if (set.Title != null)
                    all.Add(new Title("set." + id, set.Title, $"Finish the set {set.Name}: {set.Pieces.Count} items. Claim it in your journal.", "Collections", "item:" + set.Pieces[^1], s => s.ItemSets.IsClaimed(id), fromSet: true));
            }
            foreach (var title in all) byId[title.Id] = title;
        }

        // ---- What campmates send: "title|badge|badge|badge", ids only ----

        public static string Write(string titleId, IEnumerable<string> badgeIds) =>
            string.IsNullOrEmpty(titleId) && !badgeIds.Any() ? "" : string.Join("|", badgeIds.Prepend(titleId ?? ""));

        /// <summary>Reads a campmate's choice. Anything that is not in the list is left out.</summary>
        public (Title title, List<Title> badges) Read(string text)
        {
            var parts = (text ?? "").Split('|');
            return (Find(parts[0]), parts.Skip(1).Select(Find).Where(t => t != null).Distinct().Take(MostBadges).ToList());
        }
    }

    /// <summary>
    /// The titles a profile has earned, the one it shows and up to three badges. Earned is earned: losing a level later
    /// takes nothing away. The first check after opening a profile is quiet, like the achievements.
    /// </summary>
    public sealed class Titles
    {
        private readonly GameSession session;
        private readonly TitleCatalog catalog;
        private readonly HashSet<string> earned = new(StringComparer.Ordinal);
        private readonly List<string> badges = new();
        private bool caughtUp;

        public IReadOnlyList<Title> All => catalog.All;
        public TitleCatalog Catalog => catalog;
        public int EarnedCount => earned.Count;
        public bool IsEarned(string id) => id != null && earned.Contains(id);
        /// <summary>The title shown beside the name, or null.</summary>
        public Title Chosen { get; private set; }
        public IReadOnlyList<string> BadgeIds => badges;
        /// <summary>What campmates get to see (ids only); "" for nothing.</summary>
        public string Shown { get; private set; } = "";

        /// <summary>New titles while playing. Those of item sets and level goals are not in it: their own messages name them.</summary>
        public event Action<IReadOnlyList<Title>> Unlocked;
        public event Action Changed;

        public Titles(GameSession session, SkillDatabase database) { this.session = session; catalog = TitleCatalog.For(database); }

        public void Check()
        {
            List<Title> fresh = null;
            foreach (var title in catalog.All)
                if (!earned.Contains(title.Id) && title.IsEarned(session)) (fresh ??= new List<Title>()).Add(title);
            bool quiet = !caughtUp;
            caughtUp = true;
            if (fresh == null) return;
            foreach (var title in fresh) earned.Add(title.Id);
            Changed?.Invoke();
            if (quiet) return;
            fresh.RemoveAll(t => t.IsFromSet || t.IsFromGoal);
            if (fresh.Count > 0) Unlocked?.Invoke(fresh);
        }

        /// <summary>Shows this title beside the name; null shows none.</summary>
        public bool Choose(string id)
        {
            if (!string.IsNullOrEmpty(id) && !IsEarned(id)) return false;
            Chosen = catalog.Find(id);
            Refresh();
            return true;
        }

        public bool HasBadge(string id) => badges.Contains(id);

        /// <summary>Puts a badge on or takes it off. False when three are on already or the title is not earned.</summary>
        public bool ToggleBadge(string id)
        {
            if (!badges.Remove(id))
            {
                if (!IsEarned(id) || badges.Count >= TitleCatalog.MostBadges) return false;
                badges.Add(id);
            }
            Refresh();
            return true;
        }

        /// <summary>Developer tool, after the achievements: the titles of the story are earned or gone with them.</summary>
        internal void FollowTheStory()
        {
            foreach (var achievement in AchievementCatalog.All.Where(AchievementCatalog.IsOfTheStory))
                if (catalog.Find("feat." + achievement.Id) is { } title)
                    if (title.IsEarned(session)) earned.Add(title.Id);
                    else earned.Remove(title.Id);
            if (Chosen != null && !IsEarned(Chosen.Id)) Chosen = null;
            badges.RemoveAll(id => !IsEarned(id));
            Refresh();
        }

        private void Refresh()
        {
            Shown = TitleCatalog.Write(Chosen?.Id, badges);
            Changed?.Invoke();
        }

        public void Save(SaveData data)
        {
            data.titlesEarned = earned.ToList();
            data.titleShown = Chosen?.Id ?? "";
            data.badgesShown = badges.ToList();
        }

        // The title of a set whose name changed (see ItemSetCatalog.IdNow).
        private static string IdNow(string id) => id != null && id.StartsWith("set.", StringComparison.Ordinal) ? "set." + ItemSetCatalog.IdNow(id.Substring(4)) : id;

        public void Restore(SaveData data)
        {
            earned.Clear();
            badges.Clear();
            caughtUp = false;
            if (data?.titlesEarned != null) foreach (string id in data.titlesEarned.Select(IdNow)) if (catalog.Find(id) != null) earned.Add(id);
            Chosen = IsEarned(IdNow(data?.titleShown)) ? catalog.Find(IdNow(data.titleShown)) : null;
            if (data?.badgesShown != null)
                foreach (string id in data.badgesShown.Select(IdNow)) if (IsEarned(id) && badges.Count < TitleCatalog.MostBadges && !badges.Contains(id)) badges.Add(id);
            Shown = TitleCatalog.Write(Chosen?.Id, badges);
        }
    }
}
