using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Pixel art under Assets/Pachari/Art is imported crisp: point filtering, no mipmaps, no
    /// compression, full size. The Blender renders are already quantized to the game palette.
    /// </summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/Pachari/Art/";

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
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            // Readable so FireLighting can build light/shadow overlays from character sprites.
            importer.isReadable = true;
        }
    }
}
