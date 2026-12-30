using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// Companions grow with the hours worked in their own skill since they joined. A small one gives what every companion always
    /// gave; in 50 hours it becomes young and then full grown, and gives twice as much.
    /// </summary>
    public static class CompanionGrowth
    {
        public readonly struct Step
        {
            public readonly int Hours, Stage, Xp, Speed;
            public Step(int hours, int stage, int xp, int speed) { Hours = hours; Stage = stage; Xp = xp; Speed = speed; }
        }

        public const int GrownHours = 50;
        public const int Small = 1, Young = 2, Grown = 3;

        public static readonly IReadOnlyList<Step> Steps = new[]
        {
            new Step(0, Small, Companions.XpPercent, Companions.SpeedPercent),
            new Step(15, Young, 3, 1),
            new Step(30, Young, 3, 2),
            new Step(GrownHours, Grown, Companions.XpPercent * 2, Companions.SpeedPercent * 2),
        };

        // Asked several times in every frame, so a plain loop.
        public static int StepAt(double seconds)
        {
            int at = 0;
            for (int i = 1; i < Steps.Count; i++) if (seconds >= Steps[i].Hours * 3600.0) at = i;
            return at;
        }

        public static string StageName(int stage) => stage switch { Young => "Young", Grown => "Full grown", _ => "Small" };

        // What it is called as it grows. The ones that are not listed keep their name.
        private static readonly Dictionary<string, (string young, string grown)> Kinds = new(StringComparer.Ordinal)
        {
            ["hunting"] = ("young fox", "fox"), ["melee"] = ("young wolf", "wolf"), ["ranged"] = ("young hawk", "golden hawk"),
            ["weaving"] = ("spider", "star spider"), ["smithing"] = ("forge newt", "fire salamander"), ["magic"] = ("star moth", "moon moth"),
            ["runecarving"] = ("rune snail", "great rune snail"),
        };

        public static string KindAt(Companion pet, int stage) =>
            pet == null ? "" : stage <= Small || !Kinds.TryGetValue(pet.SkillId, out var kinds) ? pet.Kind : stage == Young ? kinds.young : kinds.grown;
    }

    public sealed partial class Companions
    {
        private readonly Dictionary<string, double> growth = new(StringComparer.Ordinal);

        /// <summary>A companion reached the next step: it gives more now, and may look different.</summary>
        public event Action<Companion, CompanionGrowth.Step> Grew;

        /// <summary>Seconds of work it was there for, up to full grown.</summary>
        public double GrowthSeconds(string id) => id != null && growth.TryGetValue(id, out double seconds) ? seconds : 0;
        public CompanionGrowth.Step StepOf(string id) => CompanionGrowth.Steps[CompanionGrowth.StepAt(GrowthSeconds(id))];
        public int StageOf(string id) => StepOf(id).Stage;
        public string KindOf(Companion pet) => CompanionGrowth.KindAt(pet, StageOf(pet?.Id));

        /// <summary>The step it reaches next, or null when it is full grown.</summary>
        public CompanionGrowth.Step? NextStep(string id)
        {
            int next = CompanionGrowth.StepAt(GrowthSeconds(id)) + 1;
            return next < CompanionGrowth.Steps.Count ? CompanionGrowth.Steps[next] : null;
        }

        /// <summary>Time worked in a skill: its own companion grows by it, no other.</summary>
        public void Grow(string skillId, double seconds)
        {
            if (seconds <= 0 || HelperIn(skillId) is not { } pet) return;
            double before = GrowthSeconds(pet.Id), most = CompanionGrowth.GrownHours * 3600.0;
            if (before >= most) return;
            double now = Math.Min(most, before + seconds);
            growth[pet.Id] = now;
            int step = CompanionGrowth.StepAt(now);
            if (step == CompanionGrowth.StepAt(before)) return;
            Grew?.Invoke(pet, CompanionGrowth.Steps[step]);
            Changed?.Invoke();
        }

        private void SaveGrowth(SaveData data) =>
            data.companionGrowth = growth.Where(g => g.Value >= 1).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new ItemCountEntry { id = g.Key, count = (long)g.Value }).ToList();

        private void RestoreGrowth(SaveData data)
        {
            growth.Clear();
            foreach (var entry in data?.companionGrowth ?? new List<ItemCountEntry>())
                if (found.Contains(entry.id ?? "") && entry.count > 0) growth[entry.id] = Math.Min(entry.count, CompanionGrowth.GrownHours * 3600.0);
        }
    }
}
