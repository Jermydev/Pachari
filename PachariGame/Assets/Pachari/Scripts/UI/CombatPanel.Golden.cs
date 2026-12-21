using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>A golden enemy on the combat screen: its own picture tinted gold, a warm glow behind it and a few sparks. No new art.</summary>
    public sealed partial class CombatPanel
    {
        private const int Sparks = 6;
        private VisualElement goldenGlow;
        private readonly VisualElement[] goldenSparks = new VisualElement[Sparks];
        private bool goldenShown;
        private static Texture2D glowTexture;

        /// <summary>The colour of a golden enemy's picture.</summary>
        public static readonly Color GoldenTint = new(1f, .8f, .3f);

        /// <summary>A soft golden light, bright in the middle. Also behind a rare find.</summary>
        internal static Texture2D Glow()
        {
            if (glowTexture != null) return glowTexture;
            const int size = 64;
            glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Golden glow", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float far = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1).magnitude, light = Mathf.Clamp01(1 - far);
                    pixels[y * size + x] = new Color32(255, 206, 84, (byte)(light * light * 235));
                }
            glowTexture.SetPixels32(pixels);
            glowTexture.Apply();
            return glowTexture;
        }

        private void ShowGolden(float time, bool animate)
        {
            bool golden = combat.IsGolden && !combat.IsEnemyDefeated;
            if (golden != goldenShown)
            {
                goldenShown = golden;
                if (golden && goldenGlow == null) BuildGolden();
                if (goldenGlow != null) goldenGlow.style.display = golden ? DisplayStyle.Flex : DisplayStyle.None;
                foreach (var spark in goldenSparks) if (spark != null) spark.style.display = golden && animate && GameSettings.FightEffects ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!golden) return;
            var area = enemyPortrait.layout;
            goldenGlow.style.left = area.x - area.width * .12f;
            goldenGlow.style.top = area.y - area.height * .08f;
            goldenGlow.style.width = area.width * 1.24f;
            goldenGlow.style.height = area.height * 1.16f;
            bool moves = animate && GameSettings.FightEffects;
            goldenGlow.style.opacity = moves ? .8f + .2f * Mathf.Sin(time * 3f) : .9f;
            if (!moves) return;
            for (int i = 0; i < Sparks; i++)
            {
                float turn = Mathf.Repeat(time * .35f + i / (float)Sparks, 1f), side = Mathf.Sin(i * 2.4f) * .38f;
                goldenSparks[i].style.left = area.x + area.width * (.5f + side + .03f * Mathf.Sin(time * 2 + i));
                goldenSparks[i].style.top = area.y + area.height * (.92f - .8f * turn);
                goldenSparks[i].style.opacity = Mathf.Sin(turn * Mathf.PI);
            }
        }

        private void BuildGolden()
        {
            var scene = enemyPortrait.parent;
            goldenGlow = new VisualElement { name = "golden-glow", pickingMode = PickingMode.Ignore };
            goldenGlow.AddToClassList("golden-glow");
            goldenGlow.style.backgroundImage = Glow();
            scene.Insert(scene.IndexOf(enemyPortrait), goldenGlow);
            for (int i = 0; i < Sparks; i++)
            {
                goldenSparks[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                goldenSparks[i].AddToClassList("golden-spark");
                scene.Insert(scene.IndexOf(enemyPortrait) + 1, goldenSparks[i]);
            }
        }
    }
}
