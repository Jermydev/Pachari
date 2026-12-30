using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The one table of the shop upgrades that open a little before the level they are made for (December 29, 2026). Bank space, tools and the other lines all
    /// stood on 20, 40, 60 and 80, together with Mastery, and many levels between brought nothing. Every upgrade here moved one to four levels down to
    /// such a level, never up. What it does and what it costs stay as they were: a price still goes by the level in the catalogue
    /// (SkillUpgradeCatalog, ToolUpgrades, BankSpace, AlchemyUpgrades). An upgrade that takes goods never opens before those can be made.
    /// UpgradeLevelsTests holds the table to that.
    /// </summary>
    public static class UpgradeLevels
    {
        /// <summary>No upgrade opens more levels early than this.</summary>
        public const int MostEarlier = 4;

        private static readonly Dictionary<string, int> levels = Build();
        internal static IReadOnlyDictionary<string, int> All => levels;

        /// <summary>The level at which this upgrade can be bought.</summary>
        internal static int Of(string upgradeId, int otherwise) => levels.TryGetValue(upgradeId, out int level) ? level : otherwise;

        private static Dictionary<string, int> Build()
        {
            var all = new Dictionary<string, int>(StringComparer.Ordinal);
            void For(string skill, params (string step, int level)[] steps)
            {
                foreach (var (step, level) in steps)
                    all.Add(step.StartsWith("tools.", StringComparison.Ordinal) ? $"tools.{skill}.{step.Substring(6)}" : $"up.{skill}.{step}", level);
            }
            For("woodcutting", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("double.2", 38), ("bank.2", 39),
                ("tools.2", 48), ("third.2", 56), ("bank.3", 59), ("tools.3", 69), ("bank.4", 76), ("double.3", 78), ("double.4", 83), ("double.5", 87),
                ("tools.4", 89), ("third.3", 94));
            For("mining", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("double.2", 38), ("bank.2", 39),
                ("tools.2", 49), ("third.2", 56), ("bank.3", 59), ("tools.3", 69), ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("double.5", 87),
                ("tools.4", 89), ("third.3", 94));
            For("fishing", ("third.1", 9), ("bank.1", 17), ("speed.2", 18), ("tools.1", 29), ("bank.2", 37), ("double.2", 39), ("tools.2", 49),
                ("bank.3", 58), ("third.2", 59), ("tools.3", 67), ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("double.5", 87), ("speed.3", 91));
            For("herbalism", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("bank.2", 37), ("double.2", 39),
                ("tools.2", 49), ("bank.3", 56), ("third.2", 59), ("tools.3", 69), ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("double.5", 87),
                ("tools.4", 89), ("third.3", 94));
            For("hunting", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("bank.2", 37), ("double.2", 39),
                ("tools.2", 49), ("bank.3", 58), ("third.2", 59), ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("double.5", 87), ("third.3", 94));
            For("farming", ("double.1", 4), ("third.1", 9), ("speed.2", 19), ("tools.1", 29), ("double.2", 39), ("tools.2", 48), ("third.2", 57),
                ("tools.3", 69), ("double.3", 77), ("double.4", 83), ("tools.4", 87), ("speed.3", 89), ("third.3", 93));
            For("woodworking", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("double.2", 39), ("tools.2", 49),
                ("bank.3", 58), ("third.2", 59), ("tools.3", 69), ("bank.4", 78), ("double.3", 79), ("speed.3", 89));
            For("cooking", ("double.1", 4), ("third.1", 9), ("bank.1", 16), ("speed.2", 17), ("tools.1", 29), ("bank.2", 37), ("double.2", 39),
                ("tools.2", 49), ("third.2", 56), ("bank.3", 59), ("bank.4", 78), ("double.3", 79), ("double.4", 83), ("double.5", 87), ("speed.3", 89),
                ("third.3", 91), ("third.4", 94));
            For("alchemy", ("fire.1", 9), ("bank.1", 16), ("size.2", 19), ("fire.2", 27), ("bank.2", 36), ("size.3", 37), ("fire.3", 42), ("cauldron.3", 54),
                ("size.5", 68));
            For("leatherworking", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.1", 29), ("tools.2", 48), ("third.2", 58),
                ("bank.3", 59), ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("double.5", 87), ("speed.3", 89), ("third.3", 94));
            For("weaving", ("double.1", 4), ("third.1", 9), ("bank.1", 18), ("speed.2", 19), ("tools.2", 49), ("third.2", 58), ("bank.3", 59),
                ("double.3", 78), ("bank.4", 79), ("double.4", 83), ("speed.3", 89), ("third.3", 94));
            For("runecarving", ("double.1", 4), ("third.1", 8), ("bank.1", 16), ("speed.2", 18), ("tools.1", 28), ("tools.2", 47), ("bank.3", 56),
                ("third.2", 59), ("tools.3", 67), ("bank.4", 76), ("double.3", 79), ("double.4", 82), ("double.5", 86), ("tools.4", 87), ("third.4", 96));
            For("melee", ("loot.1", 13), ("respawn.2", 24), ("respawn.3", 54), ("loot.2", 66), ("respawn.4", 83), ("gold.3", 91));
            For("ranged", ("loot.1", 13), ("respawn.2", 24), ("respawn.3", 54), ("loot.2", 66), ("respawn.4", 83), ("loot.3", 86), ("gold.3", 91));
            For("magic", ("loot.1", 13), ("respawn.2", 24), ("respawn.3", 54), ("loot.2", 66), ("respawn.4", 83), ("gold.4", 96));
            return all;
        }
    }
}
