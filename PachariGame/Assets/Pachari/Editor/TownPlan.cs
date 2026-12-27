using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The plan of the town for <see cref="TownPictures"/>: where each path ends at a door, how wide each house is when it is grand, and where the roads run.
    /// Everything is in pixels of the ground pictures (2508 wide, from the top left), measured in ground_rich.png. The three grounds have the same plan.
    /// </summary>
    public static class TownPlan
    {
        public const int Width = 2508, Height = 1408;

        public sealed class Lot
        {
            public string Id;
            /// <summary>The middle of the path where it reaches the trampled earth: the door step stands here.</summary>
            public Vector2 PathEnd;
            /// <summary>The middle of the trampled earth, from left to right.</summary>
            public float Middle;
            /// <summary>How wide the house is at level 5, without its shadow. The other levels keep the same scale.</summary>
            public float GrandWidth;
            /// <summary>The middle of the door step in the painted pictures of level 0 to 5, in their own pixels.</summary>
            public float[] Doors;
            /// <summary>So far behind the end of its path the house stands at least, at every level: the library makes room for the notice board (TownBoard).</summary>
            public int Back;
            /// <summary>So much trampled earth lies between the path and the house at this level.</summary>
            public int Yard(int level) => Mathf.Max(Yards[level], Back);
        }

        /// <summary>A house may leave the middle of its path by this much, so that it stands in the middle of its lot. The door step still lies on the path.</summary>
        public const float DoorSlack = 20f;

        /// <summary>The first levels are smaller, so they stand a little further back in their lot: so much trampled earth lies between the path and the house, by level.</summary>
        public static readonly int[] Yards = { 20, 16, 12, 8, 4, 0 };

        public static readonly IReadOnlyList<Lot> Lots = new[]
        {
            new Lot { Id = "town_hall", PathEnd = new(1232, 467), Middle = 1222, GrandWidth = 376, Doors = new[] { 490f, 484, 489, 497, 490, 486 } },
            new Lot { Id = "library", PathEnd = new(777, 495), Middle = 768, GrandWidth = 314, Doors = new[] { 480f, 461, 468, 477, 397, 389 }, Back = 22 },
            new Lot { Id = "inn", PathEnd = new(1709, 508), Middle = 1700, GrandWidth = 314, Doors = new[] { 548f, 543, 543, 543, 547, 553 } },
            new Lot { Id = "chapel", PathEnd = new(354, 523), Middle = 348, GrandWidth = 240, Doors = new[] { 480f, 477, 462, 468, 474, 470 } },
            new Lot { Id = "market", PathEnd = new(912, 850), Middle = 897, GrandWidth = 288, Doors = new[] { 480f, 470, 470, 470, 480, 520 } },
            new Lot { Id = "tavern", PathEnd = new(1583, 892), Middle = 1575, GrandWidth = 290, Doors = new[] { 480f, 451, 451, 449, 457, 410 } },
            new Lot { Id = "watchtower", PathEnd = new(173, 963), Middle = 192, GrandWidth = 110, Doors = new[] { 473f, 475, 468, 484, 480, 483 } },
            new Lot { Id = "blacksmith", PathEnd = new(2283, 963), Middle = 2258, GrandWidth = 266, Doors = new[] { 480f, 480, 480, 478, 480, 540 } },
            new Lot { Id = "bakery", PathEnd = new(1931, 1080), Middle = 1917, GrandWidth = 284, Doors = new[] { 458f, 497, 474, 468, 424, 380 } },
            new Lot { Id = "apothecary", PathEnd = new(554, 1090), Middle = 558, GrandWidth = 292, Doors = new[] { 480f, 468, 451, 436, 416, 356 } },
        };

        /// <summary>The middle of every burning lantern in the five grounds, x, y, x, y ..., in the order of TownPictures.Grounds.</summary>
        public static readonly IReadOnlyList<int[]> Lamps = new[]
        {
            new[] { 1370, 1169 },
            new[] { 1370, 1169, 578, 501, 1516, 511 },
            new[] { 1365, 1168, 578, 501, 1516, 511, 221, 318, 2164, 308, 1067, 886, 1427, 900, 313, 1010, 2192, 1013 },
            new[] { 80, 128, 2388, 122, 227, 333, 2103, 352, 128, 523, 2363, 567, 576, 484, 1903, 485, 1025, 466, 1421, 466, 1028, 668, 1412, 674, 1135, 866, 1307, 865, 313, 1010, 2192, 1013, 1149, 1148, 1375, 1154 },
            new[] { 80, 128, 2388, 122, 227, 333, 2103, 352, 128, 523, 2363, 567, 576, 484, 1903, 485, 1025, 466, 1421, 466, 1028, 668, 1412, 674, 1135, 866, 1307, 865, 364, 1000, 811, 1005, 1655, 1008, 2118, 1010, 100, 783, 2383, 798, 1149, 1148, 1375, 1154 },
        };

        public static Lot Find(string id) => Lots.FirstOrDefault(l => l.Id == id);

        /// <summary>The fire in the middle of the square, with its flames and sparks.</summary>
        public static readonly RectInt Fire = new(1170, 495, 120, 160);

        /// <summary>The door of a house with the first steps of the path before it. No other house may stand there.</summary>
        public static RectInt DoorOf(Lot lot) => new(Mathf.RoundToInt(lot.PathEnd.x) - 26, Mathf.RoundToInt(lot.PathEnd.y) - 54, 52, 90);

        /// <summary>The roads with their curbs, as polygons (x, y, x, y ...). The short paths to the doors belong to their houses (see <see cref="DoorOf"/>).</summary>
        public static readonly IReadOnlyList<int[]> Roads = new[]
        {
            // From the forest at the upper left down to the first fork
            new[] { 45, 95, 78, 190, 96, 290, 110, 380, 128, 450, 145, 500, 168, 533, 245, 535, 215, 497, 200, 450, 185, 400, 178, 350, 166, 290, 160, 180, 130, 140, 90, 105 },
            // Past the chapel and the library into the square
            new[] { 168, 533, 215, 497, 245, 535, 290, 560, 330, 573, 395, 575, 430, 587, 490, 583, 560, 565, 650, 550, 750, 545, 830, 545, 920, 552, 1000, 563, 1000, 660, 960, 637, 900, 622, 840, 612, 720, 613, 640, 622, 540, 640, 430, 643, 340, 635, 280, 618, 225, 590 },
            // The lane on the left, around the watchtower and the apothecary to the middle road
            new[] { 168, 533, 225, 590, 190, 607, 150, 637, 128, 675, 112, 715, 75, 780, 61, 800, 62, 850, 64, 900, 70, 925, 87, 950, 107, 970, 130, 985, 200, 1015, 240, 1035, 300, 1058, 350, 1070, 400, 1095, 450, 1115, 500, 1130, 600, 1132, 660, 1125,
                720, 1110, 780, 1090, 840, 1066, 900, 1040, 950, 1015, 1020, 970, 1100, 922, 1170, 890, 1170, 985, 1050, 1040, 950, 1095, 850, 1140, 700, 1190, 560, 1200, 400, 1180, 250, 1125, 130, 1065, 60, 1015, 20, 960, 8, 870, 20, 770, 50, 680, 100, 600 },
            // The branch to the market
            new[] { 887, 880, 905, 915, 940, 945, 1010, 968, 1040, 970, 1110, 922, 1050, 925, 1000, 912, 960, 885, 948, 866, 887, 866 },
            // From the square down to the crossing and out of the picture
            new[] { 1160, 750, 1160, 890, 1140, 970, 1175, 1020, 1195, 1080, 1205, 1180, 1160, 1408, 1325, 1408, 1325, 1200, 1315, 1110, 1295, 1050, 1275, 985, 1310, 960, 1275, 890, 1270, 750 },
            // The branch to the tavern
            new[] { 1265, 885, 1310, 905, 1360, 930, 1420, 945, 1480, 945, 1530, 930, 1553, 908, 1610, 908, 1600, 940, 1570, 965, 1510, 980, 1478, 995, 1290, 980 },
            // The lane on the right, around the bakery and the blacksmith up to the second fork
            new[] { 1290, 900, 1478, 995, 1520, 1020, 1580, 1045, 1640, 1068, 1700, 1092, 1760, 1110, 1830, 1125, 1880, 1132, 2000, 1125, 2060, 1110, 2120, 1085, 2180, 1062, 2240, 1035, 2262, 1005, 2320, 1003, 2350, 987, 2387, 957, 2408, 925, 2422, 880,
                2423, 800, 2398, 752, 2355, 700, 2300, 650, 2225, 600, 2150, 570, 2112, 562, 2145, 500, 2250, 530, 2300, 575, 2380, 640, 2440, 720, 2480, 800, 2490, 880, 2480, 950, 2440, 1010, 2350, 1060, 2250, 1100, 2100, 1160, 1900, 1195, 1700, 1170, 1500, 1100, 1350, 1010, 1270, 985 },
            // From the square past the inn to the upper right
            new[] { 1440, 560, 1500, 558, 1600, 565, 1680, 565, 1740, 565, 1760, 578, 1850, 575, 1950, 558, 2030, 535, 2070, 505, 2100, 460, 2125, 400, 2200, 250, 2400, 105, 2430, 130, 2260, 280, 2200, 390, 2175, 440, 2150, 500, 2160, 575, 2110, 565, 2050, 598, 1950, 622, 1850, 636, 1700, 640, 1600, 630, 1500, 632, 1450, 645 },
        };

        private static readonly Vector2 Square = new(1227, 627), SquareHalf = new(243, 150);

        /// <summary>Whether a road, a lane or the square runs here.</summary>
        public static bool IsRoad(float x, float y)
        {
            float dx = (x - Square.x) / SquareHalf.x, dy = (y - Square.y) / SquareHalf.y;
            return dx * dx + dy * dy <= 1f || Roads.Any(road => Holds(road, x, y));
        }

        private static bool Holds(int[] polygon, float x, float y)
        {
            bool inside = false;
            for (int i = 0, last = polygon.Length - 2; i < polygon.Length; last = i, i += 2)
            {
                float ax = polygon[i], ay = polygon[i + 1], bx = polygon[last], by = polygon[last + 1];
                if (ay > y != by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
            }
            return inside;
        }
    }
}
