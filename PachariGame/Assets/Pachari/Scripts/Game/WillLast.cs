using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// "Enough iron ore for 3 h 20 min": how long an action can keep running on what the bank holds,
    /// with the player's speed bonuses counted. Nothing to say when the action needs no materials.
    /// </summary>
    public static class WillLast
    {
        /// <summary>The line to show, or null when there is nothing worth saying (no materials needed, or none in the bank).</summary>
        public static string Line(ActionRunner runner, SkillAction action)
        {
            var time = Time(runner, action, out string name);
            return time == null ? null : $"Enough {name} for {Format(time.Value)}";
        }

        /// <summary>How long the action can run, and the name (lower case) of the ingredient that ends it. Null when it needs none or cannot start.</summary>
        public static TimeSpan? Time(ActionRunner runner, SkillAction action, out string ingredientName)
        {
            ingredientName = null;
            if (runner == null || action == null || action.Ingredients.Count == 0) return null;
            long times = runner.CompletionsPossible(action, out string name);
            if (times <= 0 || times == long.MaxValue || name == null) return null;
            double seconds = times * (double)runner.DurationFor(action);
            // The action running now has already done part of its first round.
            if (runner.Current == action) seconds = Math.Max(0, seconds - runner.Elapsed);
            ingredientName = name.ToLowerInvariant();
            if (ingredientName.StartsWith("any ")) ingredientName = ingredientName.Substring(4); // "Enough fine fish"
            return TimeSpan.FromSeconds(seconds);
        }

        /// <summary>"3 h 20 min", "45 min", "2 d 4 h", "30 s".</summary>
        public static string Format(TimeSpan t)
        {
            if (t.TotalDays >= 1) return t.Hours > 0 ? $"{(int)t.TotalDays} d {t.Hours} h" : $"{(int)t.TotalDays} d";
            if (t.TotalHours >= 1) return t.Minutes > 0 ? $"{(int)t.TotalHours} h {t.Minutes} min" : $"{(int)t.TotalHours} h";
            if (t.TotalMinutes >= 1) return $"{(int)t.TotalMinutes} min";
            return $"{Math.Max(1, (int)t.TotalSeconds)} s";
        }
    }
}
