using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pachari.Items;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// How a chest looks from the front while it opens: closed, with its lid half up, and open. Each kind can have its own three pictures in Resources Pachari/Chests,
    /// and a line in chests.txt that says where its hinge, its front wall, its feet and its lock are and how large the piece is that turns. A new kind needs nothing else.
    /// A kind without them opens as the plain wooden chest.
    /// </summary>
    internal sealed class ChestPictures
    {
        private const string Folder = "Pachari/Chests/", Plain = "chest";

        public Texture2D Closed, Half, Open;
        /// <summary>Parts of the square picture, from its top: the hinge, the upper edge of the front wall, the feet.</summary>
        public float Hinge, Rim, Feet;
        /// <summary>The middle of the lock, from the left and from the top.</summary>
        public Vector2 Lock;
        /// <summary>How large the round piece of the lock is that turns, as a part of the picture. 0: nothing turns (ice, a stone, a log), only the light comes out there.</summary>
        public float Turns;
        /// <summary>How far the upper part stretches while it opens: 1 as the lid of a chest, less for a stone or a log, which only break open.</summary>
        public float Stretch;
        /// <summary>Whether they are of this kind and not the plain ones.</summary>
        public bool IsOwn;

        private static Dictionary<string, float[]> lines;

        /// <summary>The kinds that have their own line, by the id of the item, and the plain one.</summary>
        public static IReadOnlyDictionary<string, float[]> Lines => lines ??= Read(Resources.Load<TextAsset>(Folder + "chests")?.text);

        public static bool HasOwn(string itemId) => itemId != null && itemId != Plain && Lines.ContainsKey(itemId);

        public static ChestPictures Of(ItemDefinition chest)
        {
            bool own = HasOwn(chest?.Id);
            string name = own ? chest.Id : Plain;
            var at = Lines[name];
            return new ChestPictures
            {
                Closed = Resources.Load<Texture2D>($"{Folder}{name}_closed"), Half = Resources.Load<Texture2D>($"{Folder}{name}_half"), Open = Resources.Load<Texture2D>($"{Folder}{name}_open"),
                Hinge = at[0], Rim = at[1], Feet = at[2], Lock = new Vector2(at[3], at[4]), Turns = at[5], Stretch = at.Length > 6 ? at[6] : 1f, IsOwn = own,
            };
        }

        internal static Dictionary<string, float[]> Read(string text) => (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(w => w[0], w => w.Skip(1).Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray());
    }
}
