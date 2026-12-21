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

        public static string ChestLine(ItemDefinition chest, bool bankFull) =>
            chest == null ? null : bankFull ? $"{chest.DisplayName}: free a bank slot for it" : $"{chest.DisplayName}, in your bank";
    }
}
