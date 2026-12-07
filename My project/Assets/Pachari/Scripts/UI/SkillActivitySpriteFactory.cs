using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Builds tiny animated pixel workers for active skills without extra UI panels or imported art.</summary>
    internal static class SkillActivitySpriteFactory
    {
        private const int Width = 32;
        private const int Height = 42;

        public static Texture2D[] CreateFrames(SkillDefinition skill) => new[]
        {
            CreateFrame(skill, false),
            CreateFrame(skill, true)
        };

        private static Texture2D CreateFrame(SkillDefinition skill, bool secondPose)
        {
            var pixels = new Color32[Width * Height];
            var outline = new Color32(35, 31, 33, 255);
            var shadow = new Color32(65, 48, 42, 255);
            var skin = new Color32(224, 163, 112, 255);
            var skinShade = new Color32(177, 111, 78, 255);
            var hair = new Color32(65, 43, 35, 255);
            var hairLight = new Color32(119, 72, 48, 255);
            var boots = new Color32(83, 53, 39, 255);
            var cloth = skill != null && skill.Group == SkillGroup.Crafting
                ? new Color32(162, 91, 48, 255)
                : skill != null && skill.Group == SkillGroup.Combat
                    ? new Color32(124, 60, 57, 255)
                    : new Color32(83, 120, 75, 255);
            var clothLight = new Color32((byte)Mathf.Min(255, cloth.r + 36), (byte)Mathf.Min(255, cloth.g + 34),
                (byte)Mathf.Min(255, cloth.b + 24), 255);
            var tool = new Color32(192, 185, 161, 255);
            var toolDark = new Color32(91, 75, 58, 255);

            // Boots and legs shift by a pixel between frames for a small working step.
            DrawRect(pixels, 9, 4 + (secondPose ? 1 : 0), 8, 4, outline);
            DrawRect(pixels, 10, 5 + (secondPose ? 1 : 0), 6, 3, boots);
            DrawRect(pixels, 17, 4 + (secondPose ? 0 : 1), 8, 4, outline);
            DrawRect(pixels, 18, 5 + (secondPose ? 0 : 1), 6, 3, boots);
            DrawRect(pixels, 10, 8, 6, 9, outline);
            DrawRect(pixels, 11, 9, 4, 7, shadow);
            DrawRect(pixels, 18, 8, 6, 9, outline);
            DrawRect(pixels, 19, 9, 4, 7, shadow);

            // Tunic, belt and arms.
            DrawRect(pixels, 8, 15, 17, 14, outline);
            DrawRect(pixels, 10, 16, 13, 11, cloth);
            DrawRect(pixels, 11, 24, 10, 2, clothLight);
            DrawRect(pixels, 9, 14, 15, 3, toolDark);
            DrawRect(pixels, 10, 15, 13, 1, new Color32(196, 150, 82, 255));
            DrawRect(pixels, 6, 18, 5, 9, outline);
            DrawRect(pixels, 7, 19, 3, 6, cloth);
            DrawRect(pixels, 8, 18, 3, 3, skinShade);
            DrawRect(pixels, 22, 18, 5, 8, outline);
            DrawRect(pixels, 23, 19, 3, 5, skin);
            DrawRect(pixels, 22, 18, 3, 3, skinShade);

            // Friendly side-facing face, hair and a small cap in each skill family's palette.
            DrawRect(pixels, 11, 28, 13, 11, outline);
            DrawRect(pixels, 12, 29, 10, 8, skin);
            DrawRect(pixels, 12, 29, 2, 5, skinShade);
            DrawRect(pixels, 12, 35, 10, 3, hair);
            DrawRect(pixels, 13, 36, 8, 2, hairLight);
            DrawRect(pixels, 20, 32, 2, 2, outline);
            DrawRect(pixels, 10, 37, 15, 3, outline);
            DrawRect(pixels, 12, 38, 11, 1, clothLight);
            DrawRect(pixels, 14, 40, 9, 2, outline);
            DrawRect(pixels, 16, 40, 6, 1, cloth);

            DrawTool(pixels, skill != null ? skill.Id : "", secondPose, tool, toolDark, outline);

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"{(skill != null ? skill.Id : "skill")}_activity_{(secondPose ? 2 : 1)}",
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void DrawTool(Color32[] pixels, string skillId, bool raised, Color32 metal, Color32 wood, Color32 outline)
        {
            int handX = 24;
            int handY = 22;
            int tipX = raised ? 30 : 28;
            int tipY = raised ? 34 : 30;
            DrawLine(pixels, handX, handY, tipX, tipY, wood);
            DrawPixel(pixels, handX, handY, outline);

            switch (skillId)
            {
                case "woodcutting":
                    DrawRect(pixels, tipX - 2, tipY - 1, 6, 4, outline);
                    DrawRect(pixels, tipX, tipY, 4, 2, metal);
                    DrawPixel(pixels, tipX + 3, tipY, new Color32(230, 218, 181, 255));
                    break;
                case "mining":
                    DrawLine(pixels, tipX - 4, tipY + 1, tipX + 4, tipY - 1, outline);
                    DrawLine(pixels, tipX - 3, tipY + 1, tipX + 3, tipY - 1, metal);
                    break;
                case "herbalism":
                case "farming":
                    DrawLine(pixels, tipX - 1, tipY - 2, tipX + 2, tipY + 2, outline);
                    DrawPixel(pixels, tipX - 3, tipY + 2, new Color32(91, 163, 78, 255));
                    DrawPixel(pixels, tipX - 2, tipY + 4, new Color32(126, 190, 89, 255));
                    DrawPixel(pixels, tipX + 3, tipY + 2, new Color32(146, 199, 98, 255));
                    if (skillId == "farming") DrawLine(pixels, tipX - 3, tipY + 3, tipX + 4, tipY + 1, metal);
                    break;
                case "cooking":
                    DrawLine(pixels, tipX, tipY, tipX + 5, tipY + 1, wood);
                    DrawRect(pixels, tipX + 3, tipY + 1, 6, 5, outline);
                    DrawRect(pixels, tipX + 4, tipY + 2, 4, 3, metal);
                    break;
                case "smithing":
                    DrawRect(pixels, tipX - 2, tipY + 1, 6, 4, outline);
                    DrawRect(pixels, tipX - 1, tipY + 2, 4, 2, metal);
                    break;
                case "woodworking":
                    DrawLine(pixels, tipX - 1, tipY - 1, tipX + 3, tipY + 2, outline);
                    DrawLine(pixels, tipX, tipY, tipX + 3, tipY + 2, metal);
                    DrawPixel(pixels, tipX + 3, tipY + 3, metal);
                    break;
                case "leatherworking":
                    DrawLine(pixels, tipX - 1, tipY - 2, tipX + 3, tipY + 3, outline);
                    DrawLine(pixels, tipX, tipY - 1, tipX + 3, tipY + 3, metal);
                    DrawPixel(pixels, tipX - 2, tipY, new Color32(168, 52, 46, 255));
                    DrawPixel(pixels, tipX - 3, tipY + 2, new Color32(168, 52, 46, 255));
                    break;
                case "alchemy":
                    DrawRect(pixels, tipX, tipY, 6, 7, outline);
                    DrawRect(pixels, tipX + 1, tipY + 1, 4, 5, new Color32(121, 194, 175, 255));
                    DrawRect(pixels, tipX + 1, tipY + 5, 4, 1, new Color32(208, 191, 94, 255));
                    break;
                case "ranged":
                case "hunting":
                    DrawLine(pixels, tipX, tipY - 4, tipX + 2, tipY, outline);
                    DrawLine(pixels, tipX + 2, tipY, tipX, tipY + 4, outline);
                    DrawLine(pixels, tipX, tipY - 3, tipX + 1, tipY, new Color32(198, 145, 75, 255));
                    DrawLine(pixels, tipX + 1, tipY, tipX, tipY + 3, new Color32(198, 145, 75, 255));
                    break;
                case "magic":
                    DrawPixel(pixels, tipX, tipY, new Color32(176, 117, 227, 255));
                    DrawPixel(pixels, tipX - 1, tipY + 1, new Color32(126, 194, 245, 255));
                    DrawPixel(pixels, tipX + 1, tipY - 1, new Color32(255, 224, 126, 255));
                    break;
                case "defence":
                    DrawRect(pixels, tipX, tipY, 7, 8, outline);
                    DrawRect(pixels, tipX + 1, tipY + 1, 5, 6, new Color32(133, 158, 171, 255));
                    DrawRect(pixels, tipX + 2, tipY + 2, 3, 4, new Color32(187, 199, 191, 255));
                    break;
                case "melee":
                default:
                    DrawLine(pixels, tipX - 1, tipY - 2, tipX + 4, tipY + 4, outline);
                    DrawLine(pixels, tipX, tipY - 1, tipX + 3, tipY + 3, metal);
                    DrawLine(pixels, tipX - 2, tipY - 1, tipX + 2, tipY - 4, wood);
                    break;
            }
        }

        private static void DrawRect(Color32[] pixels, int x, int y, int width, int height, Color32 color)
        {
            for (int py = y; py < y + height; py++)
                for (int px = x; px < x + width; px++)
                    DrawPixel(pixels, px, py, color);
        }

        private static void DrawLine(Color32[] pixels, int x0, int y0, int x1, int y1, Color32 color)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                DrawPixel(pixels, x0, y0, color);
                if (x0 == x1 && y0 == y1) break;
                int twice = 2 * error;
                if (twice >= dy) { error += dy; x0 += sx; }
                if (twice <= dx) { error += dx; y0 += sy; }
            }
        }

        private static void DrawPixel(Color32[] pixels, int x, int y, Color32 color)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            pixels[y * Width + x] = color;
        }
    }
}
