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
        // Raise this when a rule below changes. Unity then imports the pictures again after the new rule has compiled; otherwise a
        // project that gets new pictures and a new rule in one update imports the pictures with the old rule and keeps them so.
        public override uint GetVersion() => 7;

        private const string ArtFolder = "Assets/Pachari/Art/";
        private const string CampFolder = ArtFolder + "Camp/";
        // The pictures behind whole pages. Those of the skills are loaded by name when their page opens; those of the bank and the quests are named by the style sheet.
        private const string SkillPageFolder = "Assets/Pachari/Resources/Pachari/Backdrops/", OtherPageFolder = ArtFolder + "SkillBackdrops/";
        private const string FrontierFolder = "Assets/Pachari/Resources/Pachari/Frontier/";
        private const string SlotFolder = "Assets/Pachari/Resources/Pachari/EquipmentSlots/";

        private void OnPostprocessTexture(Texture2D texture)
        {
            ClearFaintMatte(texture);
            var importer = (TextureImporter)assetImporter;
            if (!assetPath.StartsWith("Assets/Pachari/") || importer.textureCompression == TextureImporterCompression.Uncompressed ||
                !importer.alphaIsTransparency || !importer.DoesSourceTextureHaveAlpha()) return;
            for (int level = 0; level < texture.mipmapCount; level++)
            {
                var pixels = texture.GetPixels32(level);
                if (EvenOutEmptyBlocks(pixels, Mathf.Max(1, texture.width >> level), Mathf.Max(1, texture.height >> level), importer.filterMode == FilterMode.Point))
                    texture.SetPixels32(pixels, level);
            }
        }

        private const int BlockSide = 4;

        /// <summary>
        /// Compression packs a picture in blocks of 4 x 4 pixels, and one bit of it is shared by colour and transparency. Unity spreads the colours of
        /// the edge over the empty part around a figure, row by row, and a block with several such colours could come out not quite empty:
        /// thin bright lines stood beside the fighters and the monsters. A block that is empty and has only one colour stays empty.
        /// </summary>
        /// <param name="alsoAtEdges">Where a block is partly painted, its empty pixels take the colour of that part. Only for a picture that is drawn sharp:
        /// there an empty pixel is never mixed with the one beside it.</param>
        /// <returns>Whether anything was changed.</returns>
        public static bool EvenOutEmptyBlocks(Color32[] pixels, int width, int height, bool alsoAtEdges)
        {
            bool changed = false;
            for (int low = 0; low < height; low += BlockSide)
            for (int left = 0; left < width; left += BlockSide)
            {
                int right = Mathf.Min(left + BlockSide, width), high = Mathf.Min(low + BlockSide, height), count = (right - left) * (high - low);
                int solid = 0;
                for (int y = low; y < high; y++)
                for (int x = left; x < right; x++) solid += pixels[y * width + x].a;
                if (solid > 0 && !alsoAtEdges) continue;
                // The average of what is painted, the more solid the more it counts; in an empty block the average of all.
                int red = 0, green = 0, blue = 0;
                for (int y = low; y < high; y++)
                for (int x = left; x < right; x++)
                {
                    var pixel = pixels[y * width + x];
                    int weight = solid > 0 ? pixel.a : 1;
                    red += pixel.r * weight; green += pixel.g * weight; blue += pixel.b * weight;
                }
                int all = solid > 0 ? solid : count;
                var colour = new Color32((byte)(red / all), (byte)(green / all), (byte)(blue / all), 0);
                for (int y = low; y < high; y++)
                for (int x = left; x < right; x++)
                {
                    var pixel = pixels[y * width + x];
                    if (pixel.a > 0 || pixel.r == colour.r && pixel.g == colour.g && pixel.b == colour.b) continue;
                    pixels[y * width + x] = colour;
                    changed = true;
                }
            }
            return changed;
        }

        // The character sheets include a very faint rectangular matte. Clear
        // the low-alpha floor at import, then ease into the existing edge alpha.
        // This keeps dark outlines and magic effects without fading the entire actor.
        private void ClearFaintMatte(Texture2D texture)
        {
            if (IsSmoothPicture || !assetPath.StartsWith(FrontierFolder) ||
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

        // Big paintings outside Art (the title logo's flame frames, the merchant portrait) are loaded
        // from Resources, which always ships, so they get the same high-quality compression.
        private const string LogoFireFolder = "Assets/Pachari/Resources/LogoFire/";
        private const string MerchantPortrait = "Assets/Pachari/Resources/Pachari/TravelingMerchant.png";

        // A full painting (a backdrop, the logo) rather than a small sprite: compressing it at high
        // quality looks the same at its size and takes a quarter of the memory. Block compression
        // needs both sides to be multiples of 4; anything else stays uncompressed.
        private static bool IsLargePainting(TextureImporter importer)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            return Mathf.Min(width, height) >= 360 && width % 4 == 0 && height % 4 == 0;
        }

        // Painted pictures that are not pixel art (the AI made icons and bosses) carry this word in their
        // .meta file (userData). They keep smooth scaling and mipmaps, so they stay clear when drawn
        // smaller or larger and do not shimmer, and the alpha clean-up above must not thin their edges.
        public const string SmoothMarker = "smooth";
        // An item picture is drawn at 16 to 90 pixels, so 128 are plenty: all of them are in memory the whole time, and at 256 they took
        // 100 MB. Only a few are shown big: rare and legendary pieces when they are found, and chests when they are opened. Those carry
        // the longer word and keep 256 (SkillIconTests knows which).
        public const string BigSmoothMarker = "smooth big";
        // A painted scene that stands small behind something, such as the forest on the cards of Hunting: 1024 wide is enough for a card on a 4K screen, and
        // it needs the smaller copies of itself, or it shimmers. Unity cannot compress that size with them, so the sky stays as clean as it was painted.
        // (The .meta file says the same as this rule, so a project that gets the picture before the rule has it right as well: no higher version is needed.)
        public const string SceneSmoothMarker = "smooth scene";
        // A painting that is always drawn about as large as it is (a treasure map, the picture of a story). Without smaller copies of itself Unity can
        // compress it whatever its sides are: 0.4 MB instead of 2.1.
        public const string FlatSmoothMarker = "smooth flat";
        // For a picture that is only ever drawn small: the longest side it is brought in with stands behind the word, as in "smooth 256".
        // (The .meta files of both say the same as the rule, see above.)
        private const string SizedSmoothMarker = "smooth ";
        internal const int ItemPictureSize = 128, BigItemPictureSize = 256, SmallScenePictureSize = 1024;
        private const string ItemPicture = ArtFolder + "Icons/item_";
        private bool IsSmoothPicture => assetImporter != null
            && (assetImporter.userData is SmoothMarker or BigSmoothMarker or SceneSmoothMarker or FlatSmoothMarker || SizeIn(assetImporter.userData) > 0);

        public static int SizeIn(string word) =>
            word != null && word.StartsWith(SizedSmoothMarker) && int.TryParse(word.Substring(SizedSmoothMarker.Length), out int size) ? size : 0;

        private void OnPreprocessSmooth(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            // High quality block compression for all of them: at three times the size no difference can be seen, for a
            // quarter of the memory. It needs sides that are multiples of 4.
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            // A painting that fills the screen is never drawn much smaller, and Unity cannot compress one with mipmaps whose
            // sides are not powers of two: without them it takes far less memory.
            importer.mipmapEnabled = Mathf.Max(width, height) <= 1024;
            importer.maxTextureSize = Mathf.Max(width, height) switch { > 1024 => 2048, > 256 => 1024, _ => 256 };
            if (assetPath.StartsWith(ItemPicture) && importer.userData != BigSmoothMarker) importer.maxTextureSize = ItemPictureSize;
            bool isSmallScene = importer.userData == SceneSmoothMarker;
            if (isSmallScene) { importer.mipmapEnabled = true; importer.maxTextureSize = SmallScenePictureSize; }
            if (SizeIn(importer.userData) is > 0 and var size) { importer.mipmapEnabled = true; importer.maxTextureSize = size; }
            bool isFlat = importer.userData == FlatSmoothMarker;
            if (isFlat) importer.mipmapEnabled = false;
            // Half a step towards the bigger mipmap: a picture is then always made a little smaller, never drawn bigger from one that is
            // too small. Thin things (swords, spears, wands) stay sharp in the small places.
            importer.mipMapBias = isFlat ? 0f : -0.5f;
            importer.textureCompression = !isSmallScene && width % 4 == 0 && height % 4 == 0
                ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        }

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (IsSmoothPicture) { OnPreprocessSmooth(importer); return; }
            if (assetPath.StartsWith(LogoFireFolder) || assetPath == MerchantPortrait)
            {
                if (IsLargePainting(importer)) importer.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.StartsWith(FrontierFolder))
            {
                // The painted scenes, animals and fighter poses are far larger than the icons.
                // Uncompressed they add ~90 MB to the build (Resources always ships), so compress
                // them at high quality. Sides must be multiples of 4 for that to take effect.
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                // Icons are capped at 32 px and stay uncompressed so every texel stays exact.
                bool large = Mathf.Min(width, importer.maxTextureSize) > 64;
                importer.textureCompression = large
                    ? TextureImporterCompression.CompressedHQ
                    : TextureImporterCompression.Uncompressed;
                if (large && (width % 4 != 0 || height % 4 != 0))
                    Debug.LogWarning($"{assetPath} is {width}x{height}: sides that are not multiples of 4 stay uncompressed.");
                return;
            }
            bool isPage = assetPath.StartsWith(SkillPageFolder) || assetPath.StartsWith(OtherPageFolder);
            if (!isPage && !assetPath.StartsWith(ArtFolder) && !assetPath.StartsWith(SlotFolder)) return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = isPage || (IsLargePainting(importer) && !assetPath.StartsWith(CampFolder))
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            // Only the camp figures are read on the CPU (FireLighting builds their light and shadow
            // overlays). Anything else readable would keep a second copy in memory.
            importer.isReadable = assetPath.StartsWith(CampFolder + "camp_figure");
        }
    }
}
