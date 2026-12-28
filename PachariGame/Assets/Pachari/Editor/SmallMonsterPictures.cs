using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The small pictures of the enemies (Art/Monsters, 256 pixels). The database holds these; the large ones lie under the same names in
    /// Resources/Pachari/Frontier and are only loaded for a fight (LargePictures). A new or changed large picture needs its small one: the menu makes all
    /// that are missing or old, and EnemyPictureTests says when one is. Averaged in linear light, as Unity makes the smaller copies of a picture itself.
    /// </summary>
    public static class SmallMonsterPictures
    {
        public const string Folder = "Assets/Pachari/Art/Monsters", LargeFolder = "Assets/Pachari/Resources/Pachari/Frontier";
        public const int Side = 256;

        /// <summary>The small picture for the enemy's icon. It is made when there is none yet; null without a large one.</summary>
        public static Texture2D Of(string name)
        {
            string path = $"{Folder}/{name}.png";
            if (!File.Exists(path) && !Make(name)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Pachari/Make Small Monster Pictures")]
        public static void MakeAll()
        {
            int made = 0;
            foreach (string file in Directory.GetFiles(Folder, "*.png"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (File.Exists($"{LargeFolder}/{name}.png") && Difference(name) > 1 && Make(name)) made++;
            }
            Debug.Log($"{made} small monster pictures made.");
        }

        /// <summary>Makes the small picture from the large one. False without a large one.</summary>
        public static bool Make(string name)
        {
            string large = $"{LargeFolder}/{name}.png", path = $"{Folder}/{name}.png";
            if (!File.Exists(large)) return false;
            Directory.CreateDirectory(Folder);
            var picture = Read(large);
            var small = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
            try
            {
                small.SetPixels32(Shrink(picture.GetPixels32(), picture.width, picture.height));
                File.WriteAllBytes(path, small.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); UnityEngine.Object.DestroyImmediate(small); }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.userData = PixelArtImporter.SmoothMarker;
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>How far the small picture is from what the large one would give: the mean over all pixels, 0 to 255.</summary>
        public static float Difference(string name)
        {
            Texture2D large = Read($"{LargeFolder}/{name}.png"), small = Read($"{Folder}/{name}.png");
            try
            {
                if (small.width != Side || small.height != Side) return 255;
                Color32[] should = Shrink(large.GetPixels32(), large.width, large.height), has = small.GetPixels32();
                long sum = 0;
                for (int i = 0; i < has.Length; i++)
                    sum += Math.Abs(has[i].r * has[i].a - should[i].r * should[i].a) + Math.Abs(has[i].g * has[i].a - should[i].g * should[i].a)
                        + Math.Abs(has[i].b * has[i].a - should[i].b * should[i].a) + 255 * Math.Abs(has[i].a - should[i].a);
                return sum / (255f * 4 * has.Length);
            }
            finally { UnityEngine.Object.DestroyImmediate(large); UnityEngine.Object.DestroyImmediate(small); }
        }

        private static Texture2D Read(string path)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!picture.LoadImage(File.ReadAllBytes(path))) throw new ArgumentException(path + " is no picture.");
            return picture;
        }

        internal static Color32[] Shrink(Color32[] pixels, int width, int height)
        {
            int by = width / Side;
            if (by < 1 || width != height || by * Side != width) throw new ArgumentException($"A monster's picture is a square of {Side}, 512, 1024 or 2048 pixels, not {width} x {height}.");
            var light = new float[256];
            for (int i = 0; i < 256; i++) light[i] = Mathf.GammaToLinearSpace(i / 255f);
            var small = new Color32[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int v = 0; v < by; v++)
                        for (int u = 0, i = (y * by + v) * width + x * by; u < by; u++, i++)
                        {
                            var p = pixels[i];
                            r += light[p.r] * p.a; g += light[p.g] * p.a; b += light[p.b] * p.a; a += p.a;
                        }
                    if (a < .5f * by * by) continue;
                    small[y * Side + x] = new Color32(Shade(r / a), Shade(g / a), Shade(b / a), (byte)(a / (by * by) + .5f));
                }
            return small;
        }

        private static byte Shade(float light) => (byte)(Mathf.Clamp01(Mathf.LinearToGammaSpace(light)) * 255 + .5f);
    }
}
