using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.UI
{
    // The grounds of the town: every tree, bush and tuft of grass leans in the wind as a whole, and the lanterns swing on their posts. Roads, fences and posts stand still.
    public static partial class LivingScenes
    {
        private static readonly Dictionary<string, LivingScene> Town = new()
        {
            ["town_ground_poor"] = Ground(true, new[] { new SceneLight(LightKind.Fire, 1227f, 590f, 460f, 1f, Fire), Post(1370f, 1169f, 1) }, ScenePiece.Swing(1370.2f, 1126f, 72f, 3.5f, 2.8f)),
            ["town_ground_1"] = Ground(true, new[] { new SceneLight(LightKind.Fire, 1227f, 590f, 460f, 1f, Fire), Post(1370f, 1169f, 1), Post(578f, 501f, 2), Post(1516f, 511f, 3) }, ScenePiece.Swing(1370.2f, 1126f, 72f, 3.5f, 2.8f), ScenePiece.Swing(578.4f, 460f, 72f, 3.5f, 3.3f), ScenePiece.Swing(1516.5f, 468f, 72f, 3.5f, 3.8f)),
            ["town_ground_mid"] = Ground(false, new[] { new SceneLight(LightKind.Fire, 1227f, 590f, 460f, 1f, Fire), Post(1365f, 1168f, 1), Post(578f, 501f, 2), Post(1516f, 511f, 3), Post(221f, 318f, 4), Post(2164f, 308f, 5), Post(1067f, 886f, 6), Post(1427f, 900f, 7), Post(313f, 1010f, 8), Post(2192f, 1013f, 9) }, ScenePiece.Swing(1366f, 1128f, 72f, 3.5f, 2.8f), ScenePiece.Swing(578.4f, 460f, 72f, 3.5f, 3.3f), ScenePiece.Swing(1516.5f, 468f, 72f, 3.5f, 3.8f), ScenePiece.Swing(221f, 279f, 72f, 3.5f, 3f), ScenePiece.Swing(2165f, 267f, 72f, 3.5f, 3.5f), ScenePiece.Swing(1066.3f, 847f, 72f, 3.5f, 2.7f), ScenePiece.Swing(1427.7f, 859f, 72f, 3.5f, 3.2f), ScenePiece.Swing(312.6f, 968f, 72f, 3.5f, 3.7f), ScenePiece.Swing(2192.8f, 971f, 72f, 3.5f, 2.9f)),
            ["town_ground_3"] = Ground(false, new[] { new SceneLight(LightKind.Fire, 1227f, 590f, 460f, 1f, Fire), Post(80f, 128f, 0), Post(2388f, 122f, 0), Post(227f, 333f, 1), Post(2103f, 352f, 2), Post(128f, 523f, 3), Post(2363f, 567f, 4), Post(576f, 484f, 5), Post(1903f, 485f, 6), Post(1025f, 466f, 7), Post(1421f, 466f, 8), Post(1028f, 668f, 9), Post(1412f, 674f, 10), Post(1135f, 866f, 11), Post(1307f, 865f, 12), Post(313f, 1010f, 13), Post(2192f, 1013f, 14), Post(1149f, 1148f, 15), Post(1375f, 1154f, 16) }, ScenePiece.Swing(228.2f, 292f, 72f, 3.5f, 2.8f), ScenePiece.Swing(2104.4f, 312f, 72f, 3.5f, 3.3f), ScenePiece.Swing(127.4f, 481f, 72f, 3.5f, 3.8f), ScenePiece.Swing(2365f, 526f, 72f, 3.5f, 3f), ScenePiece.Swing(577.2f, 443f, 72f, 3.5f, 3.5f), ScenePiece.Swing(1905.2f, 445f, 72f, 3.5f, 2.7f), ScenePiece.Swing(1025f, 423f, 72f, 3.5f, 3.2f), ScenePiece.Swing(1424.6f, 423f, 72f, 3.5f, 3.7f), ScenePiece.Swing(1028.8f, 627f, 72f, 3.5f, 2.9f), ScenePiece.Swing(1414f, 629f, 72f, 3.5f, 3.4f), ScenePiece.Swing(1136f, 824f, 72f, 3.5f, 2.6f), ScenePiece.Swing(1308.4f, 825f, 72f, 3.5f, 3.1f), ScenePiece.Swing(312.6f, 968f, 72f, 3.5f, 3.6f), ScenePiece.Swing(2192.8f, 971f, 72f, 3.5f, 2.8f), ScenePiece.Swing(1150.6f, 1109f, 72f, 3.5f, 3.3f), ScenePiece.Swing(1376.2f, 1116f, 72f, 3.5f, 3.8f)),
            ["town_ground_rich"] = Ground(false, new[] { new SceneLight(LightKind.Fire, 1227f, 590f, 460f, 1f, Fire), Post(80f, 128f, 0), Post(2388f, 122f, 0), Post(227f, 333f, 1), Post(2103f, 352f, 2), Post(128f, 523f, 3), Post(2363f, 567f, 4), Post(576f, 484f, 5), Post(1903f, 485f, 6), Post(1025f, 466f, 7), Post(1421f, 466f, 8), Post(1028f, 668f, 9), Post(1412f, 674f, 10), Post(1135f, 866f, 11), Post(1307f, 865f, 12), Post(364f, 1000f, 13), Post(811f, 1005f, 14), Post(1655f, 1008f, 15), Post(2118f, 1010f, 16), Post(100f, 783f, 17), Post(2383f, 798f, 18), Post(1149f, 1148f, 19), Post(1375f, 1154f, 20) }, ScenePiece.Swing(228.2f, 292f, 72f, 3.5f, 2.8f), ScenePiece.Swing(2104.4f, 312f, 72f, 3.5f, 3.3f), ScenePiece.Swing(127.4f, 481f, 72f, 3.5f, 3.8f), ScenePiece.Swing(2365f, 526f, 72f, 3.5f, 3f), ScenePiece.Swing(577.2f, 443f, 72f, 3.5f, 3.5f), ScenePiece.Swing(1905.2f, 445f, 72f, 3.5f, 2.7f), ScenePiece.Swing(1025f, 423f, 72f, 3.5f, 3.2f), ScenePiece.Swing(1424.6f, 423f, 72f, 3.5f, 3.7f), ScenePiece.Swing(1028.8f, 627f, 72f, 3.5f, 2.9f), ScenePiece.Swing(1414f, 629f, 72f, 3.5f, 3.4f), ScenePiece.Swing(1136f, 824f, 72f, 3.5f, 2.6f), ScenePiece.Swing(1308.4f, 825f, 72f, 3.5f, 3.1f), ScenePiece.Swing(363f, 959f, 72f, 3.5f, 3.6f), ScenePiece.Swing(814.8f, 967f, 72f, 3.5f, 2.8f), ScenePiece.Swing(1662.4f, 971f, 72f, 3.5f, 3.3f), ScenePiece.Swing(2118.4f, 969f, 72f, 3.5f, 3.8f), ScenePiece.Swing(107f, 743f, 72f, 3.5f, 3f), ScenePiece.Swing(2386f, 756f, 72f, 3.5f, 3.5f), ScenePiece.Swing(1150.6f, 1109f, 72f, 3.5f, 2.7f), ScenePiece.Swing(1376.2f, 1116f, 72f, 3.5f, 3.2f)),
        };

        /// <param name="wild">The first two grounds still have high grass.</param>
        private static LivingScene Ground(bool wild, SceneLight[] lights, params ScenePiece[] lanterns) => new()
        {
            Zones = new[]
            {
                MoveZone.Bend(3.2f, 5.6f),                                                         // the trees
                MoveZone.Bend(2.8f, 4.2f),                                                         // ferns, bushes and flowers
                MoveZone.Sway(0f, 0f, 1.1f, 260f, 190f, .12f, .8f),                                // the meadow: only light runs over it
            }.Concat(wild ? new[] { MoveZone.Bend(5f, 3.4f) } : System.Array.Empty<MoveZone>()) // the high grass
             .Append(MoveZone.Flame(562f, 623f, 2.5f, 6f, 2.6f, 7f, 14f, .2f).On(2f, 1205f, 562f)).ToArray(), // the camp fire
            Pieces = lanterns,
            Lights = lights, // on roads and grass around the camp fire and the lanterns
        };

        private static SceneLight Post(float x, float y, int piece) => new(LightKind.Lamp, x, y, 250f, 1f, new Color(1f, .72f, .32f), .02f, piece);
    }
}
