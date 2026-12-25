using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>What can move in a picture.</summary>
    public enum LifeKind { Glow, Leaf, Dust, Firefly, Spark, Steam, Ripple, Glint, Bubble }

    /// <summary>One kind of movement in one part of a picture. The area is in shares of the whole picture (0 to 1), so it stays in place at every window size.</summary>
    public readonly struct LifeSpot
    {
        public readonly LifeKind Kind; public readonly Rect Area; public readonly int Count; public readonly Color Colour;
        public LifeSpot(LifeKind kind, Rect area, int count, Color colour) { Kind = kind; Area = area; Count = count; Colour = colour; }
    }

    /// <summary>
    /// Where the small movements are in the pictures of the skill pages, by the picture's file name. Measured on the
    /// pictures with a grid over them: a lamp glows where a lamp is painted. The pictures themselves are never touched.
    /// </summary>
    public static class SceneLifeBook
    {
        private static readonly Color Lamp = new(1f, .74f, .36f), Fire = new(1f, .52f, .18f), Gold = new(1f, .86f, .5f), Green = new(.46f, .6f, .28f),
            Amber = new(.82f, .5f, .2f), Pale = new(.86f, .82f, .76f), Blue = new(.55f, .8f, 1f), Teal = new(.4f, .95f, .85f), Violet = new(.78f, .6f, 1f),
            White = new(.93f, .97f, 1f), Red = new(.85f, .36f, .26f), Pink = new(1f, .7f, .85f);

        private static LifeSpot Glow(float x, float y, float radius, Color colour) => new(LifeKind.Glow, new Rect(x, y, radius, radius), 1, colour);
        private static LifeSpot Make(LifeKind kind, float x0, float y0, float x1, float y1, int count, Color colour) => new(kind, Rect.MinMaxRect(x0, y0, x1, y1), count, colour);
        private static LifeSpot Leaf(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Leaf, x0, y0, x1, y1, count, colour);
        private static LifeSpot Dust(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Dust, x0, y0, x1, y1, count, colour);
        private static LifeSpot Firefly(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Firefly, x0, y0, x1, y1, count, colour);
        private static LifeSpot Spark(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Spark, x0, y0, x1, y1, count, colour);
        private static LifeSpot Steam(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Steam, x0, y0, x1, y1, count, colour);
        private static LifeSpot Ripple(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Ripple, x0, y0, x1, y1, count, colour);
        private static LifeSpot Glint(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Glint, x0, y0, x1, y1, count, colour);
        private static LifeSpot Bubble(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Bubble, x0, y0, x1, y1, count, colour);

        private static readonly Dictionary<string, LifeSpot[]> Scenes = new()
        {
            ["woodcutting"] = new[] { Glow(.89f, .388f, .16f, Lamp), Leaf(.02f, .031f, .3f, .828f, 5, Green), Leaf(.7f, .031f, .98f, .781f, 4, Amber), Firefly(.05f, .406f, .95f, .875f, 9, Gold) },
            ["mining"] = new[] { Glow(.877f, .191f, .17f, Lamp), Glow(.085f, .252f, .06f, Lamp), Glow(.175f, .284f, .05f, Lamp), Dust(.1f, .078f, .9f, .922f, 16, Pale), Glint(.91f, .5f, .98f, .613f, 4, Blue), Glint(.04f, .688f, .18f, .781f, 3, Gold), Glint(.86f, .706f, .99f, .922f, 4, Gold) },
            ["fishing"] = new[] { Glow(.817f, .622f, .13f, Lamp), Ripple(.15f, .5f, .6f, .922f, 4, Blue), Glint(.79f, .294f, .87f, .453f, 8, Gold), Glint(.6f, .8f, .68f, .95f, 5, Gold), Firefly(.02f, .453f, .25f, .828f, 5, Gold) },
            ["herbalism"] = new[] { Glow(.18f, .237f, .11f, Lamp), Glow(.07f, .847f, .09f, Gold), Glow(.94f, .781f, .09f, Gold), Glow(.9f, .856f, .08f, Gold), Firefly(.08f, .266f, .92f, .875f, 12, Gold), Dust(.03f, .5f, .2f, .875f, 5, Gold), Dust(.8f, .5f, .97f, .875f, 5, Gold) },
            ["farming"] = new[] { Glow(.237f, .177f, .13f, Lamp), Glow(.895f, .177f, .13f, Lamp), Glow(.935f, .791f, .12f, Lamp), Glow(.09f, .2f, .09f, Lamp), Leaf(.74f, .078f, .98f, .734f, 4, Amber), Firefly(.15f, .312f, .85f, .875f, 8, Gold), Dust(.8f, .406f, .98f, .734f, 5, Gold) },
            ["hunting"] = new[] { Glow(.104f, .52f, .13f, Lamp), Glow(.176f, .34f, .07f, Lamp), Steam(.082f, 0, .104f, .14f, 4, Pale), Leaf(.14f, 0, .725f, .9f, 5, Green), Firefly(.14f, .45f, .86f, .9f, 9, Gold) },
            ["smithing"] = new[] { Glow(.885f, .35f, .24f, Fire), Glow(.055f, .261f, .1f, Lamp), Spark(.78f, .05f, .94f, .369f, 18, Fire), Spark(.845f, .24f, .93f, .4f, 10, Fire), Spark(.035f, .05f, .085f, .25f, 6, Fire), Spark(.02f, .359f, .2f, .613f, 6, Fire), Steam(.88f, .5f, .97f, .69f, 3, Pale), Glint(.89f, .66f, .97f, .73f, 5, Fire), Dust(.1f, .125f, .9f, .875f, 8, Red) },
            ["woodworking"] = new[] { Glow(.83f, .219f, .2f, Lamp), Dust(.62f, .125f, .98f, .828f, 14, Gold), Dust(.05f, .219f, .5f, .875f, 6, Pale), Leaf(.05f, .031f, .13f, .594f, 2, Amber) },
            ["cooking"] = new[] { Glow(.07f, .472f, .17f, Fire), Glow(.92f, .406f, .16f, Fire), Glow(.2f, .163f, .1f, Lamp), Spark(.04f, .312f, .11f, .519f, 6, Fire), Steam(.05f, .144f, .11f, .406f, 4, Pale), Steam(.83f, .5f, .9f, .669f, 3, Pale) },
            ["alchemy"] = new[] { Glow(.84f, .177f, .17f, Teal), Glow(.06f, .631f, .08f, Lamp), Glow(.095f, .697f, .06f, Lamp), Glow(.87f, .622f, .08f, Lamp), Glow(.93f, .744f, .11f, Teal), Glow(.07f, .359f, .08f, Teal), Steam(.91f, .406f, .95f, .659f, 4, Teal), Firefly(.15f, .219f, .8f, .875f, 7, Violet) },
            ["leatherworking"] = new[] { Glow(.122f, .24f, .17f, Lamp), Glow(.824f, .24f, .1f, Lamp), Dust(.14f, .1f, .86f, .9f, 16, Gold) },
            ["weaving"] = new[] { Glow(.432f, .32f, .07f, Lamp), Glow(.631f, .32f, .06f, Lamp), Glow(.941f, .53f, .14f, Lamp), Dust(.59f, .1f, .788f, .55f, 9, Blue), Dust(.095f, .1f, .5f, .9f, 7, Pale) },
            ["melee"] = new[] { Spark(.075f, .5f, .135f, .78f, 8, Fire), Spark(.15f, .06f, .185f, .2f, 5, Fire), Spark(.915f, .02f, .95f, .15f, 5, Fire), Leaf(.3f, 0, .6f, .8f, 3, Green), Dust(.25f, .3f, .8f, .9f, 6, Pale) },
            ["ranged"] = new[] { Firefly(.05f, .5f, .95f, .92f, 10, Gold), Leaf(.02f, .04f, .42f, .85f, 4, Green), Dust(.86f, .15f, .97f, .35f, 5, Gold) },
            ["magic"] = new[] { Firefly(.2f, .3f, .9f, .9f, 9, Violet), Dust(.04f, .55f, .16f, .78f, 6, Violet), Dust(.86f, .62f, .95f, .85f, 6, Violet), Glint(.6f, .02f, .8f, .26f, 6, Blue), Glint(.872f, .74f, .936f, .855f, 5, White) },
            ["defence"] = new[] { Spark(.875f, 0, .935f, .14f, 9, Fire), Dust(.25f, .2f, .85f, .9f, 8, Pale) },
            ["buried_sun"] = new[] { Dust(.05f, .3f, .95f, .85f, 18, Gold), Spark(.42f, .3f, .58f, .54f, 7, Fire), Spark(.14f, .25f, .33f, .54f, 6, Fire), Spark(.67f, .25f, .86f, .54f, 6, Fire) },
            ["clockwork_cellar"] = new[] { Dust(.1f, .1f, .9f, .85f, 14, Gold), Glint(.43f, .23f, .6f, .45f, 5, Gold) },
            ["frostbound_crypt"] = new[] { Dust(.02f, .02f, .98f, .95f, 22, White), Glint(.03f, .8f, .11f, .94f, 4, Blue), Glint(.88f, .8f, .95f, .94f, 4, Blue) },
            ["water_creek"] = new[] { Ripple(.104f, .66f, .5f, .95f, 4, Blue), Glint(.329f, .58f, .392f, .85f, 9, White), Leaf(.095f, 0, .635f, .65f, 5, Green), Firefly(.095f, .4f, .905f, .7f, 6, Gold) },
            ["water_millpond"] = new[] { Glow(.5f, .42f, .1f, Lamp), Glow(.14f, .39f, .05f, Lamp), Ripple(.14f, .72f, .635f, .95f, 4, Gold), Glint(.482f, .65f, .563f, .88f, 9, Gold), Glint(.23f, .28f, .374f, .6f, 7, White), Leaf(.608f, 0, .905f, .7f, 4, Amber) },
            ["water_pond"] = new[] { Ripple(.14f, .68f, .545f, .93f, 4, Pink), Glint(.185f, .6f, .59f, .75f, 6, Pink), Glint(.23f, .4f, .266f, .53f, 4, White), Firefly(.14f, .45f, .86f, .85f, 9, Gold), Leaf(.095f, .05f, .41f, .7f, 3, Pink) },
            ["water_river"] = new[] { Glint(.14f, .45f, .725f, .62f, 16, White), Steam(.23f, .42f, .59f, .56f, 4, White), Ripple(.095f, .74f, .59f, .95f, 3, Teal) },
            ["water_falls"] = new[] { Glint(.257f, .05f, .473f, .62f, 16, White), Steam(.212f, .5f, .518f, .68f, 7, White), Ripple(.122f, .74f, .5f, .95f, 4, Blue), Leaf(.05f, .1f, .275f, .7f, 3, Red) },
            ["water_coast"] = new[] { Glint(.392f, .68f, .482f, .9f, 9, Fire), Glint(.644f, .5f, .698f, .58f, 4, Fire), Glint(.14f, .62f, .59f, .75f, 5, Fire), Glow(.669f, .365f, .05f, Lamp), Steam(.194f, .45f, .356f, .57f, 3, White) },
            ["water_grotto"] = new[] { Firefly(.068f, .1f, .905f, .6f, 14, Teal), Ripple(.122f, .64f, .545f, .95f, 4, Teal), Glint(.14f, .6f, .5f, .85f, 6, Teal) },
            ["water_kelp"] = new[] { Bubble(.122f, .56f, .572f, .97f, 14, Teal), Bubble(.02f, .56f, .12f, .9f, 4, Teal), Glint(.095f, .47f, .608f, .54f, 10, Teal), Glint(.05f, .4f, .185f, .45f, 5, White), Steam(.08f, .34f, .2f, .45f, 4, White), Dust(.05f, .6f, .58f, .92f, 12, Teal) },
            ["water_sea"] = new[] { Glint(.158f, .53f, .302f, .68f, 10, Gold), Glint(.095f, .6f, .5f, .95f, 8, Blue), Dust(.14f, .1f, .455f, .5f, 4, Gold) },
            ["water_reef"] = new[] { Bubble(.122f, .66f, .644f, .97f, 8, Teal), Glint(.122f, .5f, .68f, .62f, 10, White), Glint(.734f, .38f, .905f, .42f, 4, White) },
            ["water_lagoon"] = new[] { Glint(.095f, 0, .905f, .22f, 12, White), Ripple(.122f, .62f, .545f, .95f, 4, Violet), Glint(.14f, .58f, .545f, .8f, 7, Violet), Firefly(.095f, .25f, .5f, .6f, 7, Violet) },
            ["water_trench"] = new[] { Glow(.311f, .52f, .2f, Blue), Glint(.095f, .64f, .59f, .95f, 10, Blue), Ripple(.122f, .66f, .545f, .95f, 4, Blue), Firefly(.077f, .3f, .905f, .62f, 14, Blue), Dust(.26f, .3f, .38f, .58f, 10, Teal) },
            // The small pictures on the cards: only the one that is worked on moves.
            ["forest"] = new[] { Leaf(.05f, 0, .95f, .9f, 4, Green), Firefly(.1f, .4f, .9f, .9f, 3, Gold) },
            ["oakwood"] = new[] { Leaf(.05f, 0, .95f, .9f, 4, Amber), Firefly(.1f, .4f, .9f, .9f, 3, Gold) },
            ["mine"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Pale), Glint(.34f, .3f, .66f, .75f, 4, White) },
            ["quarry"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Pale), Glint(.34f, .3f, .66f, .75f, 4, White) },
            ["quarry_caldera"] = new[] { Spark(.05f, .2f, .95f, .95f, 6, Fire), Glint(.34f, .3f, .66f, .75f, 3, White) },
            ["caldera"] = new[] { Spark(.05f, .2f, .95f, .95f, 7, Fire) },
            ["quarry_lanterns"] = new[] { Dust(.05f, .1f, .95f, .9f, 6, Gold), Glint(.34f, .3f, .66f, .75f, 3, White) },
            ["garden"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Gold), Firefly(.1f, .2f, .9f, .8f, 3, Gold) },
            ["pasture"] = new[] { Dust(.05f, .1f, .95f, .9f, 6, Gold), Leaf(.1f, 0, .9f, .9f, 2, Green) },
            ["peaks"] = new[] { Dust(.02f, .05f, .98f, .95f, 9, White) },
            ["marsh"] = new[] { Firefly(.05f, .2f, .95f, .8f, 5, Teal), Ripple(.1f, .7f, .9f, .95f, 2, Blue) },
            ["lake"] = new[] { Ripple(.1f, .6f, .9f, .95f, 3, Blue), Glint(.1f, .55f, .9f, .9f, 6, White) },
        };

        private static readonly LifeSpot[] None = System.Array.Empty<LifeSpot>();

        /// <summary>The movements of a picture; none for a picture nobody wrote any for.</summary>
        public static IReadOnlyList<LifeSpot> For(string picture)
        {
            if (string.IsNullOrEmpty(picture)) return None;
            if (Scenes.TryGetValue(picture, out var spots)) return spots;
            return picture.StartsWith("quarry_") ? Scenes["quarry"] : None;
        }

        public static IEnumerable<string> Pictures => Scenes.Keys;
    }
}
