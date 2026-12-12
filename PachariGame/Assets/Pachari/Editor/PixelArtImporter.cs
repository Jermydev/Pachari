using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Pixel art under Assets/Pachari/Art is imported crisp: point filtering, no mipmaps, full size.
    /// The small Blender renders (icons, camp) stay uncompressed so every texel keeps its exact
    /// palette colour. The large skill backdrops are compressed at high quality (BC7 on desktop):
    /// a fraction of the memory, with no visible change at their size.
    /// </summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/Pachari/Art/";
        private const string CampFolder = ArtFolder + "Camp/";
        private const string BackdropFolder = ArtFolder + "SkillBackdrops/";

        // The character sheets include a very faint rectangular matte. Clear
        // the low-alpha floor at import, then ease into the existing edge alpha.
        // This keeps dark outlines and magic effects without fading the entire actor.
        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!assetPath.StartsWith("Assets/Pachari/Resources/Pachari/Frontier/") ||
                texture.width <= 32 || texture.width != texture.height) return;

            var pixels = texture.GetPixels32();
            bool changed = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte alpha = pixels[i].a;
                if (alpha == 0 || alpha >= 72) continue;
                float edge = Mathf.InverseLerp(20, 72, alpha);
                pixels[i].a = (byte)Mathf.RoundToInt(alpha * Mathf.SmoothStep(0f, 1f, edge));
                changed = true;
            }
            if (changed) texture.SetPixels32(pixels);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = assetPath.StartsWith(BackdropFolder)
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            // Only the camp art is read on the CPU (FireLighting builds light/shadow overlays from
            // the character sprites). Anything else readable would keep a second copy in memory.
            importer.isReadable = assetPath.StartsWith(CampFolder);
        }
    }
}
