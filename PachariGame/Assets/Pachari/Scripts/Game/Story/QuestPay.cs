using System;

namespace Pachari.Game
{
    /// <summary>
    /// What a story quest pays, told in hours of work at its level: gold like an hour of gathering the best thing of that level,
    /// and XP like an hour of it, both without any bonus (1,200 gathered an hour). Fighting follows the same curve: 30 days to 99.
    /// </summary>
    public static class QuestPay
    {
        private const int AnHour = 1200;
        // The plain price and XP of what is gathered at these levels.
        private static readonly int[] Levels = { 1, 10, 20, 35, 42, 50, 57, 65, 72, 80, 90, 95 };
        private static readonly double[] Prices = { 1, 3, 6, 12, 16, 21, 27, 35, 46, 60, 80, 92 };
        private static readonly double[] Experience = { 4, 8, 10, 14, 30, 66, 142, 285, 698, 1850, 5083, 8425 };

        public static int Gold(int level, double hours) => Rounded(hours * AnHour * At(Prices, level));
        public static int Xp(int level, double hours) => Rounded(hours * AnHour * At(Experience, level));

        private static double At(double[] values, int level)
        {
            if (level <= Levels[0]) return values[0];
            for (int i = 1; i < Levels.Length; i++)
                if (level <= Levels[i])
                    return values[i - 1] * Math.Pow(values[i] / values[i - 1], (level - Levels[i - 1]) / (double)(Levels[i] - Levels[i - 1]));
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
