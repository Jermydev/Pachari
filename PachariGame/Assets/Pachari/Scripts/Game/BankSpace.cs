using System;
using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>
    /// Extra bank slots bought for gold: from the 60 everyone has up to 200, each one a little dearer than the last
    /// (500 gold for the first, about 4 million for the last).
    /// </summary>
    public static class BankSpace
    {
        public const int StartSlots = Inventory.DefaultCapacity;
        public const int MostSlots = 200;
        public const int MostExtra = MostSlots - StartSlots;
        /// <summary>From this much gold on, buying slots takes a second click: the button sits beside ones that are clicked all day.</summary>
        public const long AskAgainFrom = 100_000;
        private const double FirstPrice = 500, LastPrice = 4_000_000;

        /// <summary>The price of the slot after this many extra ones, before the Bank Clerk's discount.</summary>
        public static long PriceOfSlot(int extraOwned)
        {
            if (extraOwned < 0 || extraOwned >= MostExtra) return 0;
            double price = FirstPrice * Math.Pow(LastPrice / FirstPrice, extraOwned / (double)(MostExtra - 1));
            double step = Math.Pow(10, Math.Max(1, Math.Floor(Math.Log10(price) + 1e-9) - 2)); // three figures, easy to read
            return (long)(Math.Round(price / step) * step);
        }

        /// <summary>Whether a click on these slots only asks: a big sum that was not asked for just now on the same button.</summary>
        public static bool AsksFirst(long price, string button, string askedOn) => price >= AskAgainFrom && button != askedOn;

        /// <summary>What the next slots cost together with the discount; fewer are counted when the bank cannot grow that much.</summary>
        public static long PriceFor(int extraOwned, int slots, int discountPercent)
        {
            long total = 0;
            for (int i = 0; i < slots && extraOwned + i < MostExtra; i++)
                total += PriceOfSlot(extraOwned + i) * (100 - Math.Clamp(discountPercent, 0, 90)) / 100;
            return total;
        }
    }
}
