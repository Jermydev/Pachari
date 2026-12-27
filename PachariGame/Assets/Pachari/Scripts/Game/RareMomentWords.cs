using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>How a cleared dungeon is told: not at all (the bar counts the runs, the chest pops up), large for a moment, as a card with the way in again, or as a small note.</summary>
    public enum ClearTelling { Quiet, Moment, Card, Note }

    /// <summary>Which finds are shown large for a moment, and what the screen says about them.</summary>
    public static class RareMomentWords
    {
        /// <summary>The line above a geode, a hollow log or a trophy fish. Null for everything else: that is told like any other item.</summary>
        public static string AboveWorkFind(ItemDefinition item) =>
            item == null ? null : item.Rarity == "Trophy" ? "A trophy catch" : GearFinds.WorkFindOf(item.Id) != null ? "Lucky find" : null;

        /// <summary>The running work can turn this up. False for something bought, traded or taken out of a chest.</summary>
        public static bool IsFromWork(ActionRunner runner, string itemId)
        {
            var action = runner?.Current;
            if (action == null) return false;
            return action.CatchesFromTool && runner.OutputsOf(action).Any(o => o.Id == itemId)
                || action.ChanceDrops.Any(d => d.item != null && d.item.Id == itemId);
        }

        /// <summary>The boss at the end of a dungeon.</summary>
        public static CombatEnemyDefinition LastBoss(DungeonDefinition dungeon) =>
            dungeon == null || dungeon.Waves.Count == 0 ? null : dungeon.Waves[dungeon.Waves.Count - 1].Enemy;

        /// <param name="here">The player looks at the fights. Nothing large comes over any other page.</param>
        public static ClearTelling TellClear(bool first, bool last, bool here) =>
            !first && !last ? ClearTelling.Quiet : !here ? ClearTelling.Note : last ? ClearTelling.Card : ClearTelling.Moment;

        /// <summary>A story page or a golden enemy lies large over the page only where the fights are, or for the very first one.</summary>
        public static bool IsLarge(bool first, bool here) => first || here;

        /// <summary>What a dungeon's chest is, for its tooltip and its window. Null for any other item.</summary>
        public static string DungeonChestText(DungeonDefinition dungeon) =>
            dungeon == null ? null : $"The chest from the end of {ItemCatalog.DungeonInText(dungeon.DisplayName)}. Open it in the bank.";

        /// <summary>"4 Briar Chests", "2 Coral Reliquaries".</summary>
        public static string Several(string name, long count) => count == 1 ? $"1 {name}"
            : $"{count:N0} {(name.EndsWith("y") ? name[..^1] + "ies" : name + "s")}";

        /// <summary>"12,345 gold, 88,000 Knight XP, 40,000 Defence XP and 4 Briar Chests": what dungeon runs brought. Empty for nothing.</summary>
        public static string HaulText(long gold, string style, long styleXp, long defenceXp, ItemDefinition chest, long chests)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (gold > 0) parts.Add($"{gold:N0} gold");
            if (styleXp > 0) parts.Add($"{styleXp:N0} {CombatManager.StyleName(style)} XP");
            if (defenceXp > 0) parts.Add($"{defenceXp:N0} Defense XP");
            if (chest != null && chests > 0) parts.Add(Several(chest.DisplayName, chests));
            return parts.Count < 2 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        public static string ChestLine(ItemDefinition chest, bool bankFull) =>
            chest == null ? null : bankFull ? $"{chest.DisplayName}: free a bank slot for it" : $"{chest.DisplayName}, in your bank";
    }
}
