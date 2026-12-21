using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A rare pet that can turn up while training one skill.</summary>
    public sealed class Companion
    {
        public string Id { get; }
        public string SkillId { get; }
        public string Name { get; }
        public string Kind { get; }
        public string Blurb { get; }
        public Companion(string skillId, string name, string kind, string blurb)
        { Id = "pet." + skillId; SkillId = skillId; Name = name; Kind = kind; Blurb = blurb; }
    }

    public static class CompanionCatalog
    {
        /// <summary>One for each gathering and crafting skill, one for farming, and one for each fighting style.</summary>
        public static readonly IReadOnlyList<Companion> All = new[]
        {
            new Companion("woodcutting", "Splinter", "woodpecker", "Taps along on the best trees."),
            new Companion("mining", "Pebble", "rock mole", "Digs a little ahead of the pick."),
            new Companion("fishing", "Brine", "otter", "Always knows where the fish are."),
            new Companion("herbalism", "Moss", "dew frog", "Finds the plants with the most dew on them."),
            new Companion("hunting", "Dusk", "fox kit", "Keeps very still before a hunt."),
            new Companion("smithing", "Cinder", "forge newt", "Naps in the warm ash of the forge."),
            new Companion("cooking", "Crumb", "kitchen mouse", "Tastes everything first."),
            new Companion("woodworking", "Dowel", "beaver", "Gnaws the spare offcuts."),
            new Companion("alchemy", "Fizz", "potion sprite", "Bubbles when a brew is going well."),
            new Companion("leatherworking", "Stitch", "tabby cat", "Sits on the finished work."),
            new Companion("weaving", "Thread", "spiderling", "Spins its own little loops."),
            new Companion("farming", "Furrow", "hedgehog", "Rolls through the rows at dawn."),
            new Companion("melee", "Fang", "wolf pup", "Growls at anything bigger than itself."),
            new Companion("ranged", "Quill", "hawk chick", "Spots the target before you do."),
            new Companion("magic", "Wisp", "star moth", "Follows the glow of every spell."),
        };

        // Both are asked several times in every frame, so they use a plain loop: LINQ would make garbage each time.
        public static Companion Find(string id)
        {
            for (int i = 0; id != null && i < All.Count; i++) if (All[i].Id == id) return All[i];
            return null;
        }

        public static Companion ForSkill(string skillId)
        {
            for (int i = 0; skillId != null && i < All.Count; i++) if (All[i].SkillId == skillId) return All[i];
            return null;
        }
    }

    /// <summary>
    /// Companions: while a skill is trained a small chance comes up now and then (offline too) that a rare pet joins.
    /// The chance is worked out per second of work and rises with the skill's level, so a skill trained from the
    /// start finds its pet after roughly 40 to 80 hours, and for sure after <see cref="SureHours"/>. One companion at a time is chosen: it gives its own skill
    /// <see cref="XpPercent"/>% more XP and <see cref="SpeedPercent"/>% more speed, and twice that when it is full grown (see
    /// <see cref="CompanionGrowth"/>). Collecting all of them is the long goal.
    /// </summary>
    public sealed partial class Companions
    {
        public const int XpPercent = 2;
        public const int SpeedPercent = 1;
        /// <summary>The chance of a find in an hour of work at level 1; it grows by this much again every 40 levels.</summary>
        public const double PerHourAtLevelOne = 1.0 / 150;
        public const double LevelsPerDoubling = 40;
        /// <summary>After this many hours of work in a skill its companion comes for sure. About one in twenty had none by then, and
        /// with fifteen to find that was most collectors.</summary>
        public const int SureHours = 200;
        /// <summary>Seconds of work one defeat counts for. Fights vary a lot, so a defeat stands for a steady amount.</summary>
        public const double SecondsPerDefeat = 18;
        /// <summary>Crops level slowly in the background, so a farming hour counts for more than another skill's.</summary>
        public const double FarmingWorkMultiplier = 1.6;

        private readonly PlayerSkills skills;
        private readonly Func<double> roll;
        private readonly HashSet<string> found = new(StringComparer.Ordinal);
        // The level each skill had when it was last worked, so a long run can follow the level as it rose.
        private readonly Dictionary<string, int> lastLevel = new(StringComparer.Ordinal);

        public string ActiveId { get; private set; } = "";
        public int FoundCount => found.Count;
        public IReadOnlyCollection<string> FoundIds => found;

        public event Action Changed;
        /// <summary>A pet has just joined.</summary>
        public event Action<Companion> Found;

        /// <summary>How much more often companions turn up, in percent (the Friendly Whistle in the shop); set by the session.</summary>
        public Func<int> LuckPercent { get; set; }
        /// <summary>The same from the gear worn in one skill; set by the session.</summary>
        public Func<string, int> GearLuckPercent { get; set; }
        /// <summary>The hours a skill was worked in all, from the records; set by the session.</summary>
        public Func<string, double> WorkedHours { get; set; }
        /// <summary>The same up to <see cref="SureHours"/>, for the card of one still missing.</summary>
        public int HoursToward(string skillId) => (int)Math.Min(SureHours, WorkedHours?.Invoke(skillId) ?? 0);

        public Companions(PlayerSkills skills, Func<double> roll = null)
        {
            this.skills = skills;
            var random = new System.Random();
            this.roll = roll ?? random.NextDouble;
        }

        public bool Has(string id) => id != null && found.Contains(id);
        public Companion Active => CompanionCatalog.Find(ActiveId);

        /// <summary>The chance per hour of work at a level.</summary>
        public static double ChancePerHour(double level) => PerHourAtLevelOne * (1 + (Math.Max(1, level) - 1) / LevelsPerDoubling);

        /// <summary>The chance that this many seconds of work turn up the pet.</summary>
        public static double ChanceFor(double level, double seconds) =>
            seconds <= 0 ? 0 : 1 - Math.Pow(1 - ChancePerHour(level) / 3600.0, seconds);

        /// <summary>
        /// The chance for a stretch of work during which the level rose from one value to another. A long time away
        /// is one big stretch, and counting all of it at the level it ended on made pets come too early, so the
        /// level is followed as it rises, a slice at a time.
        /// </summary>
        public static double ChanceForRun(int startLevel, int endLevel, double seconds)
        {
            if (seconds <= 0) return 0;
            int slices = (int)Math.Clamp(Math.Ceiling(seconds / 300.0), 1, 600);
            double none = 1;
            for (int i = 0; i < slices; i++)
            {
                double level = startLevel + (endLevel - startLevel) * (i + .5) / slices;
                none *= 1 - ChanceFor(level, seconds / slices);
            }
            return 1 - none;
        }

        /// <summary>Seconds of work in a skill: gathering, crafting, or crops left growing (plot-seconds shared across the plots).</summary>
        public void Work(string skillId, double seconds)
        {
            var pet = CompanionCatalog.ForSkill(skillId);
            if (pet == null || found.Contains(pet.Id) || seconds <= 0) return;
            if (skillId == "farming") seconds *= FarmingWorkMultiplier;
            seconds *= (100 + (LuckPercent?.Invoke() ?? 0) + (GearLuckPercent?.Invoke(skillId) ?? 0)) / 100.0;
            int end = skills.GetLevel(skillId);
            int start = lastLevel.TryGetValue(skillId, out int before) ? Math.Min(before, end) : end;
            lastLevel[skillId] = end;
            if (HoursToward(skillId) >= SureHours || roll() < ChanceForRun(start, end, seconds)) Add(pet);
        }

        /// <summary>One defeat while fighting in a style (melee, ranged or magic).</summary>
        public void Defeat(string style) => Work(style, SecondsPerDefeat);

        /// <summary>
        /// A defeat of an enemy of this level. Foes well below the fighter count for less (down to a twentieth), so grinding
        /// weak monsters at hundreds an hour is no shortcut; foes from 70% of the style level up count in full.
        /// </summary>
        public void Defeat(string style, int enemyLevel)
        {
            double fit = Math.Min(1.0, enemyLevel / Math.Max(1.0, skills.GetLevel(style) * FitShare));
            Work(style, SecondsPerDefeat * Math.Max(.05, fit));
        }

        /// <summary>The share of the fighter's level an enemy needs to count in full.</summary>
        public const double FitShare = .7;

        public bool TryChoose(string id)
        {
            if (!found.Contains(id ?? "") || ActiveId == id) return false;
            ActiveId = id;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sends the companion home: none is chosen.</summary>
        public void Dismiss()
        {
            if (ActiveId == "") return;
            ActiveId = "";
            Changed?.Invoke();
        }

        public int XpBonusFor(string skillId) => Active != null && Active.SkillId == skillId ? StepOf(ActiveId).Xp : 0;
        public int SpeedBonusFor(string skillId) => Active != null && Active.SkillId == skillId ? StepOf(ActiveId).Speed : 0;

        /// <summary>Gives a pet directly (a test or an event).</summary>
        public void Add(Companion pet)
        {
            if (pet == null || !found.Add(pet.Id)) return;
            if (ActiveId == "") ActiveId = pet.Id;
            Found?.Invoke(pet);
            Changed?.Invoke();
        }

        public void Save(SaveData data)
        {
            data.companionsFound = found.ToList();
            data.companionActive = ActiveId;
            SaveGrowth(data);
        }

        public void Restore(SaveData data)
        {
            found.Clear();
            growth.Clear();
            ActiveId = "";
            lastLevel.Clear();
            foreach (var pet in CompanionCatalog.All) lastLevel[pet.SkillId] = skills.GetLevel(pet.SkillId);
            if (data?.companionsFound == null) return;
            foreach (string id in data.companionsFound)
                if (CompanionCatalog.Find(id) != null) found.Add(id);
            if (found.Contains(data.companionActive ?? "")) ActiveId = data.companionActive;
            RestoreGrowth(data);
        }
    }
}
