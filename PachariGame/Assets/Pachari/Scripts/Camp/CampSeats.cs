using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>The four places in a camp. Each has a fixed tag and colour: P1 white, P2 blue, P3 red, P4 green.</summary>
    public static class CampSeats
    {
        public const int Count = 4;

        public static readonly Color[] Colors =
        {
            new Color32(240, 240, 244, 255), // P1 white
            new Color32(92, 156, 244, 255),  // P2 blue
            new Color32(232, 84, 78, 255),   // P3 red
            new Color32(98, 200, 104, 255),  // P4 green
        };

        private static readonly string[] Tags = { "P1", "P2", "P3", "P4" };

        public static string Tag(int seat) => seat >= 0 && seat < Count ? Tags[seat] : "";
        public static Color Color(int seat) => seat >= 0 && seat < Count ? Colors[seat] : UnityEngine.Color.white;
    }
}
