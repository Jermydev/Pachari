using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>
    /// The tabs of Hunting and Herbalism: five areas with their animals, and the plants for potions apart from those for thread. Only where a
    /// card is shown hangs on it, never what it gives. A plant is for potions when an Alchemy recipe uses it, so a new recipe sorts it by itself.
    /// </summary>
    public static class GatherAreas
    {
        // The names of the two Herbalism tabs stand only here.
        public const string PotionPlants = "Herb Garden", ThreadPlants = "Weaver's Meadow";
        private static readonly string[] Hunting = { "Pasture", "Forest", "Wetlands", "Highlands", "Caldera" }, Plants = { PotionPlants, ThreadPlants };

        /// <summary>The tabs of a skill in their order, none for most.</summary>
        public static IReadOnlyList<string> Of(string skillId) => skillId switch { "hunting" => Hunting, "herbalism" => Plants, _ => Array.Empty<string>() };

        /// <summary>What a tab says about itself under the mouse, "" when its name says enough.</summary>
        public static string About(string area) => area switch
        {
            PotionPlants => "Herbs and water for potions.",
            ThreadPlants => "Plants that you turn into thread in Weaving.",
            _ => ""
        };

        /// <summary>The tab of one animal or plant, or null where the skill has none.</summary>
        public static string AreaOf(SkillDatabase database, SkillAction action) => action?.Skill?.Id switch
        {
            "hunting" => OfAnimal(Species(action)),
            "herbalism" => database.Get("alchemy")?.Actions.Any(r => r != null && r.Ingredients.Any(i => i.item != null && i.item == action.Item)) == true ? PotionPlants : ThreadPlants,
            _ => null
        };

        /// <summary>"hunting.elk" is an "elk".</summary>
        public static string Species(SkillAction action) => action.Id.Substring(action.Id.LastIndexOf('.') + 1);

        public static string OfAnimal(string species) => species switch
        {
            "chicken" or "rabbit" or "pig" or "turkey" or "cow" or "sheep" => "Pasture",
            "duck" or "goose" or "elk" or "moose" or "basilisk" or "snapping_turtle" => "Wetlands",
            "goat" or "hawk" or "eagle" or "lynx" or "direwolf" or "ibex" => "Highlands",
            "griffin" or "wyvern" or "manticore" or "phoenix" or "thunderbird" or "salamander" => "Caldera",
            _ => "Forest"
        };
    }
}
