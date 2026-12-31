using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>What can move in a picture. Ripple and Glint lie flat, so they belong on level water only; Sparkle is the upright one, for crystals and ore.</summary>
    public enum LifeKind { Glow, Leaf, Dust, Firefly, Spark, Steam, Ripple, Glint, Sparkle }

    /// <summary>One kind of movement in one part of a picture. The area is in shares of the whole picture (0 to 1), so it stays in place at every window size.</summary>
    public readonly struct LifeSpot
    {
        public readonly LifeKind Kind; public readonly Rect Area; public readonly int Count; public readonly Color Colour;
        public LifeSpot(LifeKind kind, Rect area, int count, Color colour) { Kind = kind; Area = area; Count = count; Colour = colour; }
    }

    /// <summary>
    /// Where the small movements are in the pictures of the skill pages, by the picture's file name. Measured on the
    /// pictures with a grid over them: a lamp glows where a lamp is painted. The pictures themselves are never touched.
    /// Stars, falling water and the light on the ice are not here: the living picture moves them (LivingScenes).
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
        private static LifeSpot Sparkle(float x0, float y0, float x1, float y1, int count, Color colour) => Make(LifeKind.Sparkle, x0, y0, x1, y1, count, colour);

        private static readonly Dictionary<string, LifeSpot[]> Scenes = new()
        {
            ["woodcutting"] = new[] { Glow(.89f, .388f, .16f, Lamp), Leaf(.02f, .031f, .3f, .828f, 5, Green), Leaf(.7f, .031f, .98f, .781f, 4, Amber), Firefly(.05f, .406f, .95f, .875f, 9, Gold) },
            ["mining"] = new[] { Glow(.877f, .191f, .17f, Lamp), Glow(.085f, .252f, .06f, Lamp), Glow(.175f, .284f, .05f, Lamp), Dust(.1f, .078f, .9f, .922f, 16, Pale), Sparkle(.943f, .54f, .956f, .575f, 2, Blue), Sparkle(.906f, .724f, .922f, .738f, 1, White), Sparkle(.94f, .718f, .962f, .742f, 1, White), Sparkle(.08f, .735f, .15f, .757f, 3, Gold), Sparkle(.845f, .885f, .885f, .935f, 2, Gold) },
            ["fishing"] = new[] { Glow(.817f, .622f, .13f, Lamp), Ripple(.25f, .5f, .61f, .78f, 3, Blue), Ripple(.35f, .78f, .61f, .9f, 1, Blue), Glint(.79f, .31f, .86f, .453f, 8, Gold), Glint(.595f, .8f, .655f, .94f, 5, Gold), Firefly(.02f, .453f, .25f, .828f, 5, Gold) },
            ["herbalism"] = new[] { Glow(.18f, .237f, .11f, Lamp), Glow(.07f, .847f, .09f, Gold), Glow(.94f, .781f, .09f, Gold), Glow(.9f, .856f, .08f, Gold), Firefly(.08f, .266f, .92f, .875f, 12, Gold), Dust(.03f, .5f, .2f, .875f, 5, Gold), Dust(.8f, .5f, .97f, .875f, 5, Gold) },
            ["farming"] = new[] { Glow(.237f, .177f, .13f, Lamp), Glow(.895f, .177f, .13f, Lamp), Glow(.935f, .791f, .12f, Lamp), Glow(.09f, .2f, .09f, Lamp), Leaf(.74f, .078f, .98f, .734f, 4, Amber), Firefly(.15f, .312f, .85f, .875f, 8, Gold), Dust(.8f, .406f, .98f, .734f, 5, Gold) },
            ["hunting"] = new[] { Glow(.104f, .52f, .13f, Lamp), Glow(.176f, .34f, .07f, Lamp), Steam(.082f, 0, .104f, .14f, 4, Pale), Leaf(.14f, 0, .725f, .9f, 5, Green), Firefly(.14f, .45f, .86f, .9f, 9, Gold) },
            ["smithing"] = new[] { Glow(.885f, .35f, .24f, Fire), Glow(.055f, .261f, .1f, Lamp), Spark(.78f, .05f, .94f, .369f, 18, Fire), Spark(.845f, .24f, .93f, .4f, 10, Fire), Spark(.035f, .05f, .085f, .25f, 6, Fire), Spark(.02f, .359f, .2f, .613f, 6, Fire), Steam(.88f, .5f, .97f, .69f, 3, Pale), Glint(.894f, .694f, .949f, .722f, 5, Fire), Dust(.1f, .125f, .9f, .875f, 8, Red) },
            ["woodworking"] = new[] { Glow(.83f, .219f, .2f, Lamp), Dust(.62f, .125f, .98f, .828f, 14, Gold), Dust(.05f, .219f, .5f, .875f, 6, Pale), Leaf(.05f, .031f, .13f, .594f, 2, Amber) },
            ["cooking"] = new[] { Glow(.07f, .472f, .17f, Fire), Glow(.92f, .406f, .16f, Fire), Glow(.2f, .163f, .1f, Lamp), Spark(.04f, .312f, .11f, .519f, 6, Fire), Steam(.05f, .144f, .11f, .406f, 4, Pale), Steam(.83f, .5f, .9f, .669f, 3, Pale) },
            ["alchemy"] = new[] { Glow(.84f, .177f, .17f, Teal), Glow(.06f, .631f, .08f, Lamp), Glow(.095f, .697f, .06f, Lamp), Glow(.87f, .622f, .08f, Lamp), Glow(.93f, .744f, .11f, Teal), Glow(.07f, .359f, .08f, Teal), Steam(.91f, .406f, .95f, .659f, 4, Teal), Firefly(.15f, .219f, .8f, .875f, 7, Violet) },
            ["leatherworking"] = new[] { Glow(.122f, .24f, .17f, Lamp), Glow(.824f, .24f, .1f, Lamp), Dust(.14f, .1f, .86f, .9f, 16, Gold) },
            ["weaving"] = new[] { Glow(.432f, .32f, .07f, Lamp), Glow(.631f, .32f, .06f, Lamp), Glow(.941f, .53f, .14f, Lamp), Dust(.59f, .1f, .788f, .55f, 9, Blue), Dust(.095f, .1f, .5f, .9f, 7, Pale) },
            ["runecarving"] = new[] { Glow(.104f, .488f, .13f, Blue), Glow(.205f, .356f, .09f, Green), Glow(.771f, .61f, .05f, Fire), Glow(.894f, .073f, .1f, White), Firefly(.05f, .55f, .3f, .92f, 5, Gold), Firefly(.7f, .5f, .97f, .92f, 5, Gold), Dust(.72f, .55f, .97f, .8f, 6, Pale) },
            ["melee"] = new[] { Spark(.075f, .5f, .135f, .78f, 8, Fire), Spark(.15f, .06f, .185f, .2f, 5, Fire), Spark(.915f, .02f, .95f, .15f, 5, Fire), Leaf(.3f, 0, .6f, .8f, 3, Green), Dust(.25f, .3f, .8f, .9f, 6, Pale) },
            ["ranged"] = new[] { Firefly(.05f, .5f, .95f, .92f, 10, Gold), Leaf(.02f, .04f, .42f, .85f, 4, Green), Spark(.095f, .5f, .115f, .65f, 5, Fire) },
            ["magic"] = new[] { Firefly(.2f, .3f, .9f, .9f, 9, Violet), Dust(.04f, .55f, .16f, .78f, 6, Violet), Dust(.86f, .62f, .95f, .85f, 6, Violet), Sparkle(.898f, .75f, .92f, .84f, 2, White), Sparkle(.875f, .8f, .893f, .845f, 1, White) },
            ["defence"] = new[] { Spark(.875f, 0, .935f, .14f, 9, Fire), Dust(.25f, .2f, .85f, .9f, 8, Pale) },
            ["buried_sun"] = new[] { Dust(.05f, .3f, .95f, .85f, 18, Gold), Spark(.42f, .3f, .58f, .54f, 7, Fire), Spark(.14f, .25f, .33f, .54f, 6, Fire), Spark(.67f, .25f, .86f, .54f, 6, Fire) },
            ["clockwork_cellar"] = new[] { Dust(.1f, .1f, .9f, .85f, 14, Gold), Sparkle(.488f, .32f, .518f, .36f, 2, Gold), Sparkle(.468f, .435f, .504f, .465f, 1, Gold) },
            ["frostbound_crypt"] = new[] { Dust(.02f, .02f, .98f, .95f, 22, White), Sparkle(.06f, .825f, .078f, .9f, 2, White), Sparkle(.921f, .83f, .938f, .9f, 2, White) },
            ["water_creek"] = new[] { Ripple(.17f, .66f, .36f, .9f, 3, Blue), Glint(.3f, .585f, .385f, .95f, 10, White), Leaf(.06f, 0, .73f, .6f, 5, Green), Firefly(.06f, .38f, .95f, .72f, 8, Gold) },
            ["water_millpond"] = new[] { Glow(.515f, .42f, .1f, Lamp), Glow(.16f, .37f, .05f, Lamp), Ripple(.26f, .7f, .57f, .93f, 3, Gold), Glint(.475f, .66f, .55f, .92f, 9, Gold), Glint(.592f, .66f, .616f, .8f, 3, Gold), Glint(.15f, .71f, .17f, .83f, 3, Gold), Leaf(.6f, .08f, .76f, .65f, 3, Red), Leaf(.02f, .05f, .2f, .6f, 2, Amber) },
            ["water_pond"] = new[] { Ripple(.34f, .67f, .55f, .8f, 3, Pink), Glint(.6f, .64f, .7f, .672f, 4, Pink), Glint(.44f, .72f, .56f, .93f, 5, Pink), Firefly(.03f, .4f, .6f, .85f, 10, Gold), Leaf(.12f, .1f, .28f, .5f, 3, Pink) },
            ["water_river"] = new[] { Glint(.02f, .69f, .58f, .74f, 7, White), Glint(.2f, .75f, .29f, .95f, 4, White), Steam(.2f, .52f, .46f, .62f, 4, White), Ripple(.08f, .78f, .55f, .93f, 3, Teal) },
            ["water_falls"] = new[] { Glint(.29f, .715f, .46f, .95f, 8, White), Steam(.27f, .6f, .5f, .69f, 6, White), Ripple(.08f, .75f, .28f, .93f, 2, Blue), Ripple(.47f, .75f, .53f, .84f, 1, Blue), Leaf(.03f, .15f, .2f, .7f, 3, Red) },
            ["water_coast"] = new[] { Glint(.41f, .63f, .5f, .91f, 10, Fire), Glint(.652f, .53f, .68f, .58f, 4, Fire), Glint(.2f, .68f, .4f, .78f, 4, Fire), Glow(.6725f, .373f, .05f, Lamp), Steam(.24f, .46f, .31f, .55f, 3, White) },
            ["water_grotto"] = new[] { Firefly(.07f, .1f, .92f, .6f, 14, Teal), Ripple(.1f, .64f, .5f, .93f, 4, Teal), Glint(.08f, .6f, .53f, .8f, 7, Teal) },
            ["water_kelp"] = new[] { Glint(.16f, .46f, .37f, .65f, 9, Teal), Glint(.52f, .43f, .73f, .47f, 6, White), Ripple(.24f, .72f, .36f, .78f, 1, Teal), Ripple(.62f, .72f, .67f, .83f, 1, Teal), Steam(.08f, .36f, .17f, .42f, 3, White) },
            ["water_sea"] = new[] { Glint(.07f, .555f, .2f, .7f, 10, Gold), Glint(.1f, .7f, .22f, .77f, 5, Gold), Glint(.25f, .6f, .48f, .78f, 6, Blue), Dust(.02f, .34f, .15f, .53f, 4, Gold) },
            ["water_reef"] = new[] { Glint(.64f, .42f, .73f, .49f, 7, Gold), Glint(.1f, .46f, .6f, .6f, 8, White), Ripple(.3f, .63f, .46f, .69f, 2, Teal) },
            ["water_lagoon"] = new[] { Ripple(.1f, .65f, .42f, .93f, 4, Violet), Glint(.06f, .56f, .5f, .8f, 8, Violet), Firefly(.06f, .3f, .75f, .6f, 8, Violet) },
            ["water_trench"] = new[] { Glow(.302f, .52f, .2f, Blue), Glint(.28f, .62f, .33f, .9f, 6, Blue), Glint(.03f, .64f, .56f, .95f, 9, Blue), Ripple(.1f, .66f, .54f, .92f, 3, Blue), Firefly(.05f, .35f, .9f, .6f, 12, Blue) },
            // The small pictures on the cards: only the one that is worked on moves. The ore stands in the middle, over the picture.
            ["forest"] = new[] { Leaf(.05f, 0, .95f, .9f, 4, Green), Firefly(.1f, .4f, .9f, .9f, 3, Gold) },
            ["oakwood"] = new[] { Leaf(.05f, 0, .95f, .9f, 4, Amber), Firefly(.1f, .4f, .9f, .9f, 3, Gold) },
            ["mine"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Pale), Sparkle(.42f, .35f, .58f, .8f, 3, White) },
            ["quarry"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Pale), Sparkle(.42f, .42f, .58f, .64f, 3, White) },
            ["quarry_caldera"] = new[] { Spark(.05f, .2f, .95f, .95f, 6, Fire), Sparkle(.42f, .42f, .58f, .64f, 3, White) },
            ["caldera"] = new[] { Spark(.05f, .2f, .95f, .95f, 7, Fire) },
            ["quarry_lanterns"] = new[] { Dust(.05f, .1f, .95f, .9f, 6, Gold), Sparkle(.42f, .42f, .58f, .64f, 3, White) },
            ["garden"] = new[] { Dust(.05f, .1f, .95f, .9f, 5, Gold), Firefly(.1f, .2f, .9f, .8f, 3, Gold) },
            ["pasture"] = new[] { Dust(.05f, .1f, .95f, .9f, 6, Gold), Leaf(.1f, 0, .9f, .9f, 2, Green) },
            ["peaks"] = new[] { Dust(.02f, .05f, .98f, .95f, 9, White) },
            ["marsh"] = new[] { Firefly(.05f, .2f, .95f, .8f, 5, Teal), Ripple(.45f, .67f, .67f, .89f, 2, Blue) },
            ["lake"] = new[] { Ripple(.27f, .53f, .87f, .575f, 1, Blue), Ripple(.41f, .57f, .66f, .78f, 2, Blue), Glint(.25f, .51f, .88f, .59f, 3, White), Glint(.39f, .59f, .69f, .8f, 3, White) },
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
