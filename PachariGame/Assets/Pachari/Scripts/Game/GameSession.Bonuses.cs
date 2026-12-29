using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What makes the work quicker or worth more XP: mastery, relic, meals, and where each part comes from.</summary>
    public partial class GameSession
    {
        public bool ConsumeFood(string itemId, SkillDatabase database)
        {
            var food = database != null ? database.FindItem(itemId) : null;
            if (food == null || !food.HasSkillBuff || Inventory.Count(itemId) <= 0 || Inventory.IsLocked(itemId) || !Inventory.TryRemove(itemId, 1)) return false; // a locked meal is never eaten without asking
            FoodBuffSkillId = food.SkillBuffSkillId;
            FoodBuffXpPercent = food.SkillBuffXpPercent;
            FoodBuffActionSpeedPercent = food.SkillBuffActionSpeedPercent;
            FoodBuffRemainingSeconds = food.SkillBuffDurationSeconds * (100 + TownBonuses.MealLengthPercent(Town) + Tools.SharedSum(UpgradeKind.MealLength) + MealGearPercent(FoodBuffSkillId)) / 100f;
            mealAtSave = null;
            FoodBuffChanged?.Invoke();
            return true;
        }

        // The meal as it was when the save was written: the first part of the time away is counted with it, however long ago it is over.
        private MealLeft? mealAtSave;

        private readonly struct MealLeft
        {
            public readonly string Skill;
            public readonly int Xp, Speed;
            public readonly float Seconds;
            public MealLeft(string skill, int xp, int speed, float seconds) { Skill = skill; Xp = xp; Speed = speed; Seconds = seconds; }
        }

        private MealLeft MealNow => new(FoodBuffSkillId, FoodBuffXpPercent, FoodBuffActionSpeedPercent, FoodBuffRemainingSeconds);

        private void SetMeal(MealLeft meal, double seconds)
        {
            bool works = seconds > 0 && !string.IsNullOrEmpty(meal.Skill);
            FoodBuffRemainingSeconds = works ? (float)seconds : 0;
            FoodBuffSkillId = works ? meal.Skill : "";
            (FoodBuffXpPercent, FoodBuffActionSpeedPercent) = works ? (meal.Xp, meal.Speed) : (0, 0);
        }

        public void TickFoodBuff(float deltaSeconds)
        {
            mealAtSave = null;
            if (FoodBuffRemainingSeconds <= 0 || deltaSeconds <= 0) return;
            SetMeal(MealNow, FoodBuffRemainingSeconds - deltaSeconds);
            if (FoodBuffRemainingSeconds <= 0) FoodBuffChanged?.Invoke();
        }

        /// <summary>"+6% Smithing XP · 3% faster". A snack from the Smoker makes nothing faster, so it does not speak of it.</summary>
        internal static string MealBonusText(string skillName, int xpPercent, int speedPercent) =>
            $"+{xpPercent}% {skillName} XP" + (speedPercent > 0 ? $" · {speedPercent}% faster" : "");

        /// <summary>"9 min" for a meal of 8 minutes 45 seconds. Every page that says how long a meal lasts asks here, so that no two of them say something else. A brew says it in <see cref="Brew.Line"/>.</summary>
        internal static string MealMinutesText(ItemDefinition meal) => $"{Math.Round(meal.SkillBuffDurationSeconds / 60.0, MidpointRounding.AwayFromZero):0} min";

        internal const string NoMeal = "No meal bonus right now";

        public string FoodBuffSummary(SkillDatabase database)
        {
            if (FoodBuffRemainingSeconds <= 0 || string.IsNullOrEmpty(FoodBuffSkillId)) return NoMeal;
            string skillName = database?.Get(FoodBuffSkillId)?.DisplayName ?? FoodBuffSkillId;
            var remaining = TimeSpan.FromSeconds(Math.Ceiling(FoodBuffRemainingSeconds));
            return $"Active meal: {MealBonusText(skillName, FoodBuffXpPercent, FoodBuffActionSpeedPercent)} · {remaining.Minutes:D2}:{remaining.Seconds:D2} left";
        }

        /// <summary>
        /// The level campmates learn at from the player: their level in the skill they are training. 0 for
        /// combat and farming, and until the running action has finished once, so one that is always
        /// started over teaches nobody.
        /// </summary>
        public int TeachingLevel =>
            actionPaidOff && CampTraining.IsShared(Runner.Current?.Skill?.Id) ? Skills.GetLevel(Runner.Current.Skill.Id) : 0;

        private int FoodXpBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffXpPercent : 0;

        /// <summary>What a harvest pays more in XP now, all together, as <see cref="PassiveFarming"/> pays it.</summary>
        public int FarmingXpPercent => Math.Clamp(Equipment.SkillXpBonusPercent("farming", skillDatabase) + FarmingXpBonusPercent, 0, 100);
        /// <summary>What a harvest pays more in XP now, besides the gear: with the meal.</summary>
        public int FarmingXpBonusPercent => ExtraXpBonusPercent("farming") + FoodXpBonusPercent("farming");

        private int FoodActionSpeedBonusPercent(string skillId) =>
            FoodBuffRemainingSeconds > 0 && FoodBuffSkillId == skillId ? FoodBuffActionSpeedPercent : 0;

        public bool HasSkillMastery(string milestoneId) =>
            !string.IsNullOrEmpty(milestoneId) && earnedSkillMasteryIds.Contains(milestoneId);

        private void AddMasteryBonus(SkillMasteryMilestone milestone)
        {
            skillMasteryBonuses.TryGetValue(milestone.SkillId, out var current);
            skillMasteryBonuses[milestone.SkillId] = (current.xp + milestone.XpBonusPercent,
                current.speed + milestone.SpeedBonusPercent, current.yield + milestone.YieldBonusPercent);
        }

        // Asked for with every bit of XP, so kept until a level changes.
        private int relicBonus, relicBonusVersion = -1;
        private int RelicBonus
        {
            get
            {
                if (relicBonusVersion == Skills.LevelsVersion) return relicBonus;
                relicBonusVersion = Skills.LevelsVersion;
                return relicBonus = PachariRelic.Bonus(Skills, skillDatabase);
            }
        }

        public int ExtraXpBonusPercent(string skillId) =>
            SkillEvents.XpBonusFor(skillId) + Goals.XpBonusFor(skillId) + Camp.XpBonusFor(skillId) + TownBonuses.SkillXpPercent(Town, skillId) + Raids.XpBonusFor(skillId)
            + MasteryPercent(skillId, GearPerk.Xp)
            + Tools.XpBonusFor(skillId) + RelicBonus + Companions.XpBonusFor(skillId);

        public int ExtraActionSpeedBonusPercent(string skillId) =>
            SkillEvents.SpeedBonusFor(skillId) + Camp.SpeedBonusFor(skillId) + Brews.SpeedFor(skillId) + MasterySpeedBonusPercent(skillId)
            + (skillId == "woodcutting" && Skills.GetLevel(skillId) >= 72 ? 3 : 0);

        private int MasterySpeedBonusPercent(string skillId) =>
            MasteryPercent(skillId, GearPerk.Speed) + Tools.SpeedBonusFor(skillId)
            + Companions.SpeedBonusFor(skillId);

        /// <summary>Where this skill's XP boost comes from, with each part's percent, for tooltips.</summary>
        public List<(string source, int percent)> XpBonusSources(string skillId)
        {
            var sources = new List<(string, int)>();
            void Add(string name, int percent) { if (percent > 0) sources.Add((name, percent)); }
            Add("Mastery", MasteryPercent(skillId, GearPerk.Xp));
            Add("Pachari", RelicBonus);
            Add("Tool upgrades", Tools.XpBonusFor(skillId));
            Add("Companion", Companions.XpBonusFor(skillId));
            Add("Gear", Equipment.SkillXpBonusPercent(skillId, skillDatabase));
            Add("Meal", FoodXpBonusPercent(skillId));
            Add("Skill surge", SkillEvents.XpBonusFor(skillId));
            Add("Camp task", Goals.XpBonusFor(skillId));
            Add("Working with friends", Camp.XpBonusFor(skillId));
            Add(TownBonuses.SharedHelps(Town, skillId) ? "Town (with the host's)" : "Town", TownBonuses.SkillXpPercent(Town, skillId));
            Add("Raid trophies", Raids.XpBonusFor(skillId));
            return sources;
        }

        /// <summary>Why actions in this skill are faster than normal, in plain words: "Mastery", "gear", "campmate"...</summary>
        public List<string> SpeedBonusSources(string skillId)
        {
            var sources = new List<string>();
            if (MasteryPercent(skillId, GearPerk.Speed) > 0) sources.Add("Mastery");
            if (Tools.SpeedBonusFor(skillId) > 0) sources.Add("tool upgrades");
            if (Companions.SpeedBonusFor(skillId) > 0) sources.Add("companion");
            if (Equipment.ActionSpeedBonusPercent(skillId, skillDatabase) > 0) sources.Add("gear");
            if (FoodActionSpeedBonusPercent(skillId) > 0) sources.Add("meal");
            if (Brews.SpeedFor(skillId) > 0) sources.Add("brew");
            if (SkillEvents.SpeedBonusFor(skillId) > 0) sources.Add("surge");
            if (Camp.SpeedBonusFor(skillId) > 0) sources.Add("campmate");
            return sources;
        }

        public int ExtraYieldBonusPercent(string skillId) =>
            MasteryPercent(skillId, GearPerk.Yield) + Tools.YieldBonusFor(skillId)
            + TownBonuses.YieldPercent(Town, skillId);
    }
}
