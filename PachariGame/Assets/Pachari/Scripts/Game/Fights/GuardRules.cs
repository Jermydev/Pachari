using System;

namespace Pachari.Game
{
    /// <summary>How a fighter stands against heavy blows. Kept for each fighting style.</summary>
    public enum Stance
    {
        /// <summary>Hits at full strength and takes every blow whole. The XP goes to the weapon.</summary>
        Attack,
        /// <summary>Always behind the guard: hits a little softer and withstands heavy blows. The XP goes to Defence.</summary>
        Guard,
        /// <summary>Attacks, and raises the guard by themselves just in time for a heavy blow. Both skills share the XP.</summary>
        HeavyBlows
    }

    /// <summary>
    /// The one place for what the three stances do: the live fight, the time away, the forecasts, raids, dungeons together, the tower and every
    /// text read it here. Heavy blows are the moves of BossMoves. In Attack they are what they always were, so guarding is never a must.
    /// </summary>
    public static class GuardRules
    {
        /// <summary>From this Defence level on the guard comes up by itself for heavy blows, and from the second one on it can strike back.</summary>
        public const int HeavyBlowsFrom = 20, StrikesBackFrom = 40;
        /// <summary>A heavy blow withstood trains Defence as much as this many normal blows.</summary>
        public const int WithstoodBlows = 10;
        /// <summary>Always behind the guard the player's hits do this much less.</summary>
        public const int SofterPercent = 8;
        /// <summary>The most withstood heavy blows of a hundred that are answered, at Defence 99.</summary>
        public const int MostStruckBack = 40;

        /// <summary>The part of a heavy blow that is withstood, in percent: a third at Defence 10, most of it at 99.</summary>
        public static int WithstoodPercent(int defence) => 27 + (int)Math.Round(Math.Clamp(defence, 1, 99) * 58 / 99.0);

        /// <summary>Of a hundred heavy blows withstood, so many are answered with a hit at once.</summary>
        public static int StruckBackPercent(int defence) => defence < StrikesBackFrom ? 0 : 10 + (Math.Min(defence, 99) - StrikesBackFrom) * 30 / 59;

        /// <summary>What the weapon's skill gets of an enemy's XP, in percent. Never more than all of it.</summary>
        public static int StyleXpPercent(Stance stance) => stance == Stance.Guard ? 25 : stance == Stance.HeavyBlows ? 75 : 100;

        /// <summary>What Defence gets on top, in percent of an enemy's XP.</summary>
        public static int DefenceXpPercent(Stance stance) => stance == Stance.Guard ? 100 : stance == Stance.HeavyBlows ? 75 : 35;

        /// <summary>This much XP of a fight, shared between the weapon and Defence.</summary>
        public static (double weapon, double defence) Shared(Stance stance, double xp) => (xp * StyleXpPercent(stance) / 100, xp * DefenceXpPercent(stance) / 100);

        /// <summary>The same for somebody who stood in more than one way: each has its part, from 0 to 1.</summary>
        public static (double weapon, double defence) Shared(Func<Stance, double> partOf, double xp)
        {
            double weapon = 0, defence = 0;
            foreach (var stance in Ways)
            {
                var (toWeapon, toDefence) = Shared(stance, xp * partOf(stance));
                weapon += toWeapon;
                defence += toDefence;
            }
            return (weapon, defence);
        }
        public static readonly Stance[] Ways = { Stance.Attack, Stance.Guard, Stance.HeavyBlows };

        /// <summary>The name on the button: a knight guards, an archer dodges and a mage raises a ward.</summary>
        public static string Name(string style, Stance stance)
        {
            if (stance == Stance.Attack) return style == "magic" ? "Focus" : "Attack";
            string guard = style == "magic" ? "Ward" : style == "ranged" ? "Dodge" : "Guard";
            return stance == Stance.Guard ? guard : $"{guard} heavy blows";
        }

        /// <summary>What a stance does, in one or two short sentences.</summary>
        public static string Text(string style, Stance stance, int defence)
        {
            string skill = CombatManager.StyleName(style);
            string held = style == "ranged" ? "You dodge out of the worst of a heavy blow" : style == "magic" ? "Your ward holds back a part of every heavy blow" : "You withstand a part of every heavy blow";
            return stance switch
            {
                Stance.Guard => $"{held} ({WithstoodPercent(defence)}% of it at your Defense level). You hit {SofterPercent}% softer. Most XP goes to Defense, only a quarter to {skill}.",
                Stance.HeavyBlows => $"You attack at full strength, and just in time {(style == "ranged" ? "you dodge out of the worst of a heavy blow" : style == "magic" ? "your ward goes up against a heavy blow" : "your guard goes up against a heavy blow")} ({WithstoodPercent(defence)}% of it at your Defense level). {skill} and Defense share the XP.",
                _ => $"You hit at full strength and take every heavy blow whole. All XP goes to {skill}, and a third as much to Defense."
            };
        }

        /// <summary>What is said when a heavy blow was withstood.</summary>
        public static string Withstood(string style, string move, bool struckBack) =>
            (style == "ranged" ? $"You slipped out of {move}" : style == "magic" ? $"Your ward held against {move}" : $"You withstood {move}") + (struckBack ? " and struck back!" : ".");

        /// <summary>The same in two words over the fighter's head.</summary>
        public static string Shout(bool struckBack) => struckBack ? "Struck back!" : "Withstood!";

        public const string WouldHelp = "Its heavy blows hurt. Guarding would help.";

        /// <summary>With less Defence than this a player of an older save is not told about the stances: they have hardly met a heavy blow yet.</summary>
        public const int ToldFrom = 6;
        /// <summary>Told once to a player of a save from before the three stances.</summary>
        public const string Note = "Heavy blows can be withstood now. The Stance button on the fight page has three ways to stand: Attack trains your weapon, Guard trains Defense and your weapon only a little, "
            + "and from Defense 20 on you can guard heavy blows only and train both. Your stance is the same as before.";
    }
}
