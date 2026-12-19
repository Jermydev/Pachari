using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// The painted pictures of the outfits (Resources/Pachari/Outfits/&lt;id&gt;.png) and where each one sits on the camp figures.
    /// The figures differ in what is already on their heads (loose hair, a helmet, a hood, a big witch hat) and are seen from the
    /// front or from behind, so every outfit has its own place and size per kind of figure. Dyes need no picture: see FigureDye.
    /// </summary>
    public static class LookArt
    {
        /// <summary>How an outfit is drawn: over the figure, behind it, or as a ring whose far half goes behind the figure.</summary>
        public enum Mode { Front, Behind, Ring }

        /// <summary>A place: the area in shares of the figure's square picture, a turn in degrees, and how it is drawn.</summary>
        public readonly struct Fit
        {
            public readonly Rect Area; public readonly float Turn; public readonly Mode Mode;
            public Fit(Rect area, float turn, Mode mode) { Area = area; Turn = turn; Mode = mode; }
        }

        /// <summary>The four kinds of camp figure by what they wear on the head (characters 0 to 11 in CampView.CharacterFor).</summary>
        public enum Kind { Bare, Helm, Hood, Witch }

        public static Kind KindOf(int character) => character switch { 0 => Kind.Bare, >= 1 and <= 3 => Kind.Helm, >= 4 and <= 7 => Kind.Hood, _ => Kind.Witch };

        // Where the head is, as shares of the figure picture: centre x, centre y, width. One row per Kind. Measured on the
        // figures with a grid over them (see docs/ai_pictures.md for the pictures), front views first and then the views from behind.
        private static readonly Vector3[] FaceFront = { new(.53f, .16f, .16f), new(.53f, .15f, .19f), new(.50f, .16f, .19f), new(.55f, .22f, .14f) };
        private static readonly Vector3[] FaceBack = { new(.48f, .11f, .15f), new(.53f, .14f, .17f), new(.55f, .14f, .19f), new(.50f, .20f, .14f) };
        // Where a hat goes: the same, except that a witch hat is already there, so a new hat sits small and tilted on its cone.
        private static readonly Vector3[] HatFront = { new(.55f, .16f, .16f), new(.53f, .12f, .19f), new(.50f, .13f, .19f), new(.44f, .115f, .14f) };
        private static readonly Vector3[] HatBack = { new(.50f, .13f, .15f), new(.54f, .15f, .17f), new(.56f, .14f, .19f), new(.40f, .13f, .14f) };

        // One outfit on a head of width 1: the point of the picture that touches the head (ax, ay as shares of the picture), the
        // width of the picture, where that point lies from the middle of the head (ox right, oy down, in head widths), and
        // a change for the views from behind. Hats use the hat place, the rest the face.
        private readonly struct Piece
        {
            public readonly float Ax, Ay, Width, Ox, Oy, BackOx, BackOy; public readonly bool Hat; public readonly Mode Mode, BackMode; public readonly float FrontScale;
            public Piece(float ax, float ay, float width, float ox, float oy, bool hat, Mode mode = Mode.Front, float backOx = 0, float backOy = 0, Mode? backMode = null, float frontScale = 1f)
            { Ax = ax; Ay = ay; Width = width; Ox = ox; Oy = oy; Hat = hat; Mode = mode; BackOx = backOx; BackOy = backOy; BackMode = backMode ?? mode; FrontScale = frontScale; }
        }

        private static readonly Dictionary<string, Piece> Pieces = new()
        {
            ["straw_hat"] = new(.50f, .66f, 1.9f, 0f, -.12f, true),
            ["feather_cap"] = new(.46f, .74f, 1.8f, 0f, -.10f, true),
            ["red_bandana"] = new(.42f, .62f, 1.45f, .02f, -.04f, true),
            ["cook_hat"] = new(.50f, .93f, 1.3f, 0f, -.22f, true),
            ["horned_helm"] = new(.50f, .78f, 2.0f, 0f, -.02f, true),
            ["golden_crown"] = new(.50f, .78f, 1.4f, 0f, -.40f, true),
            ["stag_antlers"] = new(.50f, .76f, 1.9f, 0f, -.30f, true),
            ["flower_crown"] = new(.50f, .49f, 1.55f, 0f, -.30f, true, Mode.Ring),
            ["star_halo"] = new(.50f, .49f, 1.35f, 0f, -.75f, true, Mode.Ring),
            ["wool_scarf"] = new(.50f, .20f, 1.55f, 0f, .80f, false, Mode.Front, -.35f, -.05f),
            ["moth_wings"] = new(.50f, .50f, 4.7f, 0f, 1.1f, false, Mode.Behind, -.9f, .3f),
            ["travel_cape"] = new(.50f, .12f, 3.4f, 0f, .8f, false, Mode.Behind, -.9f, .1f, Mode.Front, 1.4f),
        };

        // The few places that need more than the table above: (move right, move down, size factor, turn) per outfit and kind.
        private static readonly Dictionary<(string outfit, Kind kind), (float dx, float dy, float size, float turn)> Tweaks = new()
        {
            // A hat on a witch hat: smaller and tilted over the brim.
            [("straw_hat", Kind.Witch)] = (0f, .01f, .78f, -14f),
            [("feather_cap", Kind.Witch)] = (0f, .01f, .78f, -14f),
            [("red_bandana", Kind.Witch)] = (0f, .02f, .8f, -14f),
            [("cook_hat", Kind.Witch)] = (0f, .0f, .7f, -14f),
            [("horned_helm", Kind.Witch)] = (0f, .01f, .7f, -14f),
            [("golden_crown", Kind.Witch)] = (0f, .0f, .8f, -14f),
            [("stag_antlers", Kind.Witch)] = (0f, .0f, .75f, -14f),
            // The ring across the loose hair of the bare headed figure sits on the brow, not the eyes.
            [("flower_crown", Kind.Bare)] = (0f, -.05f, 1f, 0f),
        };

        /// <summary>Where an outfit sits on a camp figure (a character number 0 to 11), seen from the front or from behind.</summary>
        public static Fit FitOf(string outfitId, int character, bool fromBehind)
        {
            if (!Pieces.TryGetValue(outfitId, out var piece)) return new Fit(new Rect(.3f, 0f, .4f, .4f), 0, Mode.Front);
            var kind = KindOf(character);
            var head = (piece.Hat ? fromBehind ? HatBack : HatFront : fromBehind ? FaceBack : FaceFront)[(int)kind];
            Tweaks.TryGetValue((outfitId, kind), out var tweak);
            if (tweak.size == 0) tweak.size = 1;
            float width = piece.Width * head.z * tweak.size * (fromBehind ? 1f : piece.FrontScale);
            float ox = piece.Ox + (fromBehind ? piece.BackOx : 0), oy = piece.Oy + (fromBehind ? piece.BackOy : 0);
            float x = head.x + ox * head.z + tweak.dx - piece.Ax * width;
            float y = head.y + oy * head.z + tweak.dy - piece.Ay * width;
            return new Fit(new Rect(x, y, width, width), tweak.turn, fromBehind ? piece.BackMode : piece.Mode);
        }

        /// <summary>The loose hair of the bare headed figure keeps its colour when dyed (hair is not cloth): an area of the picture, or none.</summary>
        public static Rect? HairZone(int character, bool fromBehind) =>
            KindOf(character) != Kind.Bare ? null : fromBehind ? new Rect(.39f, .00f, .18f, .19f) : new Rect(.41f, .02f, .20f, .20f);

        /// <summary>The tint of a dye (white without one).</summary>
        public static Color Tint(LookItem dye) =>
            dye == null ? Color.white : new Color(dye.Colour.r / 255f, dye.Colour.g / 255f, dye.Colour.b / 255f);

        /// <summary>The picture of an outfit (loaded once by Resources, which keeps it).</summary>
        public static Texture2D Outfit(string id) => Resources.Load<Texture2D>("Pachari/Outfits/" + id);
    }
}
