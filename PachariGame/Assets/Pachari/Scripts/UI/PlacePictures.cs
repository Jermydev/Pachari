using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The picture of each place to fight at. It shows the place and never a monster that lives there. It lies in Resources/Pachari/Places/(id of the place).
    /// Until there are paintings these are the parts of the treasure maps that Cuts names, cut out beforehand (256 pixels): the page shows all places at once,
    /// and with the whole maps it held 23 MB for that. A painting takes the place of its file; nothing else has to change. Without a file the map is used.
    /// </summary>
    public static class PlacePictures
    {
        public const float MapWidth = 768f, MapHeight = 512f;

        /// <summary>The square part of each map, in its pixels from the top left. After a change here cut the file in Places again. Never the red cross of the treasure.</summary>
        public static readonly IReadOnlyDictionary<string, (int size, int x, int y)> Cuts = new Dictionary<string, (int, int, int)>
        {
            ["goblin_forest"] = (260, 60, 15),
            ["blight_acres"] = (250, 470, 10),
            ["bandit_trail"] = (250, 105, 70),
            ["misty_marsh"] = (256, 225, 180),
            ["ancient_caves"] = (255, 70, 0),
            ["ember_crater"] = (300, 165, 5),
            ["sunken_ruins"] = (260, 150, 125),
            ["spiritwood"] = (270, 75, 15),    // the old tree; the stag on the hill lives there
            ["obsidian_citadel"] = (300, 400, 0),
            ["voidreach"] = (270, 250, 112),   // under the eye in the sky, which is one of its monsters
            ["starfall_summit"] = (300, 120, 5),
        };

        public static void Show(Image image, string placeId)
        {
            image.scaleMode = ScaleMode.StretchToFill; // the part and its frame are both square, whatever size the map was brought in with
            if (Resources.Load<Texture2D>("Pachari/Places/" + placeId) is { } painting)
            {
                (image.image, image.uv) = (painting, new Rect(0, 0, 1, 1));
                return;
            }
            image.image = Resources.Load<Texture2D>("Pachari/Maps/" + placeId);
            image.uv = Cuts.TryGetValue(placeId, out var cut) ? PartOf(cut.size, cut.x, cut.y) : new Rect(.2f, .1f, .53f, .8f);
        }

        // Pictures count from the bottom.
        private static Rect PartOf(int size, int x, int y) => new(x / MapWidth, 1f - (y + size) / MapHeight, size / MapWidth, size / MapHeight);
    }
}
