using System.Runtime.CompilerServices;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The painted signs that stand beside words: shop upgrades, achievements, titles, stances, kinds of damage, the More menu and the help. Each is found by the
    /// id of what it stands for, so a new name for a thing changes nothing here. The files are in Resources/Pachari/Signs; what has none is shown without.
    /// </summary>
    public static class Signs
    {
        public const string Folder = "Pachari/Signs/";

        public static Texture2D Of(string name) => Resources.Load<Texture2D>(Folder + name);

        /// <summary>"up.mining.speed.2" has the sign up_mining_speed: all steps of a line share one, and so does bank space in every skill.</summary>
        public static Texture2D Of(ToolUpgrade upgrade)
        {
            if (upgrade.IsBankSpace) return Of("up_bank");
            string line = upgrade.Id.Substring(0, upgrade.Id.LastIndexOf('.'));
            // Two are called like a bonus of Mastery and do the same.
            return line switch
            {
                "up.herbalism.double" => Resources.Load<Texture2D>(MasterySigns.Folder + "full_baskets"),
                "up.farming.speed" => Resources.Load<Texture2D>(MasterySigns.Folder + "rich_soil"),
                _ => Of(line.Replace('.', '_')),
            };
        }

        public static Texture2D Of(Achievement achievement) => Of("goal_" + achievement.Id);

        /// <summary>None for the stance against heavy blows.</summary>
        public static Texture2D Of(string style, Stance stance) => stance == Stance.HeavyBlows ? null : Of($"stance_{style}_{(stance == Stance.Attack ? "attack" : "guard")}");

        public static Texture2D Of(CombatDamageType type) => Of("damage_" + type.ToString().ToLowerInvariant());
        public static Texture2D AnyMagic => Of("damage_any_magic");
        /// <summary>The points of arrows and bolts.</summary>
        public static Texture2D Points(CombatDamageType type) => Of("points_" + type.ToString().ToLowerInvariant());

        internal static Image Picture(Texture2D sign, string style)
        {
            var image = new Image { image = sign, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList("sign");
            image.AddToClassList(style);
            return image;
        }

        /// <summary>
        /// Draws a sign into the free edge the styles leave on a button: before its words, or above them. No edge, no sign. It is drawn and not a child, because Unity
        /// measures the words of a button only if it has no children. Null takes it off.
        /// </summary>
        internal static void PutOn(Button button, Texture2D sign)
        {
            if (!drawn.TryGetValue(button, out var on))
            {
                if (sign == null) return;
                drawn.Add(button, on = new Drawn());
                button.generateVisualContent += on.Draw;
            }
            if (on.Sign == sign) return;
            on.Sign = sign;
            button.EnableInClassList("button--signed", sign != null);
            button.MarkDirtyRepaint();
        }

        internal static Texture2D On(Button button) => drawn.TryGetValue(button, out var on) ? on.Sign : null;

        private static readonly ConditionalWeakTable<Button, Drawn> drawn = new();
        private static readonly ushort[] Corners = { 0, 1, 2, 2, 3, 0 };

        private sealed class Drawn
        {
            private const float Least = 18f, Largest = 26f, Gap = 4f;
            public Texture2D Sign;

            public void Draw(MeshGenerationContext context)
            {
                var button = context.visualElement;
                var words = button.contentRect;
                bool isAbove = words.x < Least;
                float room = isAbove ? words.y : words.x;
                if (Sign == null || room < Least) return;
                float size = Mathf.Round(isAbove ? Mathf.Min(Largest, room - Gap) : Mathf.Min(Largest, room - Gap - 2f, button.layout.height - Gap));
                float left = Mathf.Round(isAbove ? words.center.x - size / 2f : room - Gap - size), top = Mathf.Round(isAbove ? room - size : (button.layout.height - size) / 2f);
                var mesh = context.Allocate(4, 6, Sign);
                var part = mesh.uvRegion;
                Vertex At(float x, float y) => new()
                {
                    position = new Vector3(left + x * size, top + y * size, Vertex.nearZ), tint = Color.white,
                    uv = new Vector2(part.x + x * part.width, part.y + (1f - y) * part.height),
                };
                mesh.SetAllVertices(new[] { At(0f, 0f), At(1f, 0f), At(1f, 1f), At(0f, 1f) });
                mesh.SetAllIndices(Corners);
            }
        }
    }
}
