using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>How safe a fight is, in one word for the list of enemies.</summary>
    public enum FightSafety { Calm, Careful, Dangerous }

    /// <summary>
    /// The one word and the one line for an enemy that is not fought yet. They come from the same estimate as the line in the fight itself
    /// (<see cref="SurvivalText"/>), so the list never promises more than the fight keeps. Under it stands how long the potions and the arrows last (<see cref="SuppliesFor(CombatEnemyDefinition, DungeonDefinition, string, int?)"/>).
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>
        /// Calm: a night here is no problem. Careful: a while, but not a night. Dangerous: hardly an hour, a blow that takes all the health, or armour that is too old.
        /// Null while it is not known: works on it for so many milliseconds, and the caller asks again with the next picture.
        /// </summary>
        public (FightSafety word, string text, List<Supply> supplies)? OutlookSoon(CombatEnemyDefinition enemy, string styleId, double milliseconds) => WithNext(() => OutlookNow(enemy, styleId, milliseconds));
        private (FightSafety word, string text, List<Supply> supplies)? OutlookNow(CombatEnemyDefinition enemy, string styleId, double milliseconds)
        {
            if (enemy == null) return null;
            string style = ValidStyle(styleId);
            if (CanBeCrushed(enemy, style)) return (FightSafety.Dangerous, "One blow can take all your health here: your armor is far too weak.", new List<Supply>());
            Hurry(milliseconds);
            try
            {
                var outlook = OutlookOf(enemy, style);
                return isMissing ? null : outlook;
            }
            finally { hurry = null; }
        }

        private (FightSafety word, string text, List<Supply> supplies) OutlookOf(CombatEnemyDefinition enemy, string style)
        {
            bool makeshift = IsMakeshift(style); // then the first thing that is missing are arrows or runes
            if (!makeshift && IsLostByOldArmour(enemy, style)) return (FightSafety.Dangerous, OldArmourText, new List<Supply>());
            double seconds = InArea(enemy, style, () => SecondsWithAllThere(PlayerMaximumHealth));
            var word = seconds >= NightHeld ? FightSafety.Calm : seconds >= AWhile ? FightSafety.Careful : FightSafety.Dangerous;
            // What is wrong comes first, and then how long everything lasts.
            var supplies = SuppliesFor(enemy, null, style);
            string wrong = WhatIsWrong(seconds, TooStrongText, GuardAdvice(style, enemy));
            if (makeshift) return (word, $"{MakeshiftText(style)} {wrong}".TrimEnd(), supplies);
            if (NextPotion is { } potion && !IsStrongEnough(potion, enemy, style))
                return (word == FightSafety.Calm ? FightSafety.Careful : word, TooWeakWith(potion, p => IsStrongEnough(p, enemy, style), IsArmourTooOld(enemy, style), false), supplies);
            if (seconds >= NotLong && IsTooHurtFor(enemy, style)) return (FightSafety.Dangerous, HurtText, supplies);
            return (word, wrong, supplies);
        }

        /// <summary>What an archer without arrows is told first.</summary>
        public string MakeshiftText(string style) => InWords($"You have no {AmmoWord(style)}, so you do half the damage.", style);
        private const string ThenHalf = "After that you do half the damage.";

        /// <summary>For a fight that is lost within a few minutes.</summary>
        public const string TooStrongText = "This enemy is too strong for you right now.", TooStrongDungeonText = "This dungeon is too strong for you right now.";

        // What is wrong and what helps, never how long the player stands: how long potions and arrows last is the one time that is told (SuppliesFor).
        private static string WhatIsWrong(double seconds, string tooStrong, string guard, bool oldArmour = false) =>
            seconds >= AWhile ? "" : string.Join(" ", new[] { oldArmour ? OldArmourText : seconds < NotLong ? tooStrong : "", guard }.Where(s => s.Length > 0));
    }
}
