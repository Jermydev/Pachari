using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The notice board on the square by the fire: Garrick Thorn's contracts hang there. It is a Button, so the keyboard and the controller reach it like any
    /// other. The picture is the board of the camp's requests until the town has one of its own (docs/ai_pictures.md).
    /// </summary>
    public sealed class TownBoard : Button
    {
        public const string Id = "notice_board", Title = "Notice Board";
        /// <summary>Where it stands, in pixels of the ground: on the edge of the square, which is free in every ground and at every level of the houses.</summary>
        internal static readonly Rect Place = new(1300, 632, 100, 100);
        /// <summary>The board itself in its picture, without the clear edge.</summary>
        private const float Edge = .07f;

        private readonly Image outline;

        public TownBoard()
        {
            name = "town-board";
            AddToClassList("town-board");
            tooltip = "";
            Add(Picture("Pachari/Friends/request_board"));
            Add(outline = Picture("Pachari/Contracts/notice_board_outline"));
            Tint = null;
        }

        private static Image Picture(string path)
        {
            var image = new Image { image = Resources.Load<Texture2D>(path), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList("town-board__picture");
            return image;
        }

        /// <summary>The colour of the line around it, or null for none.</summary>
        public Color? Tint
        {
            set
            {
                outline.style.display = value == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (value is { } colour) outline.tintColor = colour;
            }
        }

        /// <summary>Puts it on the ground, in parts of the picture.</summary>
        public void PutOn(Vector2 ground)
        {
            style.left = Length.Percent(Place.x / ground.x * 100f);
            style.top = Length.Percent(Place.y / ground.y * 100f);
            style.width = Length.Percent(Place.width / ground.x * 100f);
            style.height = Length.Percent(Place.height / ground.y * 100f);
        }

        internal static Rect BodyOn(Vector2 ground)
        {
            float cut = Place.width * Edge;
            return new Rect((Place.x + cut) / ground.x, (Place.y + cut) / ground.y, (Place.width - 2f * cut) / ground.x, (Place.height - 2f * cut) / ground.y);
        }
    }
}
