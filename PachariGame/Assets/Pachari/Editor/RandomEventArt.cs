using System.IO;
using Pachari.Game;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// TEMP pictures for the random events: a flat shape in one colour with the word TEMP, drawn here in code and saved as
    /// Resources/Pachari/Events/(event id).png. Painting over the file is enough; nothing else has to change.
    /// </summary>
    public static class RandomEventArt
    {
        private const string Folder = "Assets/Pachari/Resources/Pachari/Events";
        private const string Neighbour = "Assets/Pachari/Resources/Pachari/Frontier/ancient_dragon.png";

        [MenuItem("Pachari/Draw Missing TEMP Event Pictures")]
        public static void Draw()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));
            foreach (var what in RandomEventCatalog.All)
                TempArt.SavePicture($"{Folder}/{what.Id}.png", Neighbour, 64, 2, ColorOf(what.Id), (x, y) => Inside(what.Id, x - 31.5f, y - 40f));
            AssetDatabase.SaveAssets();
        }

        private static Color ColorOf(string id) => id switch
        {
            "lost_traveller" => new Color(.45f, .55f, .75f),
            "shiny_crow" => new Color(.38f, .36f, .50f),
            "old_master" => new Color(.72f, .62f, .50f),
            "lost_chest" => new Color(.66f, .44f, .24f),
            "after_the_rain" => new Color(.42f, .62f, .78f),
            "bees" => new Color(.92f, .74f, .26f),
            "fallen_tree" => new Color(.56f, .40f, .26f),
            "hollow_wall" => new Color(.56f, .58f, .62f),
            "strange_fish" => new Color(.95f, .62f, .24f),
            "unknown_plant" => new Color(.40f, .70f, .42f),
            "fresh_tracks" => new Color(.60f, .48f, .36f),
            "broken_cart" => new Color(.70f, .52f, .32f),
            "hungry_guests" => new Color(.80f, .42f, .34f),
            "humming_bottle" => new Color(.62f, .40f, .78f),
            _ => new Color(.64f, .60f, .42f),
        };

        private static bool Disc(float x, float y, float cx, float cy, float rx, float ry) =>
            (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1f;

        // x and y run from the middle of the picture; y goes up. The space below -20 is for the word.
        private static bool Inside(string id, float x, float y)
        {
            switch (id)
            {
                case "lost_traveller": return Disc(x, y, 0, 10, 22, 4) || Disc(x, y, 0, 13, 11, 8) || Disc(x, y, 0, 2, 8, 8) || (y < -6 && y > -20 && Mathf.Abs(x) < 8 - y * .4f);
                case "shiny_crow": return Disc(x, y, -2, -4, 15, 11) || Disc(x, y, 12, 8, 8, 7) || (x > 18 && x < 28 && Mathf.Abs(y - 8) < (28 - x) * .4f) || (x < -14 && x > -27 && Mathf.Abs(y + 8) < 4);
                case "old_master": return Disc(x, y, 0, 9, 10, 10) || (y < 4 && y > -20 && Mathf.Abs(x) < (y + 20) * .55f) || (Mathf.Abs(x - 20) < 2 && y > -20 && y < 18);
                case "lost_chest": return Mathf.Abs(x) < 22 && (y > -18 && y < 2 || y >= 4 && Disc(x, y, 0, 4, 22, 13));
                case "after_the_rain": return Disc(x, y, 0, -16, 26, 5) || (Mathf.Abs(x + 12) < 4 - Mathf.Abs(y - 10) * .4f) || (Mathf.Abs(x - 2) < 5 - Mathf.Abs(y - 2) * .4f) || (Mathf.Abs(x - 15) < 4 - Mathf.Abs(y - 12) * .4f);
                case "bees": return Bee(x + 12, y - 8) || Bee(x - 13, y - 2) || Bee(x + 4, y + 11);
                case "fallen_tree": return Mathf.Abs(y + 8) < 9 && x > -26 && x < 18 || Disc(x, y, 18, -8, 6, 9) && !Disc(x, y, 18, -8, 3, 5) || (Mathf.Abs(x + 8 + (y - 8) * .6f) < 3 && y > 0 && y < 16);
                case "hollow_wall": return Mathf.Abs(x) < 25 && y > -19 && y < 18 && !Disc(x, y, 2, -2, 9, 12) && (((int)(y + 40)) % 9 != 0);
                case "strange_fish": return Disc(x, y, -3, 0, 18, 11) && !Disc(x, y, -13, 3, 2, 2) || (x > 12 && x < 27 && Mathf.Abs(y) < (x - 9) * .8f);
                case "unknown_plant": return (Mathf.Abs(x) < 2 && y > -20 && y < 6) || Disc(x, y, 0, 11, 8, 8) && !Disc(x, y, 0, 11, 3, 3) || Disc(x, y, -10, -7, 10, 4) || Disc(x, y, 10, -11, 10, 4);
                case "fresh_tracks": return Paw(x + 12, y - 8) || Paw(x - 12, y + 6);
                case "broken_cart": return (Mathf.Abs(x) < 25 && y > -4 && y < 12) || Wheel(x + 15, y + 11) || (Mathf.Abs(x - 16) < 2 && y < -4 && y > -14);
                case "hungry_guests": return Disc(x, y, -16, 4, 7, 7) || Disc(x, y, 0, 9, 7, 7) || Disc(x, y, 16, 4, 7, 7) || (Mathf.Abs(x) < 26 && y > -14 && y < -6);
                case "humming_bottle": return Disc(x, y, -4, -8, 12, 12) || (Mathf.Abs(x + 4) < 4 && y > 0 && y < 16) || (Mathf.Abs(x - 17) < 1.6f && y > 0 && y < 16) || Disc(x, y, 14.5f, 0, 4, 3);
                default: return (Mathf.Abs(x + 11) < 12 && Mathf.Abs(y + 9) < 10) || (Mathf.Abs(x - 14) < 11 && Mathf.Abs(y + 11) < 8) || (Mathf.Abs(x) < 10 && Mathf.Abs(y - 10) < 8);
            }
        }

        private static bool Bee(float x, float y) => (Disc(x, y, 0, 0, 9, 6) && ((int)(x + 30)) % 5 != 0) || Disc(x, y, -2, 7, 4, 4) || Disc(x, y, 4, 7, 4, 4);
        private static bool Paw(float x, float y) => Disc(x, y, 0, -3, 6, 5) || Disc(x, y, -7, 4, 2.5f, 3) || Disc(x, y, 0, 7, 2.5f, 3) || Disc(x, y, 7, 4, 2.5f, 3);
        private static bool Wheel(float x, float y) => Disc(x, y, 0, 0, 9, 9) && !Disc(x, y, 0, 0, 5, 5) || Disc(x, y, 0, 0, 2, 2);
    }
}
