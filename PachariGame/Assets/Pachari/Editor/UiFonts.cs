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
            // Joined letters such as "fi" have no character of their own. Unity would draw them into the file at the first use.
            foreach (uint glyph in JoinedLetters(font)) made.GetType().GetMethod("TryAddGlyphInternal", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(made, new object[] { glyph, null, true });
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
        // Reads the font file's own list of joined letters (the table GSUB, lookups of type 4).
        private static System.Collections.Generic.IEnumerable<uint> JoinedLetters(Font font)
        {
            var b = System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(font));
            int U16(int at) => b[at] << 8 | b[at + 1];
            int U32(int at) => U16(at) << 16 | U16(at + 2);
            int gsub = 0;
            for (int i = 0; i < U16(4); i++)
                if (System.Text.Encoding.ASCII.GetString(b, 12 + i * 16, 4) == "GSUB") gsub = U32(12 + i * 16 + 8);
            if (gsub == 0) yield break;
            int lookups = gsub + U16(gsub + 8);
            for (int l = 0; l < U16(lookups); l++)
            {
                int lookup = lookups + U16(lookups + 2 + l * 2);
                for (int s = 0; s < U16(lookup + 4); s++)
                {
                    int part = lookup + U16(lookup + 6 + s * 2), type = U16(lookup);
                    if (type == 7) { type = U16(part + 2); part += U32(part + 4); } // points on to a table further away
                    if (type != 4) continue;
                    for (int set = 0; set < U16(part + 4); set++)
                    {
                        int group = part + U16(part + 6 + set * 2);
                        for (int n = 0; n < U16(group); n++) yield return (uint)U16(group + U16(group + 2 + n * 2));
                    }
                }
            }
        }
    }
}
