using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    // The waters of the fishing page.
    public static partial class LivingScenes
    {
        private static readonly Dictionary<string, LivingScene> Waters = new()
        {
            ["water_trench"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Clouds(6f, 95f, 8f, 130f, 60f, .07f),                              // the clouds
                    MoveZone.Water(255f, 432f, 0f, 0f, 1f, 150f, 26f, 9f, .5f, .8f, Rgb(28, 62, 102)), // the sea
                    MoveZone.Shine(.05f, -.75f, 60f, 34f, .75f, .1f, .4f),                     // the light that runs down the cliffs
                    MoveZone.Flow(0f, 30f, 17f, 6f, 22f, .6f, Rgb(20, 90, 130)),               // the fall of light in the middle
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(454f, 291f, 46f, 12f, 1.6f, 3.4f), ScenePiece.Hang(474f, 293f, 60f, 14f, 1.9f, 3.9f), ScenePiece.Hang(495f, 296f, 46f, 12f, 1.6f, 3.6f), // seaweed
                    ScenePiece.Hang(576f, 304f, 40f, 40f, 1.3f, 4.1f),                         // the chain
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 232f, 226f, 180f, .7f, new Color(.2f, .75f, 1f), .012f), new SceneLight(LightKind.Glow, 50f, 208f, 60f, .7f, new Color(.4f, .5f, 1f), .01f),
                    new SceneLight(LightKind.Glow, 96f, 234f, 60f, .7f, new Color(.4f, .5f, 1f), .01f), new SceneLight(LightKind.Glow, 583f, 158f, 80f, .7f, new Color(.25f, .5f, 1f), .01f),
                    new SceneLight(LightKind.Glow, 528f, 199f, 55f, .7f, new Color(.4f, .5f, 1f), .01f), new SceneLight(LightKind.Glow, 384f, 176f, 70f, .6f, new Color(.2f, .75f, 1f), .01f),
                },
                Veils = new[] { SceneVeil.Mist(8f, 105f, .5f, Rgb(46, 92, 146), .44f, .78f, 1f) },
            },
            ["water_kelp"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(178f, 432f, 0f, 0f, 1.1f, 130f, 22f, 8f, .5f, .7f, Rgb(50, 110, 104)), // the bay
                    MoveZone.Sway(2.2f, 1.1f, .65f, 110f, 80f, .08f, .3f),                      // the kelp that floats in it
                    MoveZone.Clouds(9f, 95f, 7f, 130f, 60f, .07f),                             // the wisp of a cloud
                    MoveZone.Flow(3f, -8f, 13f, 9f, 9f, .5f, Rgb(120, 170, 170)),              // the spray on the rocks
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(407f, 2f, 100f, 16f, 3f, 4.2f), ScenePiece.Hang(486f, 26f, 100f, 18f, 3f, 4.4f), ScenePiece.Hang(556f, 42f, 57f, 14f, 2f, 3.6f), ScenePiece.Hang(625f, 68f, 76f, 16f, 2.6f, 4f), // moss
                    ScenePiece.Hang(547f, 231f, 55f, 14f, 1.8f, 3.4f), ScenePiece.Hang(576f, 234f, 55f, 14f, 1.8f, 3.7f), // kelp at the jetty
                },
                Veils = new[] { SceneVeil.Mist(6f, 90f, .45f, Rgb(128, 186, 184), .42f, .8f, 1f) },
            },
            ["water_creek"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(240f, 432f, 0f, 0f, 1.1f, 130f, 22f, 8f, .45f, .7f, Rgb(70, 86, 120)), // the creek
                    MoveZone.Flow(0f, 14f, 24f, 14f, 14f, .6f, Rgb(110, 124, 150)),            // where it comes under the bridge
                    MoveZone.Clouds(6f, 95f, 7f, 120f, 50f, .12f, .2f, .3f, .7f),               // the clouds over the castle
                },
                Pieces = new[]                                                                 // the branches of the willow, one by one
                {
                    ScenePiece.Hang(56f, 34f, 70f, 16f, 2.4f, 3.8f), ScenePiece.Hang(86f, 0f, 100f, 18f, 3f, 4.3f), ScenePiece.Hang(112f, 0f, 88f, 18f, 2.8f, 4f), ScenePiece.Hang(137f, 0f, 68f, 16f, 2.3f, 3.7f),
                    ScenePiece.Hang(172f, 0f, 68f, 16f, 2.3f, 3.9f), ScenePiece.Hang(284f, 0f, 98f, 18f, 3f, 4.2f), ScenePiece.Hang(315f, 2f, 116f, 18f, 3.2f, 4.5f), ScenePiece.Hang(350f, 14f, 80f, 16f, 2.5f, 3.9f),
                    ScenePiece.Hang(381f, 23f, 106f, 18f, 3f, 4.4f), ScenePiece.Hang(416f, 15f, 89f, 16f, 2.7f, 4f), ScenePiece.Hang(442f, 13f, 137f, 18f, 3.4f, 4.7f), ScenePiece.Hang(475f, 15f, 85f, 18f, 2.6f, 4.1f),
                    ScenePiece.Hang(507f, 30f, 94f, 18f, 2.8f, 4.2f), ScenePiece.Hang(542f, 33f, 118f, 18f, 3.2f, 4.5f), ScenePiece.Hang(720f, 0f, 96f, 18f, 2.8f, 4.1f), ScenePiece.Hang(746f, 0f, 119f, 18f, 3.2f, 4.4f),
                    ScenePiece.Plant(34f, 187f, 58f, 16f, 1.5f, 3.6f), ScenePiece.Plant(74f, 193f, 56f, 16f, 1.4f, 3.8f), ScenePiece.Plant(108.5f, 205f, 46f, 14f, 1.3f, 3.5f), // the foxgloves
                },
                Veils = new[] { SceneVeil.Mist(5f, 90f, .4f, Rgb(74, 92, 150), .42f, .8f, 1f) },
            },
            ["water_millpond"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(260f, 432f, 0f, 0f, 1f, 120f, 22f, 7f, .4f, .7f, Rgb(96, 74, 44)), // the pond
                    MoveZone.Flow(0f, 26f, 54f, 9f, 22f, .6f, Rgb(120, 128, 140)),             // the water on the wheel
                    MoveZone.Flow(0f, 14f, 24f, 6f, 16f, .6f, Rgb(120, 140, 160)),             // the fall in the distance
                    MoveZone.Drift(12f, -1.4f, 4f, 26f, 2f, .3f),                              // smoke from the chimney
                    MoveZone.Glass(8f),                                                        // the lantern and the windows
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(123.5f, 121f, 57f, 2.6f, 3f),                             // the lantern under the beam
                    ScenePiece.Branch(590f, 43f, 452f, 58f, 46f, 2.6f, 4.3f), ScenePiece.Branch(481f, 10f, 391f, 12f, 36f, 1.5f, 3.8f), // the oak
                    ScenePiece.Hang(608f, 27f, 42f, 12f, 1.7f, 3.3f), ScenePiece.Hang(630f, 16f, 60f, 14f, 2.1f, 3.9f), ScenePiece.Hang(654f, 15f, 38f, 12f, 1.5f, 3.1f), ScenePiece.Hang(676f, 28f, 42f, 12f, 1.7f, 3.5f), // moss
                    ScenePiece.Plant(486f, 405f, 70f, 34f, 1.9f, 3.9f),                        // the bulrushes
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 396f, 183f, 120f, 1f, Lamp), new SceneLight(LightKind.Lamp, 380f, 90f, 60f, 1f, Lamp), new SceneLight(LightKind.Lamp, 178f, 81f, 45f, 1f, Lamp),
                    new SceneLight(LightKind.Lamp, 123.5f, 160f, 80f, 1f, Lamp, .02f, 1).On(12f, 3.8f, 0f, 28f, 8f, 3f), new SceneLight(LightKind.Lamp, 465f, 190f, 60f, 1f, Lamp),
                },
                Veils = new[] { SceneVeil.Mist(5f, 80f, .4f, Rgb(120, 128, 160), .42f, .8f, 1f) },
            },
            ["water_pond"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(226f, 432f, 0f, 0f, 1f, 120f, 24f, 6f, .4f, .6f, Rgb(110, 70, 110)), // the pond
                    MoveZone.Flow(15f, 7f, 22f, 6f, 14f, .5f, Rgb(90, 110, 150)),              // the little fall runs over the stones
                    MoveZone.Flow(0f, 22f, 40f, 7f, 20f, .55f, Rgb(90, 110, 150)),             // and down
                    MoveZone.Clouds(8f, 90f, 7f, 150f, 60f, .07f, .25f, .4f, .9f),             // the bands of cloud
                    MoveZone.Sway(2f, .4f, .95f, 210f, 420f, .05f, .5f),                       // the bulrushes
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(108f, 58f, 72f, 20f, 2.4f, 3.6f), ScenePiece.Hang(138f, 40f, 68f, 18f, 2.3f, 3.4f), ScenePiece.Hang(166f, 30f, 68f, 20f, 2.4f, 3.8f), ScenePiece.Hang(199f, 38f, 60f, 18f, 2.2f, 3.5f), // blossoms
                    ScenePiece.Swing(352f, -3f, 66f, 2f, 3.7f), ScenePiece.Swing(446f, -3f, 72f, 2f, 4f), ScenePiece.Swing(717f, -3f, 62f, 2.1f, 3.5f), // leaves
                    ScenePiece.Float(175f, 294f, 40f, 2.2f, 1.6f, 3.4f), ScenePiece.Float(551f, 209f, 20f, 1.8f, 1.3f, 2.9f), ScenePiece.Float(573f, 262f, 24f, 2f, 1.5f, 3.1f), ScenePiece.Mirror(8, 175f, 354f, 40f, 2.2f, 1.6f), // dragonflies
                },
                Veils = new[] { SceneVeil.Mist(6f, 90f, .5f, Rgb(100, 112, 176), .42f, .8f, 1f) },
            },
            ["water_river"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(284f, 432f, 0f, 0f, 1.5f, 120f, 22f, 12f, .4f, .6f, Rgb(80, 130, 130)), // the calm water in front
                    MoveZone.Flow(10f, 9f, 30f, 10f, 16f, .28f, Rgb(120, 170, 170)),            // the rapids, from the left
                    MoveZone.Flow(-10f, 8f, 30f, 10f, 16f, .28f, Rgb(120, 170, 170)),           // and from the right
                    MoveZone.Flow(3f, -8f, 14f, 9f, 9f, .5f, Rgb(140, 170, 170)),              // the spray
                    MoveZone.Clouds(7f, 90f, 8f, 130f, 60f, .07f),                             // the clouds
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(729f, 29f, 606f, 42f, 40f, 2.6f, 4.2f), ScenePiece.Branch(728f, 72f, 611f, 88f, 38f, 2.5f, 3.9f), ScenePiece.Branch(727f, 124f, 645f, 146f, 32f, 2f, 3.6f), // the spruce
                    ScenePiece.Hang(485f, 309f, 30f, 12f, 1.3f, 3.2f),                         // moss at the jetty
                },
                Veils = new[] { SceneVeil.Mist(8f, 90f, .45f, Rgb(116, 146, 184), .4f, .78f, 1f) },
            },
            ["water_falls"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(300f, 432f, 0f, 0f, 1.3f, 120f, 22f, 8f, .45f, .6f, Rgb(80, 96, 140)), // the water below
                    MoveZone.Flow(0f, 20f, 50f, 8f, 26f, .3f, Rgb(120, 134, 180)),             // the falls
                    MoveZone.Shine(-.12f, .02f, 26f, 4f, .5f, .1f, .5f),                       // the pools between them
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(601f, 16f, 477f, 46f, 50f, 2.6f, 4.4f), ScenePiece.Branch(502f, 4f, 422f, 16f, 28f, 1.8f, 3.8f), // the big tree
                    ScenePiece.Hang(613f, 24f, 112f, 16f, 2.8f, 4.3f), ScenePiece.Hang(660f, 28f, 142f, 16f, 3.2f, 4.7f), // its vines
                    ScenePiece.Branch(60f, 58f, 123f, 56f, 28f, 1.5f, 3.7f), ScenePiece.Plant(384f, 150f, 40f, 44f, 1.2f, 3.5f), // the red maples
                    ScenePiece.Plant(699f, 307f, 38f, 36f, 1.4f, 3.3f), ScenePiece.Plant(716f, 402f, 42f, 40f, 1.5f, 3.6f), // ferns
                },
                Veils = new[] { SceneVeil.Mist(9f, 84f, .5f, Rgb(116, 146, 210), .4f, .78f, 1f) },
            },
            ["water_coast"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(221f, 432f, 0f, 0f, 1.1f, 130f, 22f, 9f, .4f, .65f, Rgb(120, 76, 66)), // the sea
                    MoveZone.Clouds(7f, 95f, 8f, 150f, 60f, .08f, .35f, .3f, .7f),              // the evening clouds
                    MoveZone.Flow(3f, -9f, 14f, 9f, 9f, .5f, Rgb(170, 150, 150)),              // spray on the rocks
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(639f, 137f, 52f, 46f, 1.8f, 3.8f),                         // the net
                    ScenePiece.Hang(425f, 283f, 46f, 12f, 1.6f, 3.4f), ScenePiece.Hang(450f, 283f, 48f, 12f, 1.7f, 3.7f), ScenePiece.Hang(475f, 285f, 40f, 12f, 1.5f, 3.2f), // seaweed
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 516.5f, 161f, 70f, 1f, Lamp, .05f), new SceneLight(LightKind.Glow, 372f, 72f, 150f, .3f, new Color(1f, .6f, .25f)),
                },
                Veils = new[] { SceneVeil.Rays(1f, 46f, .3f, Rgb(200, 116, 70), -.5f, 1f), SceneVeil.Mist(7f, 80f, .4f, Rgb(126, 100, 136), .4f, .78f, 1f) },
            },
            ["water_grotto"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.16f, .1f, 44f, 34f, .8f, .1f, .45f),                       // the glowing plants
                    MoveZone.Water(247f, 432f, 0f, 0f, .9f, 140f, 20f, 5f, .4f, .7f, Rgb(40, 110, 110)), // the still water
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(236.5f, 46f, 88f, 14f, 2.2f, 4.3f), ScenePiece.Hang(315f, 38f, 82f, 14f, 2.1f, 4.1f), ScenePiece.Hang(489f, 74f, 109f, 14f, 2.6f, 4.7f), ScenePiece.Hang(551.5f, 55f, 87f, 14f, 2.2f, 4.4f), // glowing moss
                    ScenePiece.Hang(494.5f, 320f, 24f, 12f, 1f, 3.2f), ScenePiece.Hang(525f, 325f, 36f, 14f, 1.4f, 3.5f), // moss at the jetty
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 99f, 146f, 80f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 166f, 182f, 70f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 71f, 211f, 80f, .7f, Teal, .012f),
                    new SceneLight(LightKind.Glow, 236f, 204f, 60f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 212f, 235f, 60f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 392f, 224f, 70f, .7f, Teal, .012f),
                    new SceneLight(LightKind.Glow, 718f, 78f, 80f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 712f, 186f, 90f, .7f, Teal, .012f), new SceneLight(LightKind.Glow, 718f, 352f, 80f, .7f, Teal, .012f),
                },
                Veils = new[] { SceneVeil.Mist(4f, 100f, .4f, Rgb(36, 92, 128), .42f, .8f, 1f) },
            },
            ["water_sea"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Clouds(6f, 100f, 9f, 170f, 70f, .2f, .45f, .25f, .6f),            // the clouds
                    MoveZone.Swell(232f, 432f, .45f, 170f, 46f, .34f, .8f, .5f, Rgb(80, 100, 116)), // the swell
                    MoveZone.Shine(-.35f, .8f, 13f, 10f, .5f, .1f, .4f),                       // foam that runs down the wave in front
                },
                Pieces = new[]
                {
                    ScenePiece.Ship(219.5f, 233.5f, 233f, 34f, 2.6f, 5.2f, .4f),
                    ScenePiece.Hang(600f, 183f, 40f, 24f, 1.6f, 3.6f), ScenePiece.Hang(394f, 320f, 40f, 12f, 1.5f, 3.3f), ScenePiece.Hang(415f, 324f, 42f, 12f, 1.6f, 3.5f), // the net and the ropes
                },
                Lights = new[] { new SceneLight(LightKind.Glow, 72f, 112f, 170f, .3f, new Color(1f, .75f, .4f)) },
                Rain = new SceneRain(517f, 840f, 126f, 233f, .22f, 95f, .42f, Rgb(150, 182, 218), 1), // out of the dark cloud on the right
                Veils = new[] { SceneVeil.Rays(1f, 44f, .25f, Rgb(190, 150, 100), .1f, 1f) },
            },
            ["water_reef"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(172f, 432f, 0f, 0f, 1.05f, 120f, 22f, 8f, .4f, .6f, Rgb(70, 130, 130)), // the sea
                    MoveZone.Shine(.22f, .16f, 26f, 18f, .8f, .1f, .5f),                       // light that plays on the coral under it
                    MoveZone.Clouds(6f, 95f, 8f, 150f, 60f, .06f, .25f, .3f, .8f),             // the clouds
                },
                Pieces = new[]
                {
                    ScenePiece.Plant(56.5f, 313f, 52f, 40f, 1.6f, 4.6f), ScenePiece.Plant(117f, 316f, 34f, 46f, 2f, 3.9f), // sea fans, each with its tuft of seaweed
                    ScenePiece.Plant(212f, 377f, 53f, 46f, 1.7f, 4.9f), ScenePiece.Plant(283f, 379f, 42f, 54f, 2.3f, 4.1f),
                    ScenePiece.Plant(401f, 332f, 46f, 44f, 1.5f, 4.4f), ScenePiece.Plant(465f, 334f, 36f, 50f, 2f, 3.8f),
                    ScenePiece.Hang(522f, 232f, 44f, 12f, 1.5f, 3.4f), ScenePiece.Hang(558f, 239f, 40f, 12f, 1.4f, 3.2f), // the ends of the ropes
                },
                Lights = new[] { new SceneLight(LightKind.Glow, 516f, 109f, 90f, .3f, new Color(1f, .7f, .35f)) },
                Veils = new[] { SceneVeil.Mist(6f, 84f, .42f, Rgb(136, 120, 168), .42f, .8f, 1f) },
            },
            ["water_lagoon"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.9f, .5f, 9f, 9f, .8f, .12f, .45f),                         // the stars twinkle
                    MoveZone.Water(233f, 432f, 0f, 0f, .9f, 130f, 26f, 5f, .45f, .7f, Rgb(80, 70, 130)), // the still water
                    MoveZone.Clouds(4f, 95f, 7f, 130f, 60f, .1f, .2f, .2f, .5f),               // the clouds
                    MoveZone.Shine(.1f, .16f, 40f, 40f, .7f, .1f, .5f),                        // the crystals
                    MoveZone.Flow(0f, 18f, 40f, 5f, 20f, .5f, Rgb(110, 120, 170)),             // the falls
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(735f, 139f, 568f, 130f, 42f, 2.4f, 4.5f), ScenePiece.Branch(737f, 68f, 609f, 82f, 34f, 1.9f, 3.9f), // the violet tree
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 140f, 88f, 80f, .6f, new Color(.7f, .6f, 1f), .012f), new SceneLight(LightKind.Glow, 322f, 142f, 60f, .6f, new Color(.6f, .7f, 1f), .012f),
                    new SceneLight(LightKind.Glow, 86f, 198f, 70f, .6f, new Color(.8f, .65f, 1f), .012f), new SceneLight(LightKind.Glow, 378f, 218f, 45f, .6f, new Color(.7f, .7f, 1f), .012f),
                    new SceneLight(LightKind.Glow, 487f, 208f, 50f, .6f, new Color(.6f, .75f, 1f), .012f), new SceneLight(LightKind.Glow, 366f, 97f, 50f, .5f, new Color(1f, .8f, .9f), .012f),
                    new SceneLight(LightKind.Glow, 654f, 206f, 60f, .6f, new Color(.8f, .7f, 1f), .012f), new SceneLight(LightKind.Glow, 690f, 380f, 60f, .6f, new Color(.5f, .85f, 1f), .01f),
                },
                Stars = new SceneStars(new Rect(400f, -14f, 300f, 60f), 231f, .85f, Rgb(200, 110, 222)), // the comet, and small ones in between
                Veils = new[] { SceneVeil.Mist(6f, 90f, .45f, Rgb(70, 96, 176), .42f, .8f, 1f) },
            },
        };
    }
}
