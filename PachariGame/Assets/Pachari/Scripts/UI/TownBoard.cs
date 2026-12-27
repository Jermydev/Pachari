using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The notice board on the square by the fire: Garrick Thorn's contracts hang there. It is a Button, so the keyboard and the controller reach it like any
    /// other. Its picture is square like every other, with the long board at the bottom: only that part of it is drawn.
    /// </summary>
    public sealed class TownBoard : Button
    {
        public const string Id = "notice_board", Title = "Notice Board";
        /// <summary>Where it stands, in pixels of the ground: on the square, just in front of the fire, which is free in every ground and at every level of the houses.</summary>
        internal static readonly Rect Place = new(1226, 644, 170, 100);
        /// <summary>The part of the square picture that is drawn: its whole width, from the bottom up to the shape of <see cref="Place"/>.</summary>
        private static readonly Rect Part = new(0f, 0f, 1f, Place.height / Place.width);
        /// <summary>The board itself in that part, without the clear edge.</summary>
        private static readonly Rect Body = Rect.MinMaxRect(.026f, .14f, .976f, .93f);

        private readonly Image outline;

        public TownBoard()
        {
            name = "town-board";
            AddToClassList("town-board");
            tooltip = "";
            Add(Picture("Pachari/Contracts/notice_board"));
            Add(outline = Picture("Pachari/Contracts/notice_board_outline"));
            Tint = null;
        }

        private static Image Picture(string path)
        {
            var image = new Image { image = Resources.Load<Texture2D>(path), scaleMode = ScaleMode.ScaleToFit, uv = Part, pickingMode = PickingMode.Ignore };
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

        internal static Rect BodyOn(Vector2 ground) => new((Place.x + Body.x * Place.width) / ground.x, (Place.y + Body.y * Place.height) / ground.y,
            Body.width * Place.width / ground.x, Body.height * Place.height / ground.y);
    }
}
