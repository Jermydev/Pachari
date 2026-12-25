using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    // The waters of the fishing page.
    public static partial class LivingScenes
    {
        private static readonly Dictionary<string, LivingScene> Waters = new()
        {
            ["water_creek"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Water(255f, 432f, 0f, 0f, 1.2f, 130f, 22f, 9f, .5f, .7f, Rgb(70, 86, 120)), // the creek
                    MoveZone.Flow(-14f, 7f, 20f, 16f, 9f, .6f, Rgb(110, 124, 150)),            // where it comes under the bridge
                },
                Pieces = new[]                                                                 // the branches of the willow, one by one
                {
                    ScenePiece.Hang(19f, 0f, 73f, 32f, 5f, 3.6f), ScenePiece.Hang(66f, 0f, 109f, 32f, 5f, 4.2f), ScenePiece.Hang(83f, 0f, 135f, 32f, 6f, 4.4f), ScenePiece.Hang(101f, 30f, 61f, 32f, 4f, 3.8f),
                    ScenePiece.Hang(115f, 0f, 45f, 32f, 3f, 3.4f), ScenePiece.Hang(133f, 0f, 113f, 32f, 5.5f, 4.2f), ScenePiece.Hang(152f, 28f, 69f, 32f, 4.5f, 3.8f), ScenePiece.Hang(168f, 0f, 69f, 32f, 4f, 3.7f),
                    ScenePiece.Hang(223f, 0f, 41f, 32f, 2.6f, 3.4f), ScenePiece.Hang(284f, 48f, 79f, 32f, 4.5f, 3.9f), ScenePiece.Hang(304f, 66f, 73f, 32f, 4.5f, 3.9f), ScenePiece.Hang(322f, 60f, 87f, 32f, 4.5f, 4.1f),
                    ScenePiece.Hang(313f, 0f, 71f, 32f, 4.5f, 3.8f), ScenePiece.Hang(378f, 56f, 85f, 32f, 4.5f, 4f), ScenePiece.Hang(416f, 80f, 57f, 32f, 4f, 3.6f), ScenePiece.Hang(429f, 114f, 87f, 32f, 5.5f, 4f),
                    ScenePiece.Hang(445f, 78f, 149f, 32f, 6.5f, 4.6f), ScenePiece.Hang(466f, 126f, 107f, 32f, 6f, 4.3f), ScenePiece.Hang(479f, 120f, 59f, 32f, 4f, 3.7f), ScenePiece.Hang(492f, 76f, 95f, 32f, 5.5f, 4.1f),
                    ScenePiece.Hang(506f, 60f, 43f, 32f, 3f, 3.5f), ScenePiece.Hang(525f, 64f, 99f, 32f, 5.5f, 4.2f), ScenePiece.Hang(543f, 70f, 67f, 32f, 4.5f, 3.8f), ScenePiece.Hang(553f, 0f, 55f, 32f, 3.6f, 3.6f),
                    ScenePiece.Hang(575f, 0f, 41f, 32f, 3f, 3.4f), ScenePiece.Hang(677f, 20f, 71f, 32f, 4.5f, 3.9f), ScenePiece.Hang(698f, 0f, 117f, 32f, 6f, 4.3f), ScenePiece.Hang(738f, 0f, 81f, 32f, 4.5f, 3.9f),
                    ScenePiece.Hang(758f, 0f, 127f, 32f, 6f, 4.4f),
                },

            },
            ["water_millpond"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Flow(0f, 26f, 58f, 9f, 24f, .7f, Rgb(120, 128, 140)),             // the water on the wheel
                    MoveZone.Water(262f, 432f, 0f, 0f, 1.2f, 120f, 22f, 7f, .5f, .7f, Rgb(96, 74, 44)), // the pond
                    MoveZone.Flow(0f, 14f, 24f, 6f, 16f, .6f, Rgb(120, 140, 160)),             // the fall in the distance
                    MoveZone.Smoke(.1f, -.5f, 16f, 12f, .4f),                                   // smoke from the chimney
                    MoveZone.Glass(8f),                                                        // the lantern and the windows
                },
                Pieces = new[]
                {
                    ScenePiece.Swing(108.5f, 139f, 40f, 3.2f, 2.8f),                           // the lantern under the brace
                    ScenePiece.Branch(513f, 57f, 465f, 60f, 26f, 2f, 3.9f), ScenePiece.Swing(500f, 71f, 40f, 3f, 3.3f), ScenePiece.Swing(441f, 18f, 24f, 3.5f, 3f), ScenePiece.Swing(431f, 10f, 40f, 2.4f, 3.6f), ScenePiece.Swing(463f, 11f, 24f, 3.5f, 3.2f), // the oak in front
                    ScenePiece.Hang(589f, 50f, 34f, 12f, 2f, 3.1f), ScenePiece.Hang(600f, 50f, 22f, 10f, 1.5f, 2.8f), ScenePiece.Hang(628f, 45f, 20f, 10f, 1.4f, 2.7f), // moss
                    ScenePiece.Swing(672f, 48f, 52f, 2.2f, 3.5f), ScenePiece.Hang(707f, 144f, 36f, 12f, 2f, 3.2f), ScenePiece.Plant(684f, 300f, 82f, 30f, 3f, 3.6f), // red leaves, moss, bulrushes
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 398f, 184f, 120f, 1f, Lamp), new SceneLight(LightKind.Lamp, 378f, 88f, 60f, 1f, Lamp), new SceneLight(LightKind.Lamp, 178f, 80f, 45f, 1f, Lamp),
                    new SceneLight(LightKind.Lamp, 109f, 166f, 80f, 1f, Lamp, .02f, 1).On(3.2f, 1.3f, 0f, 24f, 8f, 1f), new SceneLight(LightKind.Lamp, 465f, 190f, 60f, 1f, Lamp),
                },
                Veils = new[] { SceneVeil.Mist(5f, 80f, .4f, Rgb(120, 128, 160), .42f, .8f, 1f) },

            },
            ["water_pond"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Flow(0f, 22f, 44f, 8f, 22f, .7f, Rgb(90, 110, 150)),              // the little fall
                    MoveZone.Water(228f, 432f, 0f, 0f, 1.05f, 120f, 24f, 6f, .5f, .6f, Rgb(110, 70, 110)), // the pond
                    MoveZone.Clouds(12f, 100f, 8f, 150f, 60f, .22f, .3f, .2f, .5f),                             // the evening sky
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(123f, 74f, 64f, 20f, 2.6f, 3.6f), ScenePiece.Hang(144f, 46f, 64f, 18f, 2.4f, 3.4f), ScenePiece.Hang(165f, 29f, 82f, 20f, 3f, 3.8f), ScenePiece.Hang(199f, 35f, 64f, 18f, 2.4f, 3.5f),
                    ScenePiece.Swing(362f, 34f, 72f, 2f, 3.7f), ScenePiece.Swing(452f, 28f, 52f, 2.2f, 3.4f), ScenePiece.Swing(736f, 18f, 56f, 2.4f, 3.5f),
                    ScenePiece.Float(173f, 306f, 46f, 2.2f, 1.6f, 3.4f), ScenePiece.Float(550f, 210f, 28f, 1.8f, 1.3f, 2.9f), ScenePiece.Float(584f, 263f, 34f, 2f, 1.5f, 3.1f), ScenePiece.Mirror(8, 172f, 350f, 46f, 2.2f, 1.6f),
                },
                Veils = new[] { SceneVeil.Mist(6f, 90f, .5f, Rgb(120, 116, 160), .42f, .8f, 1f) },
            },
            ["water_river"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Flow(-6f, 11f, 30f, 16f, 22f, .28f, Rgb(120, 170, 170)),          // the rapids
                    MoveZone.Water(283f, 432f, 0f, 0f, 1.6f, 120f, 22f, 14f, .5f, .6f, Rgb(80, 130, 130)), // the calm water in front
                    MoveZone.Clouds(10f, 90f, 8f, 130f, 60f, .28f),                                // the clouds
                    MoveZone.Flow(3f, -8f, 14f, 9f, 9f, .5f, Rgb(140, 170, 170)),              // the spray
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(668f, 8f, 558f, 30f, 44f, 2.2f, 4f), ScenePiece.Branch(692f, 48f, 598f, 79f, 40f, 1.8f, 3.6f),
                },
                Veils = new[] { SceneVeil.Mist(8f, 90f, .5f, Rgb(140, 156, 184), .4f, .78f, 1f) },
            },
            ["water_falls"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Flow(0f, 20f, 50f, 9f, 26f, .32f, Rgb(120, 134, 180)),            // the falls
                    MoveZone.Water(298f, 432f, 0f, 0f, 1.4f, 120f, 22f, 8f, .5f, .6f, Rgb(80, 96, 140)), // the water below
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(596f, 14f, 480f, 42f, 44f, 2.2f, 4.1f), ScenePiece.Swing(590f, 27f, 42f, 2.6f, 3.2f), ScenePiece.Hang(671f, 50f, 120f, 32f, 3f, 4.3f), ScenePiece.Branch(128f, 74f, 190f, 76f, 34f, 1.6f, 3.7f),
                },
                Veils = new[] { SceneVeil.Mist(10f, 84f, .6f, Rgb(140, 152, 200), .4f, .78f, 1f) },
            },
            ["water_coast"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Clouds(14f, 100f, 9f, 150f, 60f, .22f, .5f, .2f, .5f),                                // the storm clouds
                    MoveZone.Swell(222f, 432f, .4f, 150f, 30f, .28f, .9f, .4f, Rgb(120, 76, 66), 16f, 40f), // the sea
                    MoveZone.Flow(3f, -9f, 14f, 9f, 9f, .5f, Rgb(170, 150, 150)),              // spray on the rocks
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(678f, 137f, 46f, 12f, 1.8f, 3.1f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Lamp, 517f, 161f, 70f, 1f, Lamp, .05f), new SceneLight(LightKind.Glow, 362f, 62f, 150f, .35f, new Color(1f, .6f, .25f)),
                    new SceneLight(LightKind.Glow, 502f, 118f, 90f, .35f, new Color(1f, .6f, .25f)),
                },
                Veils = new[] { SceneVeil.Rays(1f, 46f, .3f, Rgb(200, 116, 70), -.5f, 1f), SceneVeil.Mist(8f, 80f, .45f, Rgb(150, 128, 140), .4f, .78f, 1f) },
            },
            ["water_grotto"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.16f, .1f, 44f, 34f, .8f, .1f, .45f),                       // the glowing plants
                    MoveZone.Water(243f, 432f, 0f, 0f, .95f, 140f, 26f, 5f, .5f, .7f, Rgb(40, 110, 110)), // the still water
                },
                Pieces = new[]
                {
                    ScenePiece.Hang(522f, 316f, 46f, 32f, 1.8f, 3.5f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 208f, 28f, 90f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 402f, 72f, 60f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 150f, 168f, 100f, .8f, Teal, .012f),
                    new SceneLight(LightKind.Glow, 250f, 200f, 90f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 80f, 204f, 80f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 696f, 190f, 90f, .8f, Teal, .012f),
                    new SceneLight(LightKind.Glow, 712f, 48f, 80f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 730f, 340f, 80f, .8f, Teal, .012f), new SceneLight(LightKind.Glow, 710f, 272f, 50f, .8f, Teal, .012f),
                },
                Veils = new[] { SceneVeil.Mist(4f, 100f, .45f, Rgb(70, 120, 150), .42f, .8f, 1f) },
            },
            ["water_sea"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Clouds(14f, 100f, 9f, 170f, 70f, .22f, .5f, .2f, .5f),                                 // the clouds
                    MoveZone.Swell(231f, 432f, .45f, 170f, 46f, .36f, .8f, .5f, Rgb(80, 100, 116)), // the swell
                    MoveZone.Flow(-3f, 18f, 60f, 6f, 26f, .24f, Rgb(70, 80, 100)),              // rain far away
                    MoveZone.Shine(-.35f, .8f, 13f, 10f, .55f, .1f, .4f),              // foam that runs down the wave in front
                },
                Pieces = new[]
                {
                    ScenePiece.Ship(174.5f, 231.5f, 231f, 34f, 3f, 5.2f, .45f), ScenePiece.Hang(415f, 324f, 50f, 24f, 2.4f, 3.5f),
                },
                Lights = new[] { new SceneLight(LightKind.Glow, 168f, 116f, 170f, .3f, new Color(1f, .75f, .4f)) },
                Veils = new[] { SceneVeil.Rays(1f, 44f, .3f, Rgb(190, 150, 100), .5f, 1f) },
            },
            ["water_reef"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Drift(14f, 0f, 2.2f, 46f, 0f, .3f),                                 // the clouds
                    MoveZone.Water(160f, 276f, 2.4f, .7f, 1.5f, 100f, 16f, 10f, .5f, .5f, Rgb(80, 150, 150)), // the surface
                    MoveZone.Shine(.22f, .16f, 26f, 18f, 1f, .1f, .5f),                        // light that plays on the sand
                    MoveZone.Flow(2f, -8f, 13f, 9f, 9f, .5f, Rgb(140, 170, 170)),              // spray
                },
                Veils = new[] { SceneVeil.Rays(1f, 60f, .45f, Rgb(50, 150, 140), .55f, 1f), SceneVeil.Mist(7f, 84f, .5f, Rgb(130, 148, 176), .4f, .78f, 1f) },
            },
            ["water_lagoon"] = new LivingScene
            {
                Zones = new[]
                {
                    MoveZone.Shine(.9f, .5f, 9f, 9f, .9f, .12f, .45f),                         // the stars twinkle
                    MoveZone.Water(234f, 432f, 0f, 0f, .95f, 130f, 26f, 5f, .5f, .7f, Rgb(80, 70, 130)), // the still water
                    MoveZone.Clouds(0f, 90f, 7f, 130f, 60f, .36f, .3f, .12f, .4f),                               // the clouds
                    MoveZone.Shine(.1f, .16f, 40f, 40f, .75f, .1f, .5f),                       // the crystals
                    MoveZone.Flow(0f, 18f, 40f, 6f, 20f, .5f, Rgb(110, 120, 170)),             // the falls
                },
                Pieces = new[]
                {
                    ScenePiece.Branch(728f, 118f, 588f, 106f, 60f, 2.2f, 4.4f), ScenePiece.Branch(668f, 34f, 622f, 36f, 26f, 1.5f, 3.5f),
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Glow, 230f, 70f, 80f, .6f, new Color(.7f, .6f, 1f), .012f), new SceneLight(LightKind.Glow, 322f, 146f, 70f, .6f, new Color(.4f, .85f, 1f), .012f),
                    new SceneLight(LightKind.Glow, 74f, 206f, 60f, .6f, new Color(.6f, .7f, 1f), .012f), new SceneLight(LightKind.Glow, 126f, 206f, 60f, .6f, new Color(.9f, .6f, 1f), .012f),
                    new SceneLight(LightKind.Glow, 244f, 154f, 60f, .8f, new Color(.7f, .4f, 1f), .012f), new SceneLight(LightKind.Glow, 366f, 100f, 60f, .5f, new Color(1f, .8f, .9f), .012f),
                    new SceneLight(LightKind.Glow, 660f, 204f, 60f, .6f, new Color(.8f, .7f, 1f), .012f), new SceneLight(LightKind.Glow, 692f, 374f, 70f, .6f, new Color(.7f, .7f, 1f), .01f),
                },
                Veils = new[] { SceneVeil.Mist(6f, 90f, .5f, Rgb(92, 104, 170), .42f, .8f, 1f) },
            },
        };
    }
}
