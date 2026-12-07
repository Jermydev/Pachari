using System;

namespace Pachari.Skills
{
    /// <summary>The three families of skills. Order here is the order shown on screen.</summary>
    public enum SkillGroup
    {
        Gathering,
        Crafting,
        Combat,
    }

    /// <summary>The combat skills by id: the one list the game, the UI and the item rules share.</summary>
    public static class CombatSkills
    {
        public static readonly string[] Ids = { "melee", "ranged", "magic", "defence" };

        public static bool Contains(string skillId) => Array.IndexOf(Ids, skillId) >= 0;
    }
}
