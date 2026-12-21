using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>What the screen says about the Gloam Peddler: that he is here, how long he stays, and when he comes again.</summary>
    public static class PeddlerWords
    {
        public const string Name = "The Gloam Peddler";
        /// <summary>One line in his window while he is away. The numbers are those of <see cref="TravelingMerchant"/>.</summary>
        public const string OnTheRoad = "He comes by about once an hour and stays for 15 minutes. If he comes while your game is closed, he waits for you.";

        /// <summary>mm:ss, for the button in the top bar and for his window.</summary>
        public static string Clock(float seconds)
        {
            int left = Mathf.CeilToInt(Mathf.Max(0, seconds));
            return $"{left / 60}:{left % 60:00}";
        }

        /// <param name="sinceBefore">The visit was already going on when the profile was opened.</param>
        public static string Arrival(TravelingMerchant peddler, bool sinceBefore) =>
            $"{Name} " + (peddler.Waited ? "waited for you" : sinceBefore ? "is still here" : "is here");

        /// <summary>How long he stays, and whether it is worth a look right now.</summary>
        public static string Stay(TravelingMerchant peddler)
        {
            int minutes = Mathf.RoundToInt(peddler.SecondsRemaining / 60f);
            string stay = minutes < 1 ? "He leaves in less than a minute." : minutes == 1 ? "He leaves in a minute." : $"He stays for {minutes} minutes.";
            string piece = peddler.BestPiece switch
            {
                GearRarity.Legendary => " He has a legendary piece with him!",
                GearRarity.Rare => " He has a rare piece with him.",
                _ => "",
            };
            return stay + piece;
        }

        /// <summary>The second line of the message in the top bar; how long he stays is on his button right beside it.</summary>
        public static string Invitation(TravelingMerchant peddler) => peddler.BestPiece switch
        {
            GearRarity.Legendary => "See his legendary piece!",
            GearRarity.Rare => "See his rare piece",
            _ => "See his wares",
        };

        /// <summary>About when he comes, in steps of ten minutes: enough to plan with, without a clock to stare at.</summary>
        public static string Coming(float seconds)
        {
            if (seconds < 300f) return "He should be here in a few minutes.";
            int tens = Mathf.Max(1, Mathf.RoundToInt(seconds / 600f)) * 10;
            return tens == 60 ? "He should be here in about an hour." : $"He should be here in about {tens} minutes.";
        }
    }

    /// <summary>Which visits the player has heard of since the game was started, so opening the profile again does not tell one twice.</summary>
    public static class PeddlerTold
    {
        private static readonly Dictionary<string, float> leftWhenTold = new();

        public static void Tell(string profile, float secondsLeft) => leftWhenTold[profile ?? ""] = secondsLeft;

        /// <summary>A visit only runs down: with more time left than when it was told, it is a new one.</summary>
        public static bool Knows(string profile, float secondsLeft) => leftWhenTold.TryGetValue(profile ?? "", out float told) && secondsLeft <= told;
    }
}
