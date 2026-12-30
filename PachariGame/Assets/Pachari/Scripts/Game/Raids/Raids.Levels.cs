using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The class a player in the camp would bring to a raid or a dungeon, and its level.</summary>
    [Serializable] public sealed class RaidLevelLine { public string player, style; public int level; }

    /// <summary>
    /// A raid or a dungeon together needs its level from everybody in the camp, by the class each of them would bring: the lowest decides what the whole
    /// group can choose. Each game tells the host its class and level (with <see cref="DungeonReadyMessage"/>), and the host's board tells everyone.
    /// </summary>
    public sealed partial class Raids
    {
        private readonly Dictionary<ulong, RaidLevelLine> levels = new(); // the host's book

        /// <summary>The level of the class this player would bring.</summary>
        public int StyleLevel => session.Combat.StyleLevel(Style);

        /// <summary>
        /// Who is too low for this raid or dungeon, for the whole camp: the player or else the lowest of the others. Empty when nobody is. The giant has
        /// its own rule, because everybody can hurt it.
        /// </summary>
        public string WhyTooHigh(RaidBoss boss)
        {
            if (boss == null || boss.IsGiant) return "";
            int needed = boss.MinimumLevel;
            if (StyleLevel < needed) return $"Level {needed} needed. You are level {StyleLevel} as a {CombatManager.StyleName(Style)}.";
            RaidLevelLine lowest = null;
            foreach (var line in Board.levels)
                if (line.level < (lowest?.level ?? needed) && IdOf(line) is { } id && id != localId && members.ContainsKey(id)) lowest = line;
            return lowest == null ? "" : $"Level {needed} needed. {NameOf(IdOf(lowest).Value)} is level {lowest.level} as a {CombatManager.StyleName(lowest.style)}.";
        }

        private static ulong? IdOf(RaidLevelLine line) => ulong.TryParse(line.player, out ulong id) ? id : null;

        /// <summary>Why a group can't start: somebody is too low, or has not said yet how high they are.</summary>
        private string WhyNotTogether(RaidBoss boss)
        {
            if (WhyTooHigh(boss) is { Length: > 0 } why) return why;
            foreach (ulong id in members.Keys) if (!Board.levels.Exists(l => l.player == id.ToString())) return $"Waiting for {NameOf(id)}'s game.";
            return "";
        }

        // As the host. True when it is news.
        private bool HearLevel(ulong from, string styleId, int level)
        {
            styleId = Array.IndexOf(RaidFighter.Styles, styleId) >= 0 ? styleId : "melee";
            level = Math.Clamp(level, 0, XpTable.MaxLevel);
            if (level == 0 || levels.TryGetValue(from, out var known) && known.style == styleId && known.level == level) return false;
            levels[from] = new RaidLevelLine { player = from.ToString(), style = styleId, level = level };
            return true;
        }

        /// <summary>The host knows the class and the level of now.</summary>
        private bool IsMyLevelKnown => Board.levels.Exists(l => l.player == LocalKey && l.style == Style && l.level == StyleLevel);

        private void ForgetAbsentLevels()
        {
            foreach (ulong id in levels.Keys.Where(id => !IsHost || !members.ContainsKey(id)).ToList()) levels.Remove(id);
        }
    }
}
