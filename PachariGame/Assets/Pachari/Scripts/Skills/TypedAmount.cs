using System;
using System.Globalization;

namespace Pachari.Skills
{
    /// <summary>Reads a number the way people type it: "250", "1,000", "2.5k", "3 m".</summary>
    public static class TypedAmount
    {
        /// <summary>The whole number typed, or 0 when there is none in it.</summary>
        public static long Read(string text)
        {
            text = (text ?? "").Trim().ToLowerInvariant().Replace(" ", "");
            long times = text.EndsWith("k") ? 1_000 : text.EndsWith("m") ? 1_000_000 : 1;
            if (times > 1) text = text.Substring(0, text.Length - 1);
            // "1,000" is a thousand, "2,5k" is two and a half thousand.
            if (times > 1 && text.IndexOf(',') is var at && at >= 0 && at == text.LastIndexOf(',') && text.Length - at != 4) text = text.Replace(',', '.');
            text = text.Replace(",", "");
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number) || number <= 0) return 0;
            return number * times >= WorkGoals.MostAmount ? WorkGoals.MostAmount : (long)(number * times);
        }
    }
}
