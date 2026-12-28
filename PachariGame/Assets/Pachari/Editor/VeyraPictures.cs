using System;
using System.IO;
using System.Linq;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Takes new pictures for Veyra's last fight: the queen she is at first, and the monster she becomes (SecondForms). Give it painted files of 1024 x 1024 with
    /// nothing behind the figure. They look to the left, where the player stands. Safe to run again: a new file takes the place of the old one.
    /// The crack begins at the button on the queen's collar, so another queen needs its place in SecondForms, too.
    /// </summary>
    public static class VeyraPictures
    {
        public const string Folder = "Assets/Pachari/Resources/Pachari/Frontier", Queen = "veyra_queen", Monster = "veyra_monster";
        private const string BossId = "hollow_sovereign";
        private const int Side = 1024;

        [MenuItem("Pachari/Take Veyra's Pictures")]
        private static void Choose() => Take(EditorUtility.OpenFilePanel("The queen (Cancel: keep her)", "", "png"), EditorUtility.OpenFilePanel("The monster (Cancel: keep it)", "", "png"));

        /// <param name="queen">The painted file; empty leaves the picture as it is.</param>
        /// <param name="monster">The same for the monster.</param>
        /// <param name="turnQueen">She was painted looking to the right.</param>
        /// <param name="turnMonster">The same for the monster.</param>
        public static void Take(string queen, string monster, bool turnQueen = false, bool turnMonster = false)
        {
            var figure = Import(queen, Queen, turnQueen);
            Import(monster, Monster, turnMonster);
            if (figure == null) return;
            SmallMonsterPictures.Make(Queen);
            figure = SmallMonsterPictures.Of(Queen);
            // The queen is the picture of the enemy itself, so the trophy, the list of fights and the monster book show her as well.
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            foreach (var enemy in database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy).Where(e => e.Id == BossId)) enemy.EditorSetIcon(figure);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
        }

        private static Texture2D Import(string file, string name, bool turn)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, Checked(file, turn));
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.userData = PixelArtImporter.SmoothMarker; // smooth and with smaller copies of itself: sharp at the size of a fight and small in a list
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static byte[] Checked(string file, bool turn)
        {
            var bytes = File.ReadAllBytes(file);
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!picture.LoadImage(bytes) || picture.width != Side || picture.height != Side)
                    throw new ArgumentException($"{Path.GetFileName(file)} has to be a picture of {Side} x {Side}.");
                var pixels = picture.GetPixels32();
                if (pixels[^1].a > 0 && pixels[Side * (Side - 1)].a > 0) throw new ArgumentException($"{Path.GetFileName(file)} has something painted behind the figure.");
                if (!turn) return bytes;
                for (int y = 0; y < Side; y++) Array.Reverse(pixels, y * Side, Side);
                picture.SetPixels32(pixels);
                return picture.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); }
        }
    }
}
