using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The notice board at the edge of the road, between the library and the town hall: Garrick Thorn's contracts hang there. It is a Button, so the keyboard and the controller reach it like any
    /// other. Its picture is square like every other, with the long board at the bottom: only that part of it is drawn. Under it lies a soft shadow, so that it
    /// stands out from the grass.
    /// </summary>
    public sealed class TownBoard : Button
    {
        public const string Id = "notice_board", Title = "Notice Board";
        /// <summary>Where it stands, in pixels of the ground: on the grass behind the curb, where in every ground and at every level of the
        /// houses it covers no lantern, no door and not the reading desk of the library.</summary>
        internal static readonly Rect Place = new(827, 464, 150, 88.5f);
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
            var shadow = new Image { name = "town-board-shadow", image = Resources.Load<Texture2D>("Pachari/Contracts/notice_board_shadow"), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("town-board__shadow");
            Add(shadow);
            Add(Picture("Pachari/Contracts/notice_board"));
            Add(outline = Picture("Pachari/Contracts/notice_board_outline"));
            outline.name = "town-board-outline";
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
