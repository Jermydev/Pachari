using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One of the four rewards of a skill that come with a level.</summary>
    public sealed class LevelGoal
    {
        public string SkillId { get; }
        /// <summary>The level that gives it.</summary>
        public int Level { get; }
        /// <summary>What it adds to the skill for good.</summary>
        public GearPerk Perk { get; }
        public int Amount { get; }
        /// <summary>The title that comes with it (see TitleCatalog), or null.</summary>
        public string TitleId { get; }
        /// <summary>The dye that comes with it (see LevelGoalCatalog.Dyes), or null.</summary>
        public string LookId { get; }
        /// <summary>The secret recipe that comes with it (see SecretRecipes), or null.</summary>
        public string RecipeId { get; }
        /// <summary>The name in saves, "mining.25". Its number is not the level any more: work skills give that one at level 30.</summary>
        public string Id { get; }

        internal LevelGoal(string skillId, int number, int level, GearPerk perk, int amount, string titleId = null, string lookId = null)
        { SkillId = skillId; Id = skillId + "." + number; Level = level; Perk = perk; Amount = amount; TitleId = titleId; LookId = lookId; RecipeId = SecretRecipes.OfGoal(skillId, level)?.Id; }

        /// <summary>"+2% XP", without the name of the skill.</summary>
        public string BonusText => GearPerks.Sentence(Perk, Amount, SkillId);

        /// <summary>Everything it gives: "Title Rock Breaker, 3% more items". The name of its secret recipe is told only once it is <paramref name="reached"/>.</summary>
        public string RewardText(TitleCatalog titles, SkillDatabase reached = null)
        {
            var parts = new List<string>();
            if (titles?.Find(TitleId) is { } title) parts.Add($"Title {title.Name}");
            if (Wardrobe.Find(LookId) is { } look) parts.Add($"Dye {look.Name}");
            parts.Add(parts.Count == 0 ? BonusText : GearPerks.Describe(Perk, Amount, SkillId));
            if (RecipeId != null) parts.Add(reached?.FindAction(RecipeId)?.Item is { } item ? $"secret recipe {item.DisplayName}" : "a secret recipe");
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// The level goals of every skill: first a little more XP, at 50 a title and more items, then a dye of the skill's own
    /// and more XP, at 99 the master's title (TitleCatalog has those) and more items. Fighting earns gold in place of items.
    /// The work skills share their road with the steps of Mastery (SkillMasteryCatalog), so their levels are spread evenly with those.
    /// </summary>
    public static class LevelGoalCatalog
    {
        // The numbers in the saved names. They never change, whatever the levels become.
        private static readonly int[] Numbers = { 25, 50, 75, 99 };
        private static readonly int[] WorkLevels = { 30, 50, 70, 99 }, FightLevels = { 25, 50, 75, 99 };
        public static IReadOnlyList<int> LevelsOf(string skillId) => CombatSkills.Contains(skillId) ? FightLevels : WorkLevels;

        /// <summary>The titles for level 50, with the finished picture each badge shows.</summary>
        public static readonly IReadOnlyList<(string skillId, string title, string picture)> Titles = new[]
        {
            ("woodcutting", "Timberhand", "item:birch_logs"), ("mining", "Rock Breaker", "item:iron_ore"), ("fishing", "River Friend", "item:raw_trout"),
            ("herbalism", "Meadow Walker", "item:chamomile"), ("farming", "Green Thumb", "item:potato"), ("hunting", "Trail Reader", "item:fox_leather"),
            ("smithing", "Hammerhand", "item:iron_bar"), ("woodworking", "Woodcarver", "item:oak_staff"), ("cooking", "Camp Cook", "item:cooked_trout"),
            ("alchemy", "Potion Brewer", "item:minor_health_potion"), ("leatherworking", "Hide Stitcher", "item:deer_leather"), ("weaving", "Threadspinner", "item:linen_cloth_robe"),
            ("melee", "Blade Bearer", "item:iron_sword"), ("ranged", "Sharp Eye", "item:oak_bow"), ("magic", "Spellcaster", "item:oak_wand"), ("defence", "Shield Bearer", "item:steel_shield"),
        };

        /// <summary>The dyes of the third goal, one for each skill. They are never sold.</summary>
        public static readonly IReadOnlyList<(string skillId, LookItem dye)> Dyes = new[]
        {
            ("woodcutting", Dye("pine_green", "Pine Green", 110, 170, 95)), ("mining", Dye("cobalt", "Cobalt", 85, 120, 215)),
            ("fishing", Dye("deep_sea", "Deep Sea", 50, 110, 160)), ("herbalism", Dye("fresh_clover", "Fresh Clover", 120, 215, 85)),
            ("farming", Dye("ripe_pumpkin", "Ripe Pumpkin", 245, 155, 50)), ("hunting", Dye("fox_red", "Fox Red", 205, 110, 55)),
            ("smithing", Dye("forge_iron", "Forge Iron", 95, 95, 105)), ("woodworking", Dye("walnut", "Walnut", 150, 105, 70)),
            ("cooking", Dye("hot_paprika", "Hot Paprika", 220, 70, 40)), ("alchemy", Dye("potion_pink", "Potion Pink", 245, 95, 200)),
            ("leatherworking", Dye("saddle_tan", "Saddle Tan", 215, 175, 125)), ("weaving", Dye("lilac_silk", "Lilac Silk", 205, 175, 245)),
            ("melee", Dye("battle_red", "Battle Red", 170, 30, 35)), ("ranged", Dye("forest_shade", "Forest Shade", 55, 110, 75)),
            ("magic", Dye("arcane_blue", "Arcane Blue", 90, 75, 240)), ("defence", Dye("old_bronze", "Old Bronze", 175, 140, 60)),
        };

        private static LookItem Dye(string id, string name, byte r, byte g, byte b) => new(id, name, 0, (r, g, b));

        public static LookItem FindDye(string id)
        {
            foreach (var (_, dye) in Dyes) if (dye.Id == id) return dye;
            return null;
        }
        /// <summary>The goal that gives this dye, or null.</summary>
        public static LevelGoal GoalOfLook(string id) => All.FirstOrDefault(g => id != null && g.LookId == id);

        public static string TitleIdFor(string skillId) => "goal." + skillId;

        public static readonly IReadOnlyList<LevelGoal> All = Build();

        private static List<LevelGoal> Build()
        {
            var all = new List<LevelGoal>();
            foreach (var (id, _, _) in Titles)
            {
                // More items mean nothing in a fight: there it is gold from enemies. Defence helps every style.
                var more = CombatSkills.Contains(id) ? GearPerk.EnemyGold : GearPerk.Yield;
                var at = LevelsOf(id);
                all.Add(new LevelGoal(id, Numbers[0], at[0], GearPerk.Xp, 2));
                all.Add(new LevelGoal(id, Numbers[1], at[1], more, 3, titleId: TitleIdFor(id)));
                all.Add(new LevelGoal(id, Numbers[2], at[2], GearPerk.Xp, 2, lookId: Dyes.First(d => d.skillId == id).dye.Id));
                all.Add(new LevelGoal(id, Numbers[3], at[3], more, 5, titleId: "skill." + id));
            }
            return all;
        }

        public static IEnumerable<LevelGoal> ForSkill(string skillId) => All.Where(g => g.SkillId == skillId);
        public static LevelGoal Find(string id) => All.FirstOrDefault(g => g.Id == id);
    }

    /// <summary>
    /// The level goals a profile has reached. Reached is reached: a level lost by falling takes nothing away. A profile from
    /// before they existed gets everything it has the level for when it is opened, told in one line of the welcome window.
    /// </summary>
    public sealed class LevelGoals
    {
        private readonly GameSession session;
        private readonly HashSet<string> reached = new(StringComparer.Ordinal);
        // The sums are asked for with every bit of XP.
        private readonly Dictionary<(string skillId, GearPerk perk), int> sums = new();

        /// <summary>A goal was just reached, also while time away is played out. Other rewards can hang on it, such as a secret recipe.</summary>
        public event Action<LevelGoal> Reached;

        public LevelGoals(GameSession session) { this.session = session; }

        public int ReachedCount => reached.Count;
        /// <summary>Whether the profile has the goal that this level gives.</summary>
        public bool IsReached(string skillId, int level) => LevelGoalCatalog.All.Any(g => g.SkillId == skillId && g.Level == level && reached.Contains(g.Id));
        public bool IsReached(LevelGoal goal) => goal != null && reached.Contains(goal.Id);
        /// <summary>The next one of a skill, or null when all are reached.</summary>
        public LevelGoal NextFor(string skillId) => LevelGoalCatalog.ForSkill(skillId).FirstOrDefault(g => !IsReached(g));
        public int Sum(string skillId, GearPerk perk) => sums.TryGetValue((skillId ?? "", perk), out int sum) ? sum : 0;
        /// <summary>More gold from enemies while fighting in this style: the style's own goals and Defence's.</summary>
        public int EnemyGoldFor(string style) => Sum(style, GearPerk.EnemyGold) + Sum("defence", GearPerk.EnemyGold);

        internal void OnLevel(string skillId, int level)
        {
            if (level < LevelGoalCatalog.LevelsOf(skillId)[0]) return;
            foreach (var goal in LevelGoalCatalog.All)
                if (goal.SkillId == skillId && goal.Level <= level && Grant(goal)) Reached?.Invoke(goal);
        }

        private bool Grant(LevelGoal goal)
        {
            if (!reached.Add(goal.Id)) return false;
            sums[(goal.SkillId, goal.Perk)] = Sum(goal.SkillId, goal.Perk) + goal.Amount;
            if (goal.LookId != null) session.Wardrobe.Add(goal.LookId);
            return true;
        }

        /// <summary>The goals of a skill that was reset are gone, with their bonuses and dye: reaching them again gives them again.</summary>
        internal void Forget(string skillId)
        {
            foreach (var goal in LevelGoalCatalog.ForSkill(skillId))
                if (reached.Remove(goal.Id) && goal.LookId != null) session.Wardrobe.Remove(goal.LookId);
            foreach (var key in sums.Keys.Where(k => k.skillId == skillId).ToList()) sums.Remove(key);
        }

        internal void Save(SaveData data) => data.levelGoals.AddRange(reached);

        /// <summary>Returns how many goals the profile had the level for but not got yet.</summary>
        internal int Restore(SaveData data)
        {
            // While the save's XP was put in, every goal up to its levels was noted. That was nothing new.
            reached.Clear();
            sums.Clear();
            if (data?.levelGoals != null)
                foreach (string id in data.levelGoals) if (LevelGoalCatalog.Find(id) is { } goal) Grant(goal);
            int late = 0;
            foreach (var goal in LevelGoalCatalog.All)
                if (session.Skills.GetLevel(goal.SkillId) >= goal.Level && Grant(goal)) late++;
            return late;
        }
    }

    public partial class GameSession
    {
        /// <summary>Four rewards of each skill for its levels.</summary>
        public LevelGoals LevelGoals { get; private set; }
        /// <summary>One of two bonuses at some steps of Mastery.</summary>
        public MasteryChoices Choices { get; private set; }

        private void WireLevelGoals()
        {
            LevelGoals = new LevelGoals(this);
            Choices = new MasteryChoices(this);
            Skills.XpChanged += (skill, before, now) => { if (now > before) LevelGoals.OnLevel(skill, now); };
            var book = Combat.GoldBonusPercent;
            Combat.GoldBonusPercent = enemyId => (book?.Invoke(enemyId) ?? 0) + LevelGoals.EnemyGoldFor(Combat.ActiveSkillId);
        }

        // What level goals and mastery choices add to a skill, in percent.
        private int GoalPerkOf(string skillId, GearPerk perk) => LevelGoals.Sum(skillId, perk) + Choices.Sum(skillId, perk);

        private void RestoreLevelGoals(SaveData data)
        {
            int late = LevelGoals.Restore(data);
            Choices.Restore(data);
            if (late == 0) return;
            string have = late == 1 ? "You have 1 of them already" : $"You have {late} of them already";
            string choose = Choices.OpenCount == 0 ? "" : Choices.OpenCount == 1 ? " One Mastery bonus also waits for you to choose." : $" {Choices.OpenCount} Mastery bonuses also wait for you to choose.";
            // A save that has goals knows them: since then a level needs less XP, or a reward comes at a lower level.
            if (data?.levelGoals?.Count > 0) LoadNotes.Add($"Some Mastery rewards come sooner now, so you got {(late == 1 ? "one" : late.ToString())} at once.{choose} Press Mastery on a skill's page to see {(late == 1 ? "it" : "them")}.");
            else LoadNotes.Add($"Mastery gives more now: every skill has four more rewards for its levels. {have}.{choose} Press Mastery on a skill's page to see them.");
        }

        private void SaveLevelGoals(SaveData data)
        {
            LevelGoals.Save(data);
            Choices.Save(data);
        }
    }
}
