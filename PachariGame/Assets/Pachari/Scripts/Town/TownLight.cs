using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>A round pool of light on the ground of the town, in pixels of the ground picture. It is flatter than wide, as the ground is seen at an angle.</summary>
    public readonly struct TownLight
    {
        public const float Flat = .72f;
        public readonly Vector2 At;
        public readonly float Reach, Strength, Warmth;
        public TownLight(Vector2 at, float reach, float strength, float warmth) { At = at; Reach = reach; Strength = strength; Warmth = warmth; }

        /// <summary>How much of this light arrives here: its strength in the middle, 0 at its edge, with no edge to be seen.</summary>
        public float On(float x, float y)
        {
            float dx = (x - At.x) / Reach, dy = (y - At.y) / (Reach * Flat), left = 1f - dx * dx - dy * dy;
            return left <= 0f ? 0f : Strength * left * left;
        }
    }

    /// <summary>
    /// How dark the town is, and where it is lit. Everything follows from the town level (the levels of all houses together, 0 to 50) and the houses, so every
    /// single level changes a little, not only a new ground: the night over the picture grows thinner, and the pool of light at a house wider and warmer.
    /// </summary>
    public static class TownNight
    {
        /// <summary>The picture of a town in ruins keeps this much of the brightness of its ground.</summary>
        private const float Darkest = .40f, MostDark = .72f;

        /// <summary>How strong the night over the ground is, away from every light: 0 for none. The grounds are not equally bright, so each gets just as much night as the level needs.</summary>
        public static float Darkness(TownLayout layout, int ground, int townLevel)
        {
            var grounds = layout?.grounds;
            float part = Mathf.Clamp01(townLevel / (float)MaxLevel);
            if (grounds == null || grounds.Length == 0) return MostDark * (1f - part);
            float first = grounds[0].brightness * Darkest, last = grounds[^1].brightness, here = grounds[Mathf.Clamp(ground, 0, grounds.Length - 1)].brightness;
            return Mathf.Clamp(1f - Mathf.Lerp(first, last, part) / here, 0f, MostDark);
        }

        public static int MaxLevel => TownCatalog.Buildings.Count * TownCatalog.MaxLevel;

        /// <summary>Every light that burns: the fire, the lanterns of the ground, and the houses.</summary>
        public static List<TownLight> Lights(TownLayout layout, int ground, System.Func<string, int> levelOf)
        {
            var lights = new List<TownLight> { new(new Vector2(1227, 600), 430f, 1f, 1f) };
            if (layout.grounds is { Length: > 0 })
            {
                var lamps = layout.grounds[Mathf.Clamp(ground, 0, layout.grounds.Length - 1)].lamps;
                for (int i = 0; i + 1 < lamps.Length; i += 2) lights.Add(new TownLight(new Vector2(lamps[i], lamps[i + 1] + 40), 215f, .92f, .9f));
            }
            foreach (var house in layout.buildings) lights.Add(At(layout, house, levelOf(house.id)));
            return lights;
        }

        // Rubble has no light of its own. It only stands out a little from the night, so that one sees what can be rebuilt.
        private static TownLight At(TownLayout layout, TownLayout.Building house, int level)
        {
            var body = house.Get(level)?.Body(layout.Cell) ?? new RectInt(house.door[0] - 50, house.door[1] - 80, 100, 80);
            var middle = new Vector2(body.center.x, body.yMax - Mathf.Min(body.height * .42f, 90f));
            return level == 0 ? new TownLight(middle, 175f, .50f, 0f) : new TownLight(middle, 210f + 36f * level, .66f + .06f * level, .25f + .15f * level);
        }

        /// <summary>How bright it is here through all lights together, 0 to 1.</summary>
        public static float LightOn(IReadOnlyList<TownLight> lights, float x, float y)
        {
            float dark = 1f;
            for (int i = 0; i < lights.Count; i++) dark *= 1f - lights[i].On(x, y);
            return 1f - dark;
        }
    }
}
