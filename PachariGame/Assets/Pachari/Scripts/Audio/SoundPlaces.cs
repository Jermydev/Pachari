using System.Collections.Generic;

namespace Pachari.Audio
{
    /// <summary>The kinds of places that have a background sound of their own. The clips are Resources/Ambience/&lt;name&gt;, made by Art/Sfx/build_ambience.py.</summary>
    public enum SoundPlace { None, Forest, Mine, Water, Meadow, Forge, Kitchen, Workshop, Camp, Town, Dungeon, ClockCellar, FrostCrypt, SunTemple }

    /// <summary>Which place a skill or a fighting area sounds like.</summary>
    public static class SoundPlaces
    {
        public const string ClipFolder = "Ambience/";

        public static string ClipOf(SoundPlace place) => place == SoundPlace.None ? null : ClipFolder + place.ToString().ToLowerInvariant();

        private static readonly Dictionary<string, SoundPlace> Skills = new()
        {
            ["woodcutting"] = SoundPlace.Forest, ["mining"] = SoundPlace.Mine, ["fishing"] = SoundPlace.Water,
            ["herbalism"] = SoundPlace.Meadow, ["farming"] = SoundPlace.Meadow, ["hunting"] = SoundPlace.Meadow,
            ["smithing"] = SoundPlace.Forge, ["cooking"] = SoundPlace.Kitchen, ["alchemy"] = SoundPlace.Kitchen,
            ["woodworking"] = SoundPlace.Workshop, ["leatherworking"] = SoundPlace.Workshop, ["weaving"] = SoundPlace.Workshop,
        };

        // Fights outside sound like their land; everything built or under the ground like a dungeon.
        private static readonly Dictionary<string, SoundPlace> Areas = new()
        {
            ["goblin_forest"] = SoundPlace.Forest, ["bandit_trail"] = SoundPlace.Forest, ["spiritwood"] = SoundPlace.Forest,
            ["blight_acres"] = SoundPlace.Meadow, ["misty_marsh"] = SoundPlace.Water, ["sunken_ruins"] = SoundPlace.Water,
            ["ancient_caves"] = SoundPlace.Mine,
        };

        // Dungeons with a sound of their own (and a picture of their own, see DungeonScenes).
        private static readonly Dictionary<string, SoundPlace> Dungeons = new()
        {
            ["clockwork_cellar"] = SoundPlace.ClockCellar, ["frostbound_crypt"] = SoundPlace.FrostCrypt, ["buried_sun"] = SoundPlace.SunTemple,
        };

        /// <summary>The place of a dungeon, alone or with a party.</summary>
        public static SoundPlace OfDungeon(string dungeonId) => dungeonId != null && Dungeons.TryGetValue(dungeonId, out var place) ? place : SoundPlace.Dungeon;

        /// <summary>The place of a gathering or crafting skill; none for the fighting skills, whose place is where the fight is.</summary>
        public static SoundPlace OfSkill(string skillId) => skillId != null && Skills.TryGetValue(skillId, out var place) ? place : SoundPlace.None;

        /// <summary>The place of a fight. No area (nobody is fighting yet) sounds like the forest the roads lead through.</summary>
        public static SoundPlace OfFight(string areaId, string dungeonId) =>
            !string.IsNullOrEmpty(dungeonId) ? OfDungeon(dungeonId) : string.IsNullOrEmpty(areaId) ? SoundPlace.Forest : Areas.TryGetValue(areaId, out var place) ? place : SoundPlace.Dungeon;
    }
}
