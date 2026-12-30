using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    // The pages of gathering, crafting and fighting.
    public static partial class LivingScenes
    {
        private static readonly Dictionary<string, LivingScene> Skills = new()
        {
            // The crater at night, on the card where its ore is mined: small white shooting stars fly behind the mountains.
            ["quarry_crater"] = new LivingScene { Stars = new SceneStars(new Rect(236f, -12f, 551f, 56f), 529f, size: 1.15f) },
            ["woodcutting"] = new LivingScene
            {
                Cell = 4f,
                Zones = new[] { MoveZone.Shine(.5f, .4f, 60f, 60f, 1f, .1f, .4f), MoveZone.Glass() },            // fireflies
                Pieces = new[]
                {
                    ScenePiece.Branch(110f, 0f, 336f, 86f, 100f, 5f, 4.2f), ScenePiece.Branch(242f, 108f, 530f, 206f, 100f, 6f, 4.6f), // the branches of the firs
                    ScenePiece.Branch(1404f, 56f, 1086f, 202f, 110f, 6f, 4.8f), ScenePiece.Branch(1548f, 110f, 1364f, 220f, 120f, 5f, 4.4f), ScenePiece.Branch(1290f, 290f, 1090f, 376f, 90f, 5f, 4.1f),
                    ScenePiece.Swing(1366f, 288f, 172f, 3f, 3.4f),                             // the lantern
                    ScenePiece.Branch(0f, 830f, 96f, 664f, 100f, 5f, 3.6f), ScenePiece.Branch(0f, 822f, 156f, 786f, 80f, 5f, 3.8f), ScenePiece.Branch(0f, 846f, 160f, 886f, 90f, 5f, 4f), // ferns
                    ScenePiece.Plant(248f, 790f, 134f, 170f, 5f, 3.9f), ScenePiece.Plant(908f, 902f, 82f, 90f, 3f, 3.5f), ScenePiece.Plant(996f, 860f, 76f, 80f, 3f, 3.7f), ScenePiece.Plant(1490f, 872f, 100f, 100f, 4f, 3.8f),
                },
                Lights = new[] { new SceneLight(LightKind.Lamp, 1367f, 405f, 420f, 1f, Lamp, .02f, 6).On(12f, 3.2f, 0f, 96f, 32f, 2f) },
                Veils = new[] { SceneVeil.Mist(9f, 210f, .5f, Rgb(44, 62, 116), .42f, .8f, 4f) },

            },
            ["mining"] = new LivingScene
            {
                Cell = 6f,
                Zones = new[]
                {
                    MoveZone.Shine(.12f, .1f, 70f, 60f, .9f, .1f, .5f),                        // the crystals
                    MoveZone.Shine(.45f, .3f, 34f, 34f, .5f, .2f, .6f),                        // ore that catches the light
                    MoveZone.Glass(),                                                          // the lanterns and the small candles
                },
                Pieces = new[] { ScenePiece.Swing(1347f, 51f, 212f, 2.6f, 3.4f) }, // the big lantern
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 1347f, 202f, 420f, 1f, Lamp, .02f, 1).On(12f, 3.5f, 0.1f, 104f, 40f, 1.5f), new SceneLight(LightKind.Lamp, 133f, 258f, 170f, 1f, Lamp), new SceneLight(LightKind.Lamp, 270f, 291f, 130f, 1f, Lamp),
                    new SceneLight(LightKind.Glow, 1457f, 572f, 170f, .8f, new Color(.25f, .7f, 1f)),
                },
                Veils = new[] { SceneVeil.Mist(8f, 260f, .35f, Rgb(44, 48, 66), .44f, .8f, 6f) },

            },
            ["herbalism"] = new LivingScene
            {
                Cell = 4f,
                Zones = new[] { MoveZone.Flame(246f, 268f, 1.2f, 2.6f, 3.2f, 2f, 4f, .3f).On(3.75f, 272f, 246f) }, // the flame of the lamp
                Pieces = new[]
                {
                    ScenePiece.Swing(78f, 114f, 154f, 1.8f, 3.6f), ScenePiece.Swing(138f, 118f, 112f, 2.2f, 3.2f), ScenePiece.Swing(181f, 118f, 108f, 2.2f, 3f), ScenePiece.Swing(220f, 116f, 112f, 2.2f, 3.4f), // herbs hung up to dry
                    ScenePiece.Swing(274f, 98f, 90f, 2.6f, 3.3f), ScenePiece.Swing(349f, 142f, 82f, 3f, 3.2f),    // leaves and vines
                    ScenePiece.Swing(1090f, -4f, 74f, 2.5f, 3.6f), ScenePiece.Swing(1178f, 22f, 88f, 2.5f, 3.3f), ScenePiece.Swing(1216f, -4f, 58f, 3f, 3f), ScenePiece.Swing(1286f, 40f, 112f, 2.2f, 3.7f),
                    ScenePiece.Swing(1336f, 34f, 62f, 3f, 3.1f), ScenePiece.Swing(1370f, -6f, 70f, 2.5f, 3.4f),
                    ScenePiece.Plant(38f, 724f, 200f, 100f, 6f, 4.4f), // the lilies
                    ScenePiece.Plant(284f, 814f, 114f, 70f, 3.5f, 3.8f), ScenePiece.Plant(338f, 814f, 120f, 70f, 3.5f, 3.6f), ScenePiece.Plant(382f, 810f, 80f, 60f, 3f, 3.4f), // the beds
                    ScenePiece.Plant(270f, 952f, 94f, 70f, 3f, 3.5f), ScenePiece.Plant(337f, 940f, 92f, 60f, 3f, 3.7f), ScenePiece.Plant(392f, 928f, 88f, 60f, 3f, 3.4f),
                    ScenePiece.Plant(1096f, 898f, 160f, 110f, 4.5f, 4.1f), ScenePiece.Plant(1208f, 922f, 134f, 70f, 4f, 3.7f), ScenePiece.Plant(1256f, 932f, 128f, 60f, 4f, 3.9f), ScenePiece.Plant(1292f, 918f, 102f, 60f, 3.5f, 3.6f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 275f, 256f, 260f, 1f, Lamp), new SceneLight(LightKind.Glow, 104f, 645f, 110f, .5f, Lamp), new SceneLight(LightKind.Glow, 104f, 878f, 150f, .6f, Lamp),
                    new SceneLight(LightKind.Glow, 1455f, 792f, 150f, .6f, Lamp), new SceneLight(LightKind.Glow, 1385f, 868f, 130f, .6f, Lamp),
                },
                Veils = new[] { SceneVeil.Mist(9f, 200f, .45f, Rgb(40, 72, 104), .42f, .8f, 4f) },

            },
            ["farming"] = new LivingScene
            {
                Cell = 6f,
                Zones = new[] { MoveZone.Clouds(0f, 110f, 14f, 260f, 110f, .4f), MoveZone.Glass(18f) },                 // the night clouds
                Pieces = new[]
                {
                    ScenePiece.Swing(368f, 103f, 122f, 3f, 3.1f), ScenePiece.Swing(1376f, 104f, 124f, 3f, 3.3f), // the lanterns
                    ScenePiece.Plant(64f, 510f, 82f, 60f, 3.5f, 3.4f), ScenePiece.Plant(122f, 494f, 72f, 60f, 3.5f, 3.6f), ScenePiece.Plant(184f, 478f, 60f, 60f, 3f, 3.2f), // the beds
                    ScenePiece.Plant(44f, 756f, 78f, 70f, 4f, 3.7f), ScenePiece.Plant(116f, 732f, 80f, 70f, 4f, 3.5f), ScenePiece.Plant(192f, 709f, 80f, 70f, 4f, 3.9f),
                    ScenePiece.Branch(396f, 0f, 552f, 78f, 90f, 4f, 4.1f),                     // leaves of the tree over the fence
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 368f, 183f, 300f, 1f, Lamp, .02f, 1).On(13f, 4.4f, 0f, 64f, 24f, 1f), new SceneLight(LightKind.Lamp, 1377f, 192f, 300f, 1f, Lamp, .02f, 2).On(12f, 3.2f, 0f, 64f, 32f, 1f), new SceneLight(LightKind.Lamp, 1440f, 815f, 320f, 1f, Lamp),
                    new SceneLight(LightKind.Lamp, 150f, 205f, 180f, .7f, Lamp),
                },

            },
            ["hunting"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Smoke(.1f, -.4f, 40f, 24f, .4f),                                // smoke from the hut
                    MoveZone.Shine(.5f, .4f, 60f, 60f, 1f, .1f, .4f),                          // fireflies
                    MoveZone.Clouds(0f, 70f, 9f, 120f, 60f, .4f),                               // clouds before the moon
                    MoveZone.Glass(), // the lanterns and the windows
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(181f, 425f, 104f, 3f, 3.1f),                              // the lantern
                    ScenePiece.Branch(1130f, 104f, 1376f, 140f, 70f, 5f, 4.4f), ScenePiece.Branch(1500f, 28f, 1362f, 80f, 60f, 4f, 3.9f), ScenePiece.Branch(1598f, 172f, 1506f, 228f, 50f, 4f, 3.7f), ScenePiece.Branch(1608f, 236f, 1508f, 312f, 60f, 4f, 4.1f), // branches before the sky
                    ScenePiece.Plant(146f, 672f, 128f, 90f, 5f, 3.8f), ScenePiece.Plant(240f, 932f, 72f, 74f, 3f, 3.5f), ScenePiece.Plant(1545f, 944f, 124f, 74f, 4f, 3.9f), // ferns
                    ScenePiece.Plant(1445f, 906f, 92f, 46f, 3.5f, 3.6f), ScenePiece.Plant(1191f, 692f, 74f, 40f, 3f, 3.4f), ScenePiece.Plant(1441f, 710f, 130f, 44f, 4f, 4f),
                    ScenePiece.Swing(302f, 308f, 30f, 3.5f, 2.6f), // the small lantern of the porch
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 180f, 490f, 380f, 1f, Lamp, .02f, 1).On(13f, 3.5f, 0f, 88f, 24f, 1f), new SceneLight(LightKind.Lamp, 196f, 312f, 110f, .8f, Lamp), new SceneLight(LightKind.Lamp, 232f, 243f, 90f, .8f, Lamp),
                    new SceneLight(LightKind.Lamp, 302f, 325f, 120f, 1f, Lamp, .02f, 12).On(3f, .9f, 0f, 60f, 14f, 1.5f), new SceneLight(LightKind.Glow, 1495f, 130f, 260f, .3f, new Color(.7f, .75f, 1f)),
                },
                Veils = new[] { SceneVeil.Mist(9f, 200f, .55f, Rgb(84, 88, 160), .42f, .8f, 2f) },

            },
            ["woodworking"] = new LivingScene
            {
                Cell = 5.9f,
                Zones = new[] { MoveZone.Glass(18f) },                                         // the lantern
                Pieces = new[]
                {
                    ScenePiece.Swing(1283f, 0f, 292f, 2.6f, 3.6f),                            // the lantern on its chain
                    // The leaves at the window, each on its own stem.
                    ScenePiece.Swing(90f, 148f, 52f, 5f, 3.1f), ScenePiece.Swing(78f, 214f, 50f, 5f, 2.8f), ScenePiece.Swing(38f, 266f, 46f, 5f, 3.3f), ScenePiece.Swing(34f, 350f, 48f, 5f, 2.9f),
                    ScenePiece.Swing(30f, 430f, 92f, 3f, 3.4f), ScenePiece.Swing(22f, 546f, 74f, 4f, 3f), ScenePiece.Swing(44f, 28f, 62f, 4f, 3.2f), ScenePiece.Swing(108f, 38f, 52f, 4f, 2.8f),
                    ScenePiece.Swing(154f, 40f, 58f, 4f, 3f), ScenePiece.Swing(60f, 100f, 80f, 3f, 3.5f), ScenePiece.Swing(22f, 156f, 54f, 5f, 2.7f),
                },
                Lights = new[] { new SceneLight(LightKind.Lamp, 1285f, 215f, 640f, 1f, Lamp, .02f, 1).On(9f, 3.6f, 0f, 190f, 50f), new SceneLight(LightKind.Glow, 130f, 250f, 240f, .5f, new Color(.4f, .6f, 1f)) },
                Veils = new[] { SceneVeil.Rays(1.4f, 130f, .3f, Rgb(60, 84, 130), -.55f, 6f) },

            },
            ["cooking"] = new LivingScene
            {
                Cell = 6.1f,
                Zones = new[]
                {
                    MoveZone.Flame(350f, 545f, 2f, 6f, 2.8f, 2.4f, 6f, .35f),                  // the fire under the kettle
                    MoveZone.Shine(.5f, .9f, 22f, 16f, .55f, .02f, .2f),                       // its embers
                    MoveZone.Shine(.4f, .7f, 60f, 40f, .4f, .1f, .5f),                         // the heat in the oven
                    MoveZone.Glass(), // the lantern
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(326f, 62f, 174f, 3f, 3.2f),                               // the lantern
                    ScenePiece.Swing(989f, 28f, 212f, .9f, 3.3f), ScenePiece.Swing(1072f, 28f, 146f, 1.3f, 2.9f), ScenePiece.Swing(1129f, 28f, 192f, 1f, 3.2f), ScenePiece.Swing(1170f, 28f, 126f, 1.4f, 2.8f), // pans
                    ScenePiece.Swing(1276f, 30f, 206f, 1.7f, 3.6f), ScenePiece.Swing(1364f, 30f, 210f, 1.7f, 3.4f), ScenePiece.Swing(1448f, 30f, 220f, 1.7f, 3.8f), // herbs hung up to dry
                    ScenePiece.Swing(188f, 142f, 41f, 4f, 3.2f), ScenePiece.Swing(136f, 184f, 44f, 4f, 2.8f), ScenePiece.Swing(135f, 208f, 86f, 4f, 3.2f), ScenePiece.Swing(104f, 138f, 44f, 4f, 2.9f),
                    ScenePiece.Swing(178f, 145f, 48f, 4f, 3.1f), ScenePiece.Swing(190f, 176f, 50f, 5f, 2.7f), ScenePiece.Swing(166f, 60f, 54f, 3f, 3.3f), ScenePiece.Swing(148f, 90f, 64f, 3f, 3f),
                    ScenePiece.Swing(62f, 64f, 52f, 3f, 3.1f), // the leaves of the vine
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Fire, 107f, 500f, 560f, 1f, Fire), new SceneLight(LightKind.Fire, 1385f, 410f, 380f, .8f, Fire), new SceneLight(LightKind.Lamp, 322f, 180f, 330f, 1f, Lamp, .02f, 1).On(2.9f, 0.3f, 0f, 104f, 32f, 2f),
                    new SceneLight(LightKind.Fire, 250f, 960f, 420f, .6f, Fire, 0f), new SceneLight(LightKind.Fire, 1290f, 640f, 300f, .5f, Fire, 0f),
                },

            },
            ["alchemy"] = new LivingScene
            {
                Cell = 5.9f,
                Zones = new[]
                {
                    MoveZone.Shine(.1f, .3f, 60f, 30f, .8f, .1f, .5f),                         // what glows in the bottles
                    MoveZone.Bubbles(352f, 422f, 5.78f, 4.8f, .9f, Rgb(130, 250, 226), 4.5f, 3f, 1.1f),   // the round flask on the left
                    MoveZone.Bubbles(400f, 427f, 5.8f, 160f, 400f, Rgb(255, 126, 120), 2.8f, 3f, .8f), // the red and the yellow one beside it
                    MoveZone.Bubbles(406f, 427f, 5.8f, 218f, 400f, Rgb(255, 226, 120), 2.6f, 3f, .5f),
                    MoveZone.Bubbles(276f, 304f, 5.85f, 4.5f, 1.7f, Rgb(170, 255, 240), 3f, 4f, .9f),  // the flask on the right
                    MoveZone.Bubbles(417f, 451f, 5.85f, 1.3f, 3.7f, Rgb(255, 126, 140), 3f, 3f, .8f), // the red one under it
                    MoveZone.Bubbles(803f, 837f, 5.9f, 2.5f, 5.2f, Rgb(176, 255, 242), 3.2f, 4f, 1.1f),   // the big flask
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(1293f, 0f, 298f, 2.2f, 3.8f),                             // the lantern on its chain
                    ScenePiece.Swing(95f, 64f, 212f, 1.6f, 3.4f), ScenePiece.Swing(181f, 72f, 220f, 1.6f, 3.7f), ScenePiece.Swing(257f, 84f, 222f, 1.6f, 3.5f), ScenePiece.Swing(1504f, 482f, 214f, 1.6f, 3.9f), // herbs hung up to dry
                    ScenePiece.Swing(457f, 92f, 156f, 2.2f, 3.7f), ScenePiece.Swing(919f, 50f, 118f, 2.6f, 3.3f), ScenePiece.Swing(1343f, 348f, 172f, 2f, 4f), // vines
                    ScenePiece.Plant(95f, 648f, 50f, 24f, 2.6f, 1.5f), ScenePiece.Plant(147f, 718f, 46f, 24f, 2.4f, 1.3f), ScenePiece.Plant(1336f, 648f, 50f, 24f, 2.6f, 1.6f), ScenePiece.Plant(1288f, 718f, 46f, 24f, 2.4f, 1.4f), // the flames of the candles
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 1296f, 176f, 380f, 1f, Teal, .02f, 1).On(0f, 2.2f, .9f, 150f, 50f), new SceneLight(LightKind.Candle, 95f, 625f, 210f, 1f, Lamp), new SceneLight(LightKind.Candle, 147f, 700f, 150f, .8f, Lamp),
                    new SceneLight(LightKind.Candle, 1335f, 630f, 210f, 1f, Lamp), new SceneLight(LightKind.Candle, 1288f, 698f, 150f, .8f, Lamp), new SceneLight(LightKind.Glow, 1430f, 810f, 170f, .5f, Teal),
                    new SceneLight(LightKind.Glow, 100f, 390f, 130f, .5f, Teal), new SceneLight(LightKind.Glow, 1420f, 285f, 110f, .5f, Teal),
                },
                Veils = new[] { SceneVeil.Mist(9f, 240f, .4f, Rgb(54, 52, 86), .42f, .8f, 6f) },

            },
            ["leatherworking"] = new LivingScene
            {
                Zones = new[] { MoveZone.Clouds(0f, 60f, 8f, 90f, 50f, .4f), MoveZone.Glass(16f) },                 // clouds behind the window
                Pieces = new[]
                {
                    ScenePiece.Swing(214f, 99f, 202f, 2.6f, 3.6f), ScenePiece.Swing(1378f, 165f, 108f, 3f, 3f), // the lanterns
                    ScenePiece.Hang(366f, 0f, 124f, 40f, 4f, 3.7f), ScenePiece.Hang(472f, 0f, 182f, 100f, 5f, 4.4f), ScenePiece.Hang(598f, 0f, 184f, 60f, 5f, 4f), // the hides on the beams
                    ScenePiece.Hang(962f, 124f, 158f, 50f, 5f, 4.1f), ScenePiece.Hang(1024f, 126f, 118f, 50f, 4f, 3.8f), ScenePiece.Hang(1093f, 128f, 134f, 50f, 4.5f, 4.3f), ScenePiece.Hang(1153f, 136f, 118f, 40f, 4f, 3.6f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 213f, 236f, 520f, 1f, Lamp, .02f, 1).On(12f, 2.6f, 0f, 144f, 48f, 3f), new SceneLight(LightKind.Lamp, 1378f, 236f, 380f, 1f, Lamp, .02f, 2).On(13f, 10f, 0.8f, 120f, 24f, 2f), new SceneLight(LightKind.Lamp, 1350f, 745f, 330f, .7f, Lamp, 0f, 2),
                    new SceneLight(LightKind.Glow, 1594f, 86f, 170f, .4f, new Color(.5f, .7f, 1f)),
                },

            },
            ["weaving"] = new LivingScene
            {
                Zones = new[] { MoveZone.Flame(556f, 622f, 1.4f, 5f, 3.4f, 2.4f, 5f, .3f).On(2.6f, 0f, 0f) },            // the flame of the lamp
                Pieces = new[]
                {
                    ScenePiece.Swing(669f, 43f, 86f, 2.6f, 3f), ScenePiece.Swing(743f, 41f, 112f, 2.2f, 3.3f), ScenePiece.Swing(805f, 44f, 132f, 2f, 3.6f), ScenePiece.Swing(856f, 43f, 100f, 2.2f, 3.2f), ScenePiece.Swing(882f, 62f, 108f, 2.2f, 3.4f), // herbs hung up to dry
                    ScenePiece.Swing(1384f, 90f, 238f, 1.1f, 3.8f),                            // the picture on the wall
                    ScenePiece.Plant(730f, 320f, 22f, 12f, 1.6f, 1.3f), ScenePiece.Plant(757f, 311f, 24f, 12f, 1.6f, 1.5f), ScenePiece.Plant(1057f, 305f, 18f, 12f, 1.4f, 1.4f), // the flames of the candles
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Candle, 1602f, 592f, 560f, 1.5f, Lamp), new SceneLight(LightKind.Candle, 1602f, 592f, 130f, 1f, Lamp), new SceneLight(LightKind.Candle, 742f, 315f, 220f, 1f, Lamp), new SceneLight(LightKind.Candle, 1057f, 305f, 120f, 1f, Lamp),
                    new SceneLight(LightKind.Glow, 1195f, 126f, 200f, .4f, new Color(.5f, .7f, 1f)), new SceneLight(LightKind.Glow, 1080f, 482f, 220f, .6f, new Color(.45f, .6f, 1f)),
                },
                Veils = new[] { SceneVeil.Rays(1.4f, 120f, .3f, Rgb(70, 96, 170), .5f, 2f) },

            },
            ["runecarving"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.1f, .12f, 90f, 90f, .7f, .1f, .5f), MoveZone.Shine(.13f, .06f, 70f, 60f, .7f, .1f, .5f), // the water and the wind in the standing stones
                    MoveZone.Shine(.2f, .16f, 46f, 46f, .7f, .1f, .5f),                        // the signs on the table
                },
                Pieces = new[] { ScenePiece.Swing(341f, -4f, 126f, 2.4f, 3.7f), ScenePiece.Swing(430f, -4f, 176f, 2f, 4.3f), ScenePiece.Swing(152f, 92f, 104f, 2.4f, 3.4f) }, // the vines
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 160f, 500f, 300f, .7f, new Color(.3f, .62f, 1f)), new SceneLight(LightKind.Glow, 315f, 365f, 200f, .6f, new Color(.42f, .95f, .4f)),
                    new SceneLight(LightKind.Candle, 1184f, 626f, 110f, .8f, Fire), new SceneLight(LightKind.Glow, 1340f, 660f, 260f, .5f, new Color(.45f, .7f, 1f)),
                    new SceneLight(LightKind.Glow, 1373f, 75f, 260f, .4f, new Color(.6f, .74f, 1f)), // the moon
                },
            },
            ["melee"] = new LivingScene
            {
                Cell = 6.3f,
                Zones = new[]
                {
                    MoveZone.Flame(172f, 247f, 1.6f, 5f, 3f, 2f, 5f, .3f).On(6.3f, .3f, 5.1f),                     // the fire basket under the roof
                    MoveZone.Flame(122f, 226f, 1.6f, 5.5f, 3.2f, 2f, 5f, .3f).On(6.3f, .3f, 3.7f),                 // the torch on the wall
                    MoveZone.Flame(732f, 850f, 1.8f, 6f, 2.8f, 2.2f, 5f, .3f).On(6.29f, 4.9f, 1f),                 // the brazier in front
                    MoveZone.Clouds(20f, 110f, 14f, 240f, 100f, .3f),                               // the night clouds
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(254f, 94f, 200f, 2f, 3.6f),                               // the fire basket on its chain
                    ScenePiece.Hang(437f, 136f, 202f, 56f, 7f, 4.2f), ScenePiece.Hang(1284f, 116f, 248f, 72f, 8f, 4.6f), // the banners
                    ScenePiece.Swing(40f, 66f, 66f, 3.5f, 3.1f), ScenePiece.Swing(66f, 82f, 64f, 3.5f, 2.9f), ScenePiece.Swing(44f, 128f, 60f, 3.5f, 3.3f), ScenePiece.Swing(26f, 150f, 74f, 3.5f, 3.2f), ScenePiece.Swing(30f, 222f, 60f, 3.5f, 3f), ScenePiece.Swing(42f, 276f, 68f, 3.5f, 3.4f), // the leaves on the left
                    ScenePiece.Swing(110f, 22f, 78f, 3f, 3.5f), ScenePiece.Swing(1518f, 14f, 42f, 4f, 3f), ScenePiece.Swing(1518f, 72f, 44f, 4f, 3.2f), ScenePiece.Swing(1518f, 114f, 44f, 4f, 2.8f), ScenePiece.Swing(1524f, 392f, 50f, 4f, 3.1f),
                    ScenePiece.Swing(640f, 2f, 72f, 3f, 3.6f), // the tree over the wall
                    ScenePiece.Plant(1336f, 944f, 70f, 60f, 4f, 3.4f),                         // a tuft of grass
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Fire, 257f, 222f, 440f, 1f, Fire, .02f, 1).On(13f, 4.4f, 0.2f, 104f, 40f, 1.5f), new SceneLight(LightKind.Fire, 1432f, 195f, 400f, 1f, Fire), new SceneLight(LightKind.Fire, 160f, 810f, 460f, 1f, Fire),
                },

            },
            ["ranged"] = new LivingScene
            {
                Cell = 6.2f,
                Zones = new[] { MoveZone.Clouds(0f, 110f, 14f, 260f, 110f, .4f), MoveZone.Glass(18f) },                 // the night clouds
                Pieces = new[]
                {
                    ScenePiece.Swing(1402f, 154f, 128f, 3f, 3.2f),                             // the lantern
                    ScenePiece.Swing(140f, 0f, 76f, 3f, 3.6f), ScenePiece.Swing(256f, 0f, 78f, 3f, 3.3f), ScenePiece.Swing(364f, 56f, 98f, 3f, 3.8f), ScenePiece.Swing(484f, 0f, 76f, 3f, 3.5f), ScenePiece.Swing(512f, 46f, 58f, 3.5f, 3.2f), ScenePiece.Swing(588f, 0f, 74f, 3f, 3.7f), // the branches above
                    ScenePiece.Plant(60f, 900f, 180f, 110f, 5f, 4.2f), ScenePiece.Plant(1266f, 926f, 126f, 70f, 5f, 3.6f), ScenePiece.Plant(1158f, 968f, 80f, 64f, 4f, 3.4f), ScenePiece.Plant(340f, 1014f, 96f, 84f, 4f, 3.7f), // bushes
                },
                Lights = new[] { new SceneLight(LightKind.Lamp, 1402f, 235f, 420f, 1f, Lamp, .02f, 1).On(13f, 3.2f, 0f, 64f, 32f, 1f), new SceneLight(LightKind.Lamp, 165f, 425f, 360f, 1f, Lamp), new SceneLight(LightKind.Glow, 1193f, 50f, 170f, .4f, Lamp) },

            },
            ["magic"] = new LivingScene
            {
                Cell = 5.7f,
                Zones = new[]
                {
                    MoveZone.Shine(.7f, .5f, 26f, 26f, .7f, .1f, .5f),                         // the sky behind the glass
                    MoveZone.Shine(.25f, .2f, 40f, 40f, .9f, .1f, .5f),                        // the glass of the ball
                    MoveZone.Shine(0f, -.55f, 300f, 70f, 1f, .1f, .5f),                        // a light runs along the runes
                    MoveZone.Spin(147f, 752.5f, 18f, 16f, 5.75f, 3.4f, 4.3f, .14f, .5f),             // the galaxy in the ball
                    MoveZone.Gleam(1330f, 745f, 3.4f, 150f, 15f, 1f, 1.5f, .1f, .5f),            // the crystals
                    MoveZone.Shine(.9f, 1.3f, 7f, 7f, 1.3f, .05f, .3f),                         // the stars twinkle
                    MoveZone.Glass(),                                                          // the lanterns and the small candles
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(613f, 0f, 156f, 2.4f, 3.6f),                              // the lantern on its chain
                    ScenePiece.Hang(171f, 64f, 296f, 72f, 7f, 4.6f), ScenePiece.Hang(1341f, 462f, 134f, 62f, 5f, 4.2f), // the banners
                    ScenePiece.Swing(322f, 254f, 130f, 2.4f, 3.7f), ScenePiece.Swing(56f, 18f, 66f, 3.5f, 3.3f), ScenePiece.Swing(50f, 70f, 46f, 3.5f, 3f), ScenePiece.Swing(18f, 94f, 46f, 3.5f, 3.2f), // ivy
                    ScenePiece.Swing(1520f, 546f, 52f, 3.5f, 3.4f), ScenePiece.Swing(1488f, 34f, 52f, 3.5f, 3.2f),
                    ScenePiece.Swing(40f, 588f, 50f, 3.5f, 3f), ScenePiece.Swing(48f, 630f, 56f, 3.5f, 3.3f), ScenePiece.Swing(78f, 932f, 48f, 3.5f, 3.1f), ScenePiece.Swing(92f, 972f, 60f, 3f, 3.4f),
                    ScenePiece.Plant(28f, 773f, 50f, 18f, 2.6f, 1.5f), ScenePiece.Plant(210f, 437f, 26f, 14f, 1.6f, 1.3f), ScenePiece.Plant(190f, 461f, 22f, 12f, 1.6f, 1.4f), ScenePiece.Plant(20f, 422f, 32f, 18f, 2f, 1.6f), // the flames of the candles
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 1322f, 92f, 330f, .8f, new Color(.45f, .65f, 1f)), new SceneLight(LightKind.Glow, 146f, 746f, 210f, .7f, new Color(.6f, .4f, 1f), .03f), new SceneLight(LightKind.Glow, 1392f, 820f, 210f, 1.1f, new Color(.6f, .4f, 1f), .03f),
                    new SceneLight(LightKind.Lamp, 613f, 92f, 320f, 1f, Lamp, .02f, 1).On(12f, 3.5f, .9f, 64f, 32f, 1f), new SceneLight(LightKind.Candle, 28f, 750f, 190f, 1f, Lamp), new SceneLight(LightKind.Candle, 205f, 440f, 180f, 1f, Lamp), new SceneLight(LightKind.Lamp, 828f, 118f, 130f, 1f, Lamp),
                },
                Veils = new[] { SceneVeil.Mist(9f, 240f, .4f, Rgb(58, 48, 104), .42f, .8f, 6f), SceneVeil.Rays(1.4f, 120f, .4f, Rgb(60, 90, 170), .6f, 6f) },

            },
            ["defence"] = new LivingScene
            {
                Cell = 5.9f,
                Zones = new[]
                {
                    MoveZone.Flame(66f, 212f, 2f, 6.5f, 3f, 2.2f, 5.5f, .3f),                  // the torch
                    MoveZone.Clouds(0f, 60f, 10f, 110f, 60f, .4f),                             // clouds beyond the arches
                    MoveZone.Glass(16f, .4f),                                                  // the windows over there
                },
                Lights = new[] { new SceneLight(LightKind.Fire, 1390f, 180f, 620f, 1f, Fire), new SceneLight(LightKind.Lamp, 66f, 290f, 60f, 1f, Lamp), new SceneLight(LightKind.Lamp, 240f, 267f, 60f, 1f, Lamp), new SceneLight(LightKind.Glow, 96f, 150f, 130f, .5f, new Color(.5f, .65f, 1f)) },
                Veils = new[] { SceneVeil.Mist(8f, 240f, .35f, Rgb(50, 52, 72), .42f, .8f, 6f) },
            },
            ["buried_sun"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Drift(6f, -6f, 2.4f, 34f, 0f, .12f),                              // the face of the sun
                    MoveZone.Shine(.2f, .5f, 60f, 50f, .5f, .1f, .6f),                         // the light under it and behind the pillars
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 770f, 410f, 760f, .5f, Fire, .03f), new SceneLight(LightKind.Fire, 270f, 440f, 300f, .9f, Fire), new SceneLight(LightKind.Fire, 455f, 545f, 230f, .9f, Fire),
                    new SceneLight(LightKind.Fire, 1270f, 430f, 300f, .9f, Fire), new SceneLight(LightKind.Fire, 1090f, 545f, 230f, .9f, Fire), new SceneLight(LightKind.Fire, 10f, 330f, 200f, .9f, Fire), new SceneLight(LightKind.Fire, 1530f, 330f, 200f, .9f, Fire),
                },
                Veils = new[] { SceneVeil.Mist(16f, 240f, .35f, Rgb(200, 128, 60), .45f, .85f, 2f) },
            },
            ["clockwork_cellar"] = new LivingScene
            {
                Zones = new[] { MoveZone.Shine(.1f, .7f, 40f, 30f, .3f, .3f, .9f) },            // the flame in the lantern
                Pieces = new[]
                {
                    ScenePiece.Swing(374f, 21f, 186f, 2f, 3.5f), ScenePiece.Swing(1169f, 21f, 222f, 1.6f, 4.2f), // the lantern and the balloon
                    ScenePiece.Swing(183f, 345f, 172f, 2.8f, 2.4f),                            // the pendulum of the clock
                    ScenePiece.Swing(64f, 197f, 44f, 3.5f, 3.2f), ScenePiece.Swing(42f, 237f, 50f, 3.5f, 3.5f), ScenePiece.Swing(64f, 279f, 44f, 3.5f, 2.9f), ScenePiece.Swing(53f, 311f, 40f, 4f, 3.1f), // the leaves of the ivy that hang free
                    ScenePiece.Swing(520f, 70f, 48f, 3.5f, 3.3f), ScenePiece.Swing(511f, 131f, 42f, 3.5f, 2.9f), ScenePiece.Swing(530f, 167f, 42f, 3.5f, 3.4f),
                    ScenePiece.Plant(42f, 513f, 42f, 18f, 2f, 1.4f), ScenePiece.Plant(75f, 483f, 46f, 20f, 2.2f, 1.6f), ScenePiece.Plant(523f, 360f, 34f, 18f, 1.8f, 1.5f), ScenePiece.Plant(543f, 372f, 26f, 16f, 1.6f, 1.3f), // the flames of the candles
                    ScenePiece.Plant(1055f, 401f, 32f, 18f, 1.8f, 1.4f), ScenePiece.Plant(1086f, 380f, 32f, 18f, 1.8f, 1.6f), ScenePiece.Plant(1116f, 401f, 32f, 18f, 1.8f, 1.3f),
                    ScenePiece.Plant(825f, 466f, 34f, 18f, 1.8f, 1.5f), ScenePiece.Plant(1491f, 571f, 30f, 18f, 1.6f, 1.4f), ScenePiece.Plant(1513f, 551f, 40f, 20f, 2f, 1.6f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 373f, 148f, 330f, 1f, Lamp, .02f, 1), new SceneLight(LightKind.Candle, 70f, 490f, 280f, 1f, Lamp), new SceneLight(LightKind.Candle, 530f, 358f, 180f, 1f, Lamp), new SceneLight(LightKind.Candle, 1086f, 384f, 260f, 1f, Lamp),
                    new SceneLight(LightKind.Candle, 826f, 466f, 190f, 1f, Lamp), new SceneLight(LightKind.Candle, 1506f, 556f, 260f, 1f, Lamp),
                },

            },
            ["frostbound_crypt"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.3f, .2f, 60f, 60f, .4f, .2f, .8f),                         // light that wanders over the ice
                    MoveZone.Shine(.12f, .16f, 60f, 60f, .7f, .1f, .6f),                       // the crystals
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 155f, 230f, 260f, .5f, new Color(.6f, .8f, 1f)), new SceneLight(LightKind.Glow, 1387f, 230f, 260f, .5f, new Color(.6f, .8f, 1f)),
                    new SceneLight(LightKind.Glow, 108f, 890f, 170f, .8f, new Color(.3f, .8f, 1f)), new SceneLight(LightKind.Glow, 1420f, 890f, 170f, .8f, new Color(.3f, .8f, 1f)),
                    new SceneLight(LightKind.Glow, 350f, 710f, 260f, .5f, new Color(.6f, .8f, 1f)), new SceneLight(LightKind.Glow, 1230f, 720f, 260f, .5f, new Color(.6f, .8f, 1f)),
                },
                Veils = new[] { SceneVeil.Rays(1.4f, 130f, .4f, Rgb(120, 170, 230), -.75f, 2f), SceneVeil.Rays(1.4f, 130f, .4f, Rgb(120, 170, 230), .75f, 2f) },
            },
        };
    }
}
