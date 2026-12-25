using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum SecretSource
    {
        /// <summary>Written on a story page.</summary>
        Story,
        /// <summary>In a treasure chest.</summary>
        Chest,
        /// <summary>Part of a level goal (see LevelGoals), which also tells the player about it.</summary>
        Level,
    }

    public sealed class SecretRecipe
    {
        /// <summary>The recipe's action.</summary>
        public string Id { get; }
        public SecretSource Source { get; }
        /// <summary>The story page or the skill.</summary>
        public string Target { get; }
        public int Level { get; }
        public string Hint { get; }

        public SecretRecipe(string id, SecretSource source, string target, int level, string hint)
        { Id = id; Source = source; Target = target; Level = level; Hint = hint; }
    }

    /// <summary>
    /// Twelve crafting recipes that no list shows until the player has found them: on a story page, in a treasure chest or with
    /// a level goal. They are kept apart from a skill's other recipes (SkillDefinition.SecretActions), so
    /// nothing else in the game can give them away. Other code may hand one out with <see cref="Learn"/>.
    /// </summary>
    public sealed class SecretRecipes
    {
        public static readonly IReadOnlyList<SecretRecipe> All = new[]
        {
            new SecretRecipe("secret.weavers_honey_cakes", SecretSource.Level, "weaving", 30, "Weavers bake something sweet. Reach Weaving level 30."),
            new SecretRecipe("secret.night_watch_pie", SecretSource.Story, "old_road.4", 0, "Somebody baked a pie on the Old Road. Find page 4 of that story."),
            new SecretRecipe("secret.stargazer_tea", SecretSource.Chest, "", 0, "Lies in a treasure chest."),
            new SecretRecipe("secret.everbloom_tonic", SecretSource.Story, "fall_of_pachari.3", 0, "A gardener wrote it down. Find page 3 of The Fall of Pachari."),
            new SecretRecipe("secret.ashkeepers_tongs", SecretSource.Story, "five_keepers.1", 0, "Karn made a tool for the hot work. Find page 1 of What They Wanted."),
            new SecretRecipe("secret.drowned_bell", SecretSource.Chest, "", 0, "Lies in a treasure chest."),
            new SecretRecipe("secret.wayfarers_stick", SecretSource.Level, "herbalism", 30, "Good pickers walk far. Reach Herbalism level 30."),
            new SecretRecipe("secret.hollow_hart_flute", SecretSource.Story, "five_keepers.3", 0, "A hunter played for a white stag. Find page 3 of What They Wanted."),
            new SecretRecipe("secret.old_road_boots", SecretSource.Chest, "", 0, "Lies in a treasure chest."),
            new SecretRecipe("secret.ash_drake_gloves", SecretSource.Level, "mining", 50, "Deep rock is hot. Reach Mining level 50."),
            new SecretRecipe("secret.lantern_shawl", SecretSource.Chest, "", 0, "Lies in a treasure chest."),
            new SecretRecipe("secret.eclipse_coat", SecretSource.Level, "alchemy", 70, "Some brews need the dark. Reach Alchemy level 70."),
        };
        /// <summary>The recipe that comes with this level goal, or null.</summary>
        internal static SecretRecipe OfGoal(string skillId, int level) => All.FirstOrDefault(r => r.Source == SecretSource.Level && r.Target == skillId && r.Level == level);
        public static SecretRecipe Find(string id) => All.FirstOrDefault(r => r.Id == id);
        /// <summary>How often a chest holds one, while there are any left that lie in chests.</summary>
        public const int ChestPercent = 40;

        private readonly GameSession session;
        private readonly SkillDatabase database;

        /// <summary>A recipe was learned.</summary>
        public event Action<SkillAction> Learned;

        public SecretRecipes(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        public bool Knows(string id) => session.Skills.KnowsRecipe(id);
        public int KnownCount => All.Count(r => Knows(r.Id));
        public IEnumerable<SkillAction> KnownOf(SkillDefinition skill) => skill == null ? Enumerable.Empty<SkillAction>() : skill.SecretActions.Where(a => a != null && Knows(a.Id));

        /// <summary>Teaches a secret recipe by its id ("secret.eclipse_coat"). False when it is known already or there is none.</summary>
        public bool Learn(string id)
        {
            if (Find(id) == null || database?.FindAction(id) is not { } action || !session.Skills.LearnRecipe(id)) return false;
            Learned?.Invoke(action);
            return true;
        }

        /// <summary>True for an item that only a recipe makes which the player has not found, and that they never had.</summary>
        public bool IsHidden(ItemDefinition item) =>
            item != null && MakerOf(database, item) is { } action && !Knows(action.Id) && !session.Statistics.HasFound(item.Id) && session.Inventory.Count(item.Id) == 0;

        public static SkillAction MakerOf(SkillDatabase database, ItemDefinition item) =>
            item != null && database?.FindSourceAction(item.Id) is { IsSecret: true } action ? action : null;

        private bool IsEarned(SecretRecipe recipe) => recipe.Source switch
        {
            SecretSource.Story => session.Stories.Has(Stories.FindPage(recipe.Target)),
            SecretSource.Level => session.LevelGoals.IsReached(recipe.Target, recipe.Level),
            _ => false,
        };

        /// <summary>Called about once a second: the recipes that came with a page or a level.</summary>
        public void Check()
        {
            foreach (var recipe in All) if (!Knows(recipe.Id) && IsEarned(recipe)) Learn(recipe.Id);
        }

        internal SkillAction FromTreasure(Random dice)
        {
            var left = All.Where(r => r.Source == SecretSource.Chest && !Knows(r.Id)).ToList();
            if (left.Count == 0 || dice.Next(100) >= ChestPercent) return null;
            string id = left[dice.Next(left.Count)].Id;
            return Learn(id) ? database.FindAction(id) : null;
        }

        public void Save(SaveData data) => data.secretRecipes = All.Where(r => Knows(r.Id)).Select(r => r.Id).ToList();

        public void Restore(SaveData data)
        {
            foreach (string id in data?.secretRecipes ?? new List<string>()) if (Find(id) != null) session.Skills.LearnRecipe(id);
        }

        /// <summary>What an older profile has earned already, without a message for each; returns how many.</summary>
        internal int CatchUp() => All.Count(r => !Knows(r.Id) && IsEarned(r) && session.Skills.LearnRecipe(r.Id));
    }
}
