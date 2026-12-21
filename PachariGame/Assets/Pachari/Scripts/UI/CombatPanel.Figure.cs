using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The player's own figure in a fight. Its class picture wears armour and holds a weapon, so it is only shown to a player who
    /// has both on. Everybody else is a plain figure in a shirt, with just the pieces on it that are really worn.
    /// </summary>
    public sealed partial class CombatPanel
    {
        /// <summary>The poses of the plain figure: Resources Pachari/Frontier/plain_0 to plain_3.</summary>
        internal const string PlainFigure = "plain";
        // The figure is drawn on 64 by 64 squares. How far each pose leans, and where its front hand is.
        private const float Squares = 64f;
        private static readonly float[] Lean = { 0, -2, 3, 0 };
        private static readonly Vector2[] Hand = { new(48, 30), new(47, 30), new(56, 27), new(49, 32) };

        private sealed class WornPiece { public Image Picture; public EquipmentSlot Slot; public bool Shield; public float X, Y, Size, LeanPart; }

        private VisualElement wornLayer;
        private WornPiece[] wornPieces;
        private bool plainFigure;
        private int shownPose = -1;
        private string shownFigure, shownStyle;

        /// <summary>Which pictures show this player: the class ones when a weapon and body armour are worn, the plain ones when not.</summary>
        internal static string FigureFor(CombatManager combat, string style) =>
            string.IsNullOrEmpty(combat.GetEquippedItemId(style, EquipmentSlot.Tool)) || string.IsNullOrEmpty(combat.GetEquippedItemId(style, EquipmentSlot.Chest))
                ? PlainFigure : style;

        private void BuildWornLayer()
        {
            wornLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            wornLayer.style.position = Position.Absolute;
            wornLayer.style.left = wornLayer.style.right = wornLayer.style.top = wornLayer.style.bottom = 0;
            WornPiece Piece(EquipmentSlot slot, float x, float y, float size, float lean, bool shield = false, float wide = 1)
            {
                var picture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                picture.style.position = Position.Absolute;
                picture.style.width = picture.style.height = Length.Percent(size / Squares * 100);
                // Armour is painted looking to the left, and this figure looks to the right. His legs stand apart, so what they wear is wider.
                if (slot != EquipmentSlot.Tool) picture.style.scale = new Scale(new Vector3(-wide, 1, 1));
                wornLayer.Add(picture);
                return new WornPiece { Picture = picture, Slot = slot, Shield = shield, X = x, Y = y, Size = size, LeanPart = lean };
            }
            // From the back to the front.
            wornPieces = new[]
            {
                Piece(EquipmentSlot.Legs, 32.5f, 51, 24, .3f, wide: 1.35f),
                Piece(EquipmentSlot.Boots, 33, 57, 18, 0, wide: 1.5f),
                Piece(EquipmentSlot.Chest, 33, 34, 27, .8f),
                Piece(EquipmentSlot.Helmet, 35, 13, 28, 1),
                Piece(EquipmentSlot.Tool, 40, 37, 17, 1, shield: true),
                Piece(EquipmentSlot.Tool, 0, 0, 24, 0),
            };
            playerPortrait.Add(wornLayer);
        }

        // With every refresh of the page: the right pictures for the style and for what is worn.
        private void DressFigure(string style)
        {
            if (wornLayer == null) BuildWornLayer();
            string figure = FigureFor(combat, style);
            plainFigure = figure == PlainFigure;
            if (shownFigure != figure || shownStyle != style)
            {
                shownFigure = figure;
                shownStyle = style;
                playerPoses = SkillPoses.Load(figure);
                shownPose = -1;
            }
            wornLayer.style.display = plainFigure ? DisplayStyle.Flex : DisplayStyle.None;
            if (!plainFigure) return;
            foreach (var piece in wornPieces)
            {
                bool usable = !piece.Shield || style == "melee";
                var item = usable ? database?.FindItem(combat.GetEquippedItemId(piece.Shield ? "defence" : style, piece.Slot)) : null;
                if (piece.Picture.image != item?.Icon) piece.Picture.image = item?.Icon;
                piece.Picture.style.display = item == null ? DisplayStyle.None : DisplayStyle.Flex;
                // The pictures point different ways: a sword's blade down to the left, a bow's back up to the left, a staff's head up to the right.
                if (piece.Slot == EquipmentSlot.Tool && !piece.Shield && item != null)
                    piece.Picture.style.rotate = new Rotate(style == "ranged" ? 135 : item.Id.EndsWith("_sword", System.StringComparison.Ordinal) ? 180 : 0);
            }
            PlaceWorn(Mathf.Max(0, shownPose));
        }

        /// <summary>A block is drawn with the shield up, so only for a player in armour who has one.</summary>
        private bool HasGuardPose => !plainFigure && shownFigure == "melee" && !string.IsNullOrEmpty(combat.GetEquippedItemId("defence", EquipmentSlot.Tool));

        private void PlaceWorn(int pose)
        {
            if (!plainFigure || pose == shownPose) return;
            shownPose = pose;
            foreach (var piece in wornPieces)
            {
                bool weapon = piece.Slot == EquipmentSlot.Tool && !piece.Shield;
                // A blade or a staff is held near its lower end, a bow in the middle.
                float grip = shownStyle == "melee" ? 7 : shownStyle == "magic" ? 3 : 0;
                float x = weapon ? Hand[pose].x + grip : piece.X + Lean[pose] * piece.LeanPart, y = weapon ? Hand[pose].y - grip : piece.Y;
                piece.Picture.style.left = Length.Percent((x - piece.Size / 2) / Squares * 100);
                piece.Picture.style.top = Length.Percent((y - piece.Size / 2) / Squares * 100);
            }
        }
    }
}
