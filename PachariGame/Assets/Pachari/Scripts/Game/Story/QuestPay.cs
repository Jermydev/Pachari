using System;

namespace Pachari.Game
{
    /// <summary>
    /// What a story quest pays, told in hours at its level. Work pays gold like an hour of gathering the best thing of that level, and
    /// XP like an hour of it, both without any bonus (1,200 gathered an hour). Fights pay what an hour of fighting brings with crafted
    /// gear of that level, the average of the three styles, as measured when fighting to 99 was set to 30 days.
    /// </summary>
    public static class QuestPay
    {
        private const int AnHour = 1200;
        // The plain price and XP of what is gathered at these levels.
        private static readonly int[] WorkLevels = { 1, 10, 20, 35, 42, 50, 57, 65, 72, 80, 90, 95 };
        private static readonly double[] Prices = { 1, 3, 6, 12, 16, 21, 27, 35, 46, 60, 80, 92 };
        private static readonly double[] WorkXp = { 4, 8, 10, 14, 30, 66, 142, 285, 698, 1850, 5083, 8425 };
        // Measured, in thousands an hour.
        private static readonly int[] FightLevels = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 98 };
        private static readonly double[] FightsGold = { 3, 12, 15, 20, 31, 42, 57, 78, 117, 135, 194 };
        private static readonly double[] FightsXp = { 10, 33, 50, 70, 90, 116, 215, 426, 1340, 6300, 11100 };

        public static int Gold(int level, double hours) => Rounded(hours * AnHour * At(WorkLevels, Prices, level));
        public static int Xp(int level, double hours) => Rounded(hours * AnHour * At(WorkLevels, WorkXp, level));
        public static int FightGold(int level, double hours) => Rounded(hours * 1000 * At(FightLevels, FightsGold, level));
        public static int FightXp(int level, double hours) => Rounded(hours * 1000 * At(FightLevels, FightsXp, level));

        // Between two levels it grows by the same share with every level.
        private static double At(int[] levels, double[] values, int level)
        {
            if (level <= levels[0]) return values[0];
            for (int i = 1; i < levels.Length; i++)
                if (level <= levels[i])
                    return values[i - 1] * Math.Pow(values[i] / values[i - 1], (level - levels[i - 1]) / (double)(levels[i] - levels[i - 1]));
            return values[^1];
        }

        // Two figures that count and zeros after them: easy to read.
        private static int Rounded(double value)
        {
            if (value < 10) return (int)Math.Ceiling(value);
            double step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
            return (int)(Math.Round(value / step) * step);
        }
    }
}
