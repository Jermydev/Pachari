#if UNITY_ANDROID // Only a project that is switched to Android knows this rule: on Windows no picture is imported again because of it.
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// How pictures are packed for a phone (ASTC). Everything at the finest setting would take nearly twice the room it has to
    /// take. Large paintings are soft and lose nothing one can see at 6x6, pictures of items and people take 5x5, and pixel art
    /// that must keep its exact colors stays as it is. ASTC takes any size, so the paintings with 941 rows are packed here too.
    /// Runs after PixelArtImporter, whose choice (packed or not, sharp or smooth) it goes by.
    /// </summary>
    public sealed class PhonePictureSizes : AssetPostprocessor
    {
        private const int PaintingFrom = 700, SmallTo = 128;

        public override uint GetVersion() => 2;
        public override int GetPostprocessOrder() => 10;

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (!assetPath.StartsWith("Assets/Pachari/") || importer.isReadable) return;
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            bool isPacked = importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (FormatFor(Mathf.Min(Mathf.Max(width, height), importer.maxTextureSize), isPacked) is not { } format) return;
            // Unity packs no picture that has smaller copies of itself and sides like 768 x 512: the maps and the pictures of the stories took
            // six times the room. On a phone they are drawn about as large as they are, so they do without the copies.
            if (isPacked && Mathf.Max(width, height) >= PaintingFrom && !(Mathf.IsPowerOfTwo(width) && Mathf.IsPowerOfTwo(height))) importer.mipmapEnabled = false;
            var phone = importer.GetPlatformTextureSettings("Android");
            phone.overridden = true;
            phone.maxTextureSize = importer.maxTextureSize;
            phone.format = format;
            phone.compressionQuality = 50;
            importer.SetPlatformTextureSettings(phone);
        }

        /// <summary>Null: as it is on a computer.</summary>
        internal static TextureImporterFormat? FormatFor(int longSide, bool isPacked) =>
            longSide >= PaintingFrom ? TextureImporterFormat.ASTC_6x6
            : isPacked && longSide >= SmallTo ? TextureImporterFormat.ASTC_5x5
            : null;
    }
}
#endif
