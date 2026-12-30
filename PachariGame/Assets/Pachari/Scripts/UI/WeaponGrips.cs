using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>How a weapon is held and moved.</summary>
    public enum WeaponKind { Sword, Greatsword, Spear, Staff, Wand, Bow, Crossbow, Shield, Maul }

    /// <summary>
    /// Where the hand belongs on the picture of a weapon and which way it points. Pictures are painted in many ways, so every one
    /// has its own line in Resources Pachari/Frontier/weapon_grips.txt. Nothing is read from the id of an item: a new picture for
    /// an old weapon only needs its line changed, and WeaponGripTests compares every line with the picture itself.
    /// </summary>
    public sealed class WeaponGrip
    {
        /// <summary>The points of the file are given on a picture this wide.</summary>
        public const float PictureSize = 256f;

        public WeaponKind Kind;
        /// <summary>Width of the picture in squares of the figure.</summary>
        public float Size;
        /// <summary>The hand, and a point the weapon points to: from the top left corner of the picture, 0 to 1.</summary>
        public Vector2 Hand, Tip;
        /// <summary>How much of what is painted lies in the half the weapon points to, in percent. The tests see by it that a picture is a new one.</summary>
        public float Share;
        /// <summary>A bow's string, from one end to the other, half its thickness and its colour.</summary>
        public Vector2 StringFrom, StringTo;
        public float StringHalf;
        public Color32 StringColor;

        /// <summary>A crossbow that is painted aiming to the left: turned to the right it would stand on its head, so it is mirrored.</summary>
        public bool Mirrored => Kind == WeaponKind.Crossbow && Tip.x < Hand.x;
        public bool HasString => StringHalf > 0;
        /// <summary>Which way the picture points as it is shown, mirrored or not: 0 is ahead, 90 is up.</summary>
        public float PaintedAngle => Mathf.Atan2(Hand.y - Tip.y, Mirrored ? Hand.x - Tip.x : Tip.x - Hand.x) * Mathf.Rad2Deg;
        /// <summary>Both hands belong on it.</summary>
        public bool ForTwoHands => Kind is WeaponKind.Greatsword or WeaponKind.Maul or WeaponKind.Spear or WeaponKind.Staff or WeaponKind.Crossbow;
    }

    public static class WeaponGrips
    {
        private const string File = "Pachari/Frontier/weapon_grips";
        private static Dictionary<string, WeaponGrip> lines;
        // How nearly every weapon is painted: the handle at the bottom left, the blade up to the right. For a picture without a line.
        private static readonly WeaponGrip Usual = new() { Kind = WeaponKind.Sword, Size = 26, Hand = new(.23f, .77f), Tip = new(.87f, .1f) };

        public static IReadOnlyDictionary<string, WeaponGrip> All => lines ??= Read(Resources.Load<TextAsset>(File)?.text);

        public static WeaponGrip Of(Texture picture) => picture != null && All.TryGetValue(picture.name, out var grip) ? grip : Usual;

        internal static Dictionary<string, WeaponGrip> Read(string text)
        {
            var read = new Dictionary<string, WeaponGrip>();
            foreach (string line in (text ?? "").Split('\n'))
            {
                string[] parts = line.Trim().Split(' ');
                if (parts.Length < 7 || parts[0] == "#") continue;
                float Number(int i) => float.Parse(parts[i], CultureInfo.InvariantCulture);
                Vector2 Point(int i) => new Vector2(Number(i), Number(i + 1)) / WeaponGrip.PictureSize;
                var grip = new WeaponGrip { Kind = (WeaponKind)System.Enum.Parse(typeof(WeaponKind), parts[1], true), Size = Number(2), Hand = Point(3), Tip = Point(5), Share = parts.Length > 7 ? Number(7) : 0 };
                if (parts.Length >= 14)
                {
                    grip.StringFrom = Point(8);
                    grip.StringTo = Point(10);
                    grip.StringHalf = Number(12) / WeaponGrip.PictureSize;
                    int colour = int.Parse(parts[13], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    grip.StringColor = new Color32((byte)(colour >> 16), (byte)(colour >> 8), (byte)colour, 255);
                }
                read[parts[0]] = grip;
            }
            return read;
        }
    }
}
