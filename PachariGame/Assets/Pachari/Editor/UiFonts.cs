using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the interface's font assets from the font files in UI/Fonts. Every letter they have is drawn into them here, so
    /// nothing has to be made the first time a letter is shown and playing in the editor does not change the files.
    /// Merriweather is for titles, menu names and buttons, Alegreya Sans for text and numbers (both free to sell with a game,
    /// see README.txt beside them). They hold the letters of English, Spanish, Portuguese, German and French.
    /// </summary>
    public static class UiFonts
    {
        private const string Folder = "Assets/Pachari/UI/Fonts/";

        [MenuItem("Pachari/Build UI fonts")]
        public static void Build()
        {
            Make("Merriweather-Bold", 0.94f);
            var bold = Make("AlegreyaSansEvenDigits-Bold", 1.15f);
            var text = Make("AlegreyaSansEvenDigits-Medium", 1.15f);
            // "bold" in the styles uses the real bold letters instead of thickened ones.
            text.fontWeightTable[7].regularTypeface = bold;
            EditorUtility.SetDirty(text);
            AssetDatabase.SaveAssets();
        }

        /// <param name="size">Alegreya's letters are small for their size and Merriweather's are large: this evens them out,
        /// so a style can use either at the same size.</param>
        private static FontAsset Make(string name, float size)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(Folder + name + ".ttf");
            string path = Folder + name + ".asset";
            var made = FontAsset.CreateFontAsset(font, 60, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            // Latin letters, then dashes, quotes, dots, the euro, trade mark and minus signs.
            var letters = Enumerable.Range(0x20, 0x160).Concat(Enumerable.Range(0x2010, 0x35)).Concat(new[] { 0x20AC, 0x2122, 0x2212 });
            made.TryAddCharacters(letters.Select(c => (uint)c).ToArray(), out _);
            // Lines as high as those of the font the screens were laid out with, so every box still fits.
            var face = made.faceInfo;
            face.scale = size;
            face.ascentLine = 0.92f * face.pointSize / size;
            face.descentLine = -0.23f * face.pointSize / size;
            face.lineHeight = 1.15f * face.pointSize / size;
            made.faceInfo = face;
            made.name = name;

            // Written over the old file where there is one, so the style sheets keep pointing at it.
            string guid = AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets);
            string meta = System.IO.Path.GetFullPath(path + ".meta"), kept = guid.Length > 0 ? System.IO.File.ReadAllText(meta) : null;
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(made, path);
            made.material.name = name + " Material";
            made.atlasTexture.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(made.material, made);
            AssetDatabase.AddObjectToAsset(made.atlasTexture, made);
            var fields = new SerializedObject(made);
            fields.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false; // the letters ship with the game
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(made);
            if (kept != null) System.IO.File.WriteAllText(meta, kept);
            return made;
        }
    }
}
