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
        public (FightSafety word, string text)? OutlookSoon(CombatEnemyDefinition enemy, string styleId, double milliseconds)
        {
            if (enemy == null) return null;
            string style = ValidStyle(styleId);
            if (CanBeCrushed(enemy, style)) return (FightSafety.Dangerous, "One blow can take all your health here: your armor is far too weak.");
            (hurry, hurryMilliseconds, isMissing) = (System.Diagnostics.Stopwatch.StartNew(), milliseconds, false);
            try
            {
                var outlook = OutlookOf(enemy, style);
                return isMissing ? null : outlook;
            }
            finally { hurry = null; }
        }

        private (FightSafety word, string text) OutlookOf(CombatEnemyDefinition enemy, string style)
        {
            bool makeshift = IsMakeshift(style); // then the first thing that is missing are arrows or runes
            if (!makeshift && IsLostByOldArmour(enemy, style)) return (FightSafety.Dangerous, OldArmourText + BeforeFall(WinsBeforeFall(enemy, style)));
            double seconds = InArea(enemy, style, () => SecondsWithAllThere(PlayerMaximumHealth));
            var word = seconds >= NightHeld ? FightSafety.Calm : seconds >= AWhile ? FightSafety.Careful : FightSafety.Dangerous;
            // What is wrong comes first, and then how long everything lasts.
            string With(string words) => (words.Length > 0 ? words + "\n" : "") + Supply.Lines(SuppliesFor(enemy, null, style));
            if (makeshift) return (word, With($"{MakeshiftText(style)} {SurvivalWords(seconds, NextPotion != null, GuardAdvice(style, enemy))}".TrimEnd()));
            if (NextPotion is { } potion && !IsStrongEnough(potion, enemy, style))
                return (word == FightSafety.Calm ? FightSafety.Careful : word, With(TooWeakWith(potion, p => IsStrongEnough(p, enemy, style), IsArmourTooOld(enemy, style), false)));
            if (seconds >= NotLong && IsTooHurtFor(enemy, style)) return (FightSafety.Dangerous, With(HurtText));
            return (word, With(SurvivalWords(seconds, NextPotion != null, GuardAdvice(style, enemy))));
        }

        /// <summary>What an archer without arrows is told first.</summary>
        public string MakeshiftText(string style) => $"You have no {AmmoWord(style)}, so you do half the damage.";
        private const string ThenHalf = "After that you do half the damage.";

        /// <summary>" About 2 wins before you fall."; nothing when that is an hour away or more.</summary>
        internal static string BeforeFall(double? wins) => wins is not { } count ? "" : count < 1 ? " Less than 1 win before you fall."
            : $" About {(System.Math.Round(count) is var whole && whole == 1 ? "1 win" : $"{whole:N0} wins")} before you fall.";

        // With potions the time they last says it all (SuppliesFor), so there are only words for what it does not say.
        private static string SurvivalWords(double seconds, bool withPotions, string guard, bool oldArmour = false)
        {
            if (double.IsInfinity(seconds)) return "You can hold out here.";
            if (seconds >= AWhile) return withPotions ? "" : seconds >= HeldSeconds ? "You can hold out here." : seconds >= NightHeld ? "You can hold out here for a night." : "You can hold out here for a while.";
            string soon = seconds < NotLong ? "You won't last long here." : withPotions ? "" : "You won't last an hour here.";
            return string.Join(" ", new[] { oldArmour ? OldArmourText : "", soon, guard }.Where(s => s.Length > 0));
        }
    }
}
