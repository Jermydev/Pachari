using System;

namespace Pachari.Audio
{
    /// <summary>The small sounds that mark moments in the game.</summary>
    public enum Cue
    {
        RareDrop, QuestDone, Coins, Hit, Block, Fall, Harvest, Error,
        // The player's own clicks (MainScreenController.Feel). Selling uses Coins.
        Hover, Tab, Open, Close, SwitchOn, SwitchOff, Equip, Unequip, Eat, Plant, Buy, Donate, Claim, Pin, Chat, TradeDone,
        // A legendary piece of gear was found.
        Legendary,
        // Fights: a special attack goes off, a boss move lands, a golden enemy shows up.
        Special, BossMove, Golden,
        // Between friends, and an amount of work that is done: news of a friend, a gift, somebody wants to trade, "stop after" is reached.
        Friend, Gift, TradeAsked, Goal,
        // The journal: a piece of a map or a page of a story turns up, and a spade goes into the ground.
        Page, Dig,
    }

    /// <summary>The names of these sounds and which of them must always be heard. Every one is a few recorded takes in Resources/Sfx (Art/Sfx/build_sounds.py).</summary>
    public static class Cues
    {
        private static readonly string[] Keys = Array.ConvertAll((Cue[])Enum.GetValues(typeof(Cue)), cue => "cue_" + cue.ToString().ToLowerInvariant());

        public static string KeyOf(Cue cue) => Keys[(int)cue];

        /// <summary>Rare moments that must always be heard, even right after a hit or a block.</summary>
        public static bool IsImportant(Cue cue) => cue == Cue.Fall || cue == Cue.QuestDone || cue == Cue.RareDrop || cue == Cue.TradeDone || cue == Cue.Legendary
            || cue == Cue.Friend || cue == Cue.Gift || cue == Cue.TradeAsked || cue == Cue.Goal || cue == Cue.Page;
    }

    /// <summary>Stops sounds from repeating too fast: at most about eight a second.</summary>
    public sealed class CueLimiter
    {
        public const float MinimumGap = 0.125f;
        private float last = float.NegativeInfinity;

        /// <summary>True if a sound may play at this time (seconds). The time is remembered when it plays. Important sounds always may.</summary>
        public bool TryPlay(float now, bool important = false)
        {
            // Important sounds are rare, so they skip the limit; they still count for the sounds that follow.
            if (!important && now - last < MinimumGap) return false;
            last = now;
            return true;
        }
    }
}
