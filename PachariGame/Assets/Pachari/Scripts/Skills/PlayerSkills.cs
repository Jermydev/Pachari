using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>One player's XP in every skill. Plain C# so it can be saved and later checked on the server.</summary>
    [Serializable]
    public class PlayerSkills
    {
        private readonly Dictionary<string, long> xpBySkill = new();

        /// <summary>Raised after XP changes: (skillId, oldLevel, newLevel).</summary>
        public event Action<string, int, int> XpChanged;

        // Secret recipes the player has found (see SecretRecipes).
        private readonly HashSet<string> knownRecipes = new(StringComparer.Ordinal);
        public bool KnowsRecipe(string actionId) => actionId != null && knownRecipes.Contains(actionId);
        internal bool LearnRecipe(string actionId) => !string.IsNullOrEmpty(actionId) && knownRecipes.Add(actionId);

        internal void ForgetRecipe(string actionId) => knownRecipes.Remove(actionId);

        // Recipes the player could make before their level went up (see CraftLevels). They stay open for good.
        private readonly HashSet<string> keptRecipes = new(StringComparer.Ordinal);
        public bool KeepsRecipe(string actionId) => actionId != null && keptRecipes.Contains(actionId);
        internal IEnumerable<string> KeptRecipes => keptRecipes.Where(id => id != WatersKnown && id != RunecarvingKnown);
        internal IEnumerable<string> KeptForTheSave => KeptRecipes.Append(WatersKnown).Append(RunecarvingKnown);
        internal void KeepRecipe(string actionId) { if (!string.IsNullOrEmpty(actionId)) keptRecipes.Add(actionId); }

        // In the same list: gear the player wore before its level went up, and may put on again for good. "wear:" stands before its id.
        private const string Wear = "wear:";
        public bool MayGoOnWearing(string itemId) => keptRecipes.Count > 0 && itemId != null && keptRecipes.Contains(Wear + itemId);
        internal void KeepWearing(string itemId) => KeepRecipe(Wear + itemId);

        /// <summary>For a save from before the levels changed: what was open at its levels stays open.</summary>
        internal void KeepOpenRecipes()
        {
            foreach (var recipe in CraftLevels.All)
                if (CraftLevels.WasOpen(recipe.Key, GetLevel(recipe.Key.Substring(0, recipe.Key.IndexOf('.'))))) keptRecipes.Add(recipe.Key);
        }

        // In the same list: this save knows that the second water of a rod opens later now (WaterLevels). So a save needs no new field for it.
        private const string WatersKnown = "known:waters";
        /// <summary>For a save from before that: a water that was open stays open, and so does the bait made of its fish.</summary>
        internal void KeepOpenWaters()
        {
            if (keptRecipes.Add(WatersKnown)) keptRecipes.UnionWith(WaterLevels.WereOpenAt(GetLevel("fishing")).Concat(WaterLevels.ChumWasOpenAt(GetLevel("cooking"))));
        }

        // In the same list: this save knows Runecarving, which makes the staffs and wands since December 30, 2026.
        private const string RunecarvingKnown = "known:runecarving";
        /// <summary>For a save from before that: every staff and wand that Woodworking had opened stays open. What they pay then, SkillAction.XpFor says.</summary>
        /// <returns>True for such a save.</returns>
        internal bool KeepOpenStaffs(SkillDefinition runecarving)
        {
            if (runecarving == null || !keptRecipes.Add(RunecarvingKnown)) return false;
            int before = GetLevel("woodworking"), now = GetLevel(runecarving.Id);
            foreach (var recipe in runecarving.Actions)
                if (recipe != null && recipe.Id.StartsWith("woodworking.", StringComparison.Ordinal) && recipe.RequiredLevel <= before && recipe.RequiredLevel > now) keptRecipes.Add(recipe.Id);
            return true;
        }

        /// <summary>Goes up whenever a level changes, for sums over the levels that are kept elsewhere.</summary>
        internal int LevelsVersion { get; private set; }

        public long GetXp(string skillId) =>
            xpBySkill.TryGetValue(skillId, out var xp) ? xp : 0;

        public int GetLevel(string skillId) => XpTable.LevelForXp(GetXp(skillId));

        /// <summary>XP that was earned, also the part that is lost at the highest level.</summary>
        internal event Action<string, long> XpOffered;

        /// <summary>Adds XP, capped at the max-level XP. Negative amounts are ignored.</summary>
        public void AddXp(string skillId, long amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(skillId)) return;
            XpOffered?.Invoke(skillId, amount);
            long oldXp = GetXp(skillId);
            long newXp = Math.Min(XpTable.MaxXp, oldXp + amount);
            if (newXp == oldXp) return;

            int oldLevel = XpTable.LevelForXp(oldXp);
            int newLevel = XpTable.LevelForXp(newXp);
            xpBySkill[skillId] = newXp;
            if (newLevel != oldLevel) LevelsVersion++;
            XpChanged?.Invoke(skillId, oldLevel, newLevel);
        }

        /// <summary>Every skill with XP, for saving.</summary>
        public IEnumerable<KeyValuePair<string, long>> All => xpBySkill;

        /// <summary>Sets XP directly, as when loading a save. Clamped to 0..max.</summary>
        public void SetXp(string skillId, long xp)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            long oldXp = GetXp(skillId);
            long newXp = Math.Clamp(xp, 0, XpTable.MaxXp);
            if (newXp == 0) xpBySkill.Remove(skillId);
            else xpBySkill[skillId] = newXp;
            LevelsVersion++;
            if (newXp != oldXp)
                XpChanged?.Invoke(skillId, XpTable.LevelForXp(oldXp), XpTable.LevelForXp(newXp));
        }

        /// <summary>Sum of every skill's level, counting untrained skills as level 1.</summary>
        public int TotalLevel(IEnumerable<SkillDefinition> skills)
        {
            int total = 0;
            foreach (var skill in skills)
                if (skill != null)
                    total += GetLevel(skill.Id);
            return total;
        }
    }
}
