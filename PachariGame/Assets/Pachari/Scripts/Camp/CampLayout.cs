using System;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// Where things are in the camp backdrop, exported by Art/Camp/build_camp.py as
    /// camp_layout.json. Positions are normalized (0-1) with the origin at the top left.
    /// </summary>
    [Serializable]
    public class CampLayout
    {
        [Serializable]
        public class Seat
        {
            public int index;
            /// <summary>Top of the log, where a seated figure's feet go.</summary>
            public float[] pos;
            /// <summary>Front-row seats face the fire, so the figure is seen from behind.</summary>
            public bool front;
        }

        [Serializable]
        public class Figure
        {
            /// <summary>Sprite size in texels (same texel density as the backdrop).</summary>
            public int size;
            /// <summary>Where the figure's feet are inside the sprite (normalized, top left origin).</summary>
            public float[] anchor;
        }

        /// <summary>Backdrop size in texels.</summary>
        public int[] image;
        public float[] fire;
        public Seat[] seats;
        /// <summary>The piece of the picture the wood in front of the flame takes (left, top, width, height); none: the whole picture.</summary>
        public float[] front;
        public Figure figure;

        public int Width => image != null && image.Length > 1 ? image[0] : 480;
        public int Height => image != null && image.Length > 1 ? image[1] : 270;

        public static CampLayout Parse(string json)
        {
            var layout = JsonUtility.FromJson<CampLayout>(json);
            if (layout?.seats == null || layout.fire == null || layout.figure?.anchor == null)
                throw new FormatException("camp_layout.json is missing seats, fire or figure data");
            return layout;
        }
    }

    /// <summary>A player sitting at the camp fire.</summary>
    public readonly struct CampMember
    {
        public readonly string Name;
        public readonly bool IsLocal;
        /// <summary>Their place at the fire: 0 is P1.</summary>
        public readonly int Seat;
        /// <summary>What they are training, as shown under their name; empty when idle.</summary>
        public readonly string Activity;
        public readonly string Style;
        /// <summary>The skill level of the displayed combat class.</summary>
        public readonly int Level;
        /// <summary>Their outfit and dye (see Wardrobe.Look); "" for none.</summary>
        public readonly string Look;
        /// <summary>Their title and badges as ids (see TitleCatalog.Read); "" for none.</summary>
        public readonly string Title;
        /// <summary>The percent of XP they get now for doing the same skill as others in the camp; 0 for none.</summary>
        public readonly int Together;
        /// <summary>Their number in the camp, only to know who was clicked; 0 for the player.</summary>
        public readonly ulong Id;
        /// <summary>The companion that sits beside them (see Companions.CampText); "" for none.</summary>
        public readonly string Pet;

        public CampMember(string name, bool isLocal, int seat, string activity = "", string style = "melee", int level = 1, string look = "", string title = "", int together = 0, ulong id = 0, string pet = "")
        {
            Pet = pet ?? "";
            Id = id;
            Together = together;
            Title = title ?? "";
            Look = look ?? "";
            Name = name;
            IsLocal = isLocal;
            Seat = seat;
            Activity = activity ?? "";
            Style = style;
            Level = level;
        }
    }
}
