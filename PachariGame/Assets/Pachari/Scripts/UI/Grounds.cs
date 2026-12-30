using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The ground of a place, and who stands on it. Each picture of an enemy has some empty edge below its feet; it is moved down by that much, so nobody hangs in
    /// the air. Those that fly stay a little above the ground. Only on a computer.
    /// </summary>
    internal static class Grounds
    {
        internal const string Folder = "Pachari/Grounds/";

        private static readonly Dictionary<string, string> places = new()
        {
            ["goblin_forest"] = "grass", ["blight_acres"] = "field", ["bandit_trail"] = "field", ["misty_marsh"] = "swamp", ["ancient_caves"] = "cave", ["ember_crater"] = "lava",
            ["sunken_ruins"] = "ruin", ["spiritwood"] = "grass", ["obsidian_citadel"] = "citadel", ["voidreach"] = "star", ["starfall_summit"] = "star",
            ["hobgoblin_camp"] = "grass", ["sunken_mine"] = "cave", ["ashen_sanctum"] = "lava", ["tidal_court"] = "ruin", ["clockwork_cellar"] = "citadel", ["spiritwood_hollow"] = "grass",
            ["frostbound_crypt"] = "snow", ["void_citadel"] = "citadel", ["buried_sun"] = "citadel", ["starfall_raid"] = "star", ["hollow_throne"] = "citadel"
        };

        /// <summary>The ground of an area or a dungeon; null for a place without one.</summary>
        internal static string Of(string place) => place != null && places.TryGetValue(place, out string ground) ? ground : null;

        // How far below the upper edge of the picture one stands on it: a little into the grass or the snow.
        private static float Line(string ground) => ground switch { "grass" or "field" => .28f, "swamp" => .2f, "snow" => .17f, _ => .14f };

        private sealed class Laid { public string Ground; public float Height; }
        private static readonly ConditionalWeakTable<VisualElement, Laid> laid = new();

        /// <summary>
        /// Lays the ground of the place under a row (or under one alone), so that one stands on it so many points from the upper or the lower edge of the element.
        /// As soon as those who stand on it have their place, it goes where their feet are: with large letters they are smaller and stand higher.
        /// </summary>
        internal static void Lay(VisualElement under, string place, float height, float line, bool fromBottom, bool forOne = false)
        {
            string ground = Of(place);
            var known = laid.GetOrCreateValue(under);
            (known.Ground, known.Height) = (ground, height);
            var picture = ground == null ? null : Resources.Load<Texture2D>(Folder + ground + (forOne ? "_short" : ""));
            if (picture == null)
            {
                under.style.backgroundImage = StyleKeyword.Null;
                under.style.backgroundSize = StyleKeyword.Null;
                under.style.backgroundPositionY = StyleKeyword.Null;
                return;
            }
            under.style.backgroundImage = picture;
            under.style.backgroundSize = new BackgroundSize(Length.Percent(100), height);
            under.style.backgroundPositionY = fromBottom
                ? new BackgroundPosition(BackgroundPositionKeyword.Bottom, line - (1f - Line(ground)) * height)
                : new BackgroundPosition(BackgroundPositionKeyword.Top, line - Line(ground) * height);
        }

        // ---- Who stands on it ----

        // The empty edge below the feet, in thousandths of the height of the picture (measured by script; GroundsTests measures it again).
        private static readonly Dictionary<string, int> belowTheFeet = new()
        {
            ["goblin_scout"] = 127, ["duskcap"] = 95, ["mind_goblin"] = 50, ["thorn_boar"] = 123, ["moss_beetle"] = 105, ["bristlecomb"] = 98, ["gloam_ox"] = 105,
            ["veil_crow"] = 90, ["pale_goose"] = 38, ["night_ram"] = 79, ["bandit_scout"] = 74, ["trail_archer"] = 72, ["iron_hound"] = 154,
            ["hobgoblin_brute"] = 62, ["scarlet_duelist"] = 45, ["marsh_wolf"] = 151, ["ember_wisp"] = 88, ["bloodwing"] = 78, ["boglurker"] = 211,
            ["mire_toad"] = 168, ["echo_bat"] = 115, ["cave_troll"] = 103, ["garnet_sting"] = 74, ["crystal_golem"] = 87, ["blind_maw"] = 124, ["cinder_ram"] = 62,
            ["ash_drake"] = 102, ["kilnback"] = 91, ["ash_elemental"] = 29, ["ash_harpy"] = 89, ["bell_crab"] = 36, ["reef_marauder"] = 30, ["veil_jelly"] = 49,
            ["tide_serpent"] = 26, ["tide_guard"] = 80, ["dusk_bloom"] = 34, ["thorn_treant"] = 58, ["briar_ranger"] = 36, ["moon_stag"] = 31, ["frost_owl"] = 78,
            ["obsidian_golem"] = 49, ["basalt_gargoyle"] = 43, ["blackguard"] = 53, ["dusk_wraith"] = 79, ["brass_bull"] = 112, ["rift_eye"] = 32,
            ["void_stalker"] = 151, ["veil_magus"] = 33, ["night_drake"] = 71, ["void_weaver"] = 180, ["dawn_griffin"] = 45, ["star_tyrant"] = 46,
            ["star_sentinel"] = 69, ["stellar_colossus"] = 62, ["ancient_dragon"] = 50, ["hobgoblin_chief"] = 87, ["geode_warden"] = 45, ["kiln_king"] = 58,
            ["drowned_crown"] = 45, ["windup_mouse"] = 7, ["tin_soldier"] = 4, ["cuckoo_sentry"] = 27, ["music_box_dancer"] = 8, ["clock_king"] = 3,
            ["white_stag"] = 44, ["antler_saint"] = 21, ["snow_shade"] = 4, ["frozen_squire"] = 3, ["icebone_archer"] = 3, ["glacier_golem"] = 4,
            ["winter_king"] = 2, ["eclipse_queen"] = 35, ["sun_scarab"] = 21, ["dune_viper"] = 4, ["linen_guardian"] = 3, ["jackal_lancer"] = 6, ["sun_queen"] = 4,
            ["astral_hydra"] = 39, ["hollow_sovereign"] = 0
        };
        private static readonly HashSet<string> flying = new() { "veil_crow", "ember_wisp", "bloodwing", "ash_harpy", "veil_jelly", "dusk_wraith", "rift_eye" };
        private const float Above = .07f;

        internal static float BelowTheFeet(string enemy) => enemy != null && belowTheFeet.TryGetValue(enemy, out int edge) ? edge / 1000f : -1f;
        internal static bool Flies(string enemy) => flying.Contains(enemy);

        private sealed class Standing { public string Enemy; }
        private static readonly ConditionalWeakTable<Image, Standing> standing = new();

        /// <summary>The feet of the enemy in this picture are at its lower edge from now on. Null: the picture is shown as it is.</summary>
        internal static void Stand(Image picture, string enemy)
        {
            if (!standing.TryGetValue(picture, out var one))
            {
                if (enemy == null) return;
                standing.Add(picture, one = new Standing());
                picture.RegisterCallback<GeometryChangedEvent>(e => Place((Image)e.currentTarget, one.Enemy));
            }
            one.Enemy = enemy;
            Place(picture, enemy);
        }

        private static void Follow(Image picture)
        {
            if (picture.resolvedStyle.position != Position.Relative || !(picture.layout.height > 1f)) return; // one behind another one does not count
            VisualElement under = picture.hierarchy.parent;
            for (int i = 0; i < 8 && under != null; i++, under = under.hierarchy.parent)
            {
                if (!laid.TryGetValue(under, out var ground)) continue;
                if (ground.Ground == null) return;
                float feet = under.WorldToLocal(picture.hierarchy.parent.LocalToWorld(new Vector2(0f, picture.layout.yMax))).y;
                under.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, Mathf.Round(feet - Line(ground.Ground) * ground.Height));
                return;
            }
        }

        private static void Place(Image picture, string enemy)
        {
            if (enemy == null) { picture.style.translate = StyleKeyword.Null; return; }
            float down = Down(picture.contentRect.size, enemy);
            if (!float.IsNaN(down)) picture.style.translate = new Translate(0f, down);
            if (picture.panel != null) Follow(picture);
        }

        // The picture is square and in the middle of its element.
        internal static float Down(Vector2 size, string enemy)
        {
            float side = Mathf.Min(size.x, size.y);
            return (size.y - side) / 2f + side * (Mathf.Max(0f, BelowTheFeet(enemy)) - (Flies(enemy) ? Above : 0f));
        }
    }
}
