using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The pictures that used to be TEMP placeholders are painted ones now, and stay sharp (smooth, mipmapped, big enough).</summary>
    public class PaintedArtTests
    {
        // Item icons that were TEMP before the painted batch.
        private static readonly string[] FormerTemp =
        {
            "birch_staff", "cinderhorn_bow", "cinderhorn_greatsword", "cinderhorn_shard", "cinderhorn_shield",
            "cinderhorn_staff", "common_fillet", "coral_fillet_stew", "dawnfruit", "dawnfruit_seed",
            "duskberry", "duskberry_seed", "emberroot", "emberroot_seed", "fine_fillet", "frostmelon",
            "frostmelon_seed", "herbed_fillet_parcel", "hunters_fillet_skewers", "mirejaw_bow",
            "mirejaw_cleaver", "mirejaw_shard", "mirejaw_shield", "mirejaw_staff", "nightmaw_blade",
            "nightmaw_bow", "nightmaw_charm", "nightmaw_shard", "nightmaw_staff", "prized_fillet",
            "royal_fillet_banquet", "sealkeepers_lantern", "silverbeet", "silverbeet_seed",
            "smoked_fillet_platter", "tidemother_bow", "tidemother_charm", "tidemother_sabre",
            "tidemother_shard", "tidemother_staff", "worldweave_cloth", "worldweave_cloth_hood",
            "worldweave_cloth_leggings", "worldweave_cloth_robe", "worldweave_cloth_shoes",
            // The gear of the two later raid bosses: painted from the start, held to the same.
            "galeshriek_shard", "galeshriek_spear", "galeshriek_bow", "galeshriek_staff", "galeshriek_shield",
            "duskwyrm_shard", "duskwyrm_greatsword", "duskwyrm_bow", "duskwyrm_staff", "duskwyrm_shield",
            // Painted again for the story of the twelve acts.
            "apprentice_spell_book", "cloak_of_the_night_king", "voidbound_grimoire", "fishermans_chowder", "silver_locket", "old_coin",
            "book_of_thorns", "soldier_tag_necklace", "traveler_wool_cloak", "starfall_banquet", "eclipse_fang",
        };

        [Test]
        public void RaidBossesAndTrophiesArePainted()
        {
            foreach (var boss in new[] { "mirejaw", "tidemother", "galeshriek", "cinderhorn", "nightmaw", "duskwyrm", "weekend_giant" })
            {
                var picture = Resources.Load<Texture2D>($"Pachari/Raids/{boss}");
                var trophy = Resources.Load<Texture2D>($"Pachari/Raids/trophy_{boss}");
                Assert.AreEqual(1024, picture.width, boss);
                Assert.AreEqual(256, trophy.width, boss + " trophy: 120 points beside the camp fire are its largest place");
                Assert.AreEqual(FilterMode.Bilinear, picture.filterMode, boss);
            }
            Assert.AreEqual(1024, Resources.Load<Texture2D>("Pachari/Frontier/veyra_queen").width);
        }

        /// <summary>
        /// What is gathered is painted large enough for a 4K screen; the small file of the same thing stays for the phone. A large one fills as much of its
        /// square as the small one, so nothing on the page gets smaller by it.
        /// </summary>
        [TestCase("herbalism", 21)]
        [TestCase("fishing", 25)]
        [TestCase("mining", 18)]
        [TestCase("woodcutting", 10)]
        public void TheLargePicturesOfWhatIsGatheredAreSharpAndEachHasItsSmallOne(string skill, int atLeast)
        {
            var large = Resources.LoadAll<Texture2D>("Pachari/Gathering").Where(p => p.name.StartsWith(skill + "_")).ToList();
            Assert.GreaterOrEqual(large.Count, atLeast);
            foreach (var picture in large)
            {
                var small = Resources.Load<Texture2D>("Pachari/Frontier/" + picture.name);
                Assert.IsNotNull(small, picture.name);
                Assert.AreEqual((512, 512, FilterMode.Bilinear), (picture.width, picture.height, picture.filterMode), picture.name);
                Assert.Greater(picture.mipmapCount, 1, picture.name + " would shimmer in a small window");
                Rect now = Painted(picture), before = Painted(small);
                // The gems lie in geodes of one size, also the Emerald, whose heap was flatter.
                Assert.Less(Mathf.Max(now.width / before.width, now.height / before.height), picture.name.EndsWith("_vein") ? 1.09f : 1.03f, picture.name);
                Assert.Greater(Mathf.Max(now.width / before.width, now.height / before.height), .95f, picture.name);
            }
        }

        // The part of the file that is painted, as a share of its sides.
        private static Rect Painted(Texture2D picture)
        {
            var file = new Texture2D(2, 2);
            file.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)));
            var pixels = file.GetPixels32();
            int w = file.width, h = file.height, left = w, right = -1, low = h, high = -1;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 16) { int x = i % w, y = i / w; left = Mathf.Min(left, x); right = Mathf.Max(right, x); low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
            Object.DestroyImmediate(file);
            return Rect.MinMaxRect(left / (float)w, low / (float)h, (right + 1f) / w, (high + 1f) / h);
        }

        /// <summary>They were pixel pictures of about 260 pixels, and blurred or jagged when they were drawn large.</summary>
        [TestCase("hobgoblin_chief")]
        [TestCase("direwolf")]
        [TestCase("goblin_scout")]
        [TestCase("veil_crow")]
        public void AFigureThatWasPaintedAgainIsLargeAndSmooth(string name)
        {
            var picture = Resources.Load<Texture2D>("Pachari/Frontier/" + name);
            Assert.AreEqual((1024, 1024, FilterMode.Bilinear), (picture.width, picture.height, picture.filterMode));
            Assert.Greater(picture.mipmapCount, 1, "or it shimmers on a card");
        }

        /// <summary>Thin bright lines stood beside the Knight, the Ranger, the Mage and many monsters: compression had made empty parts of their pictures not quite empty.</summary>
        [TestCase("melee")]
        [TestCase("ranged")]
        [TestCase("magic")]
        [TestCase("defence")]
        [TestCase("plain")]
        [TestCase("direwolf linen_guardian jackal_lancer hobgoblin_chief")]
        [TestCase("sun_queen veyra_monster snow_shade winter_king sheep")]
        public void NothingIsPaintedBesideAFigure(string figures)
        {
            const int side = 4; // the blocks of the compression
            // One word is a fighter with four poses.
            var names = figures.Contains(' ') ? figures.Split(' ') : Enumerable.Range(0, 4).Select(pose => $"{figures}_{pose}").ToArray();
            foreach (string name in names)
            {
                var picture = Resources.Load<Texture2D>("Pachari/Frontier/" + name);
                var file = new Texture2D(2, 2);
                file.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)));
                Assert.AreEqual((file.width, file.height), (picture.width, picture.height), name);
                Color32[] painted = file.GetPixels32(), shown = Pachari.Camp.FireLighting.ReadPixels(picture);
                int width = file.width, height = file.height;
                Object.DestroyImmediate(file);
                var wrong = new System.Collections.Generic.List<string>();
                for (int low = 0; low + side <= height; low += side)
                for (int left = 0; left + side <= width; left += side)
                {
                    int most = 0, inFile = 0;
                    for (int y = low; y < low + side; y++)
                    for (int x = left; x < left + side; x++)
                    {
                        inFile = Mathf.Max(inFile, painted[y * width + x].a);
                        most = Mathf.Max(most, shown[y * width + x].a);
                    }
                    if (inFile == 0 && most > 0) wrong.Add($"{left}, {height - low - side}: {most}");
                }
                // A sharp picture has no bright traces beside its edges either. Light is added up as the game does it.
                for (int i = 0; i < shown.Length && picture.filterMode == FilterMode.Point; i++)
                    if (painted[i].a == 0 && Mathf.GammaToLinearSpace(((Color)shown[i]).maxColorComponent) * shown[i].a / 255f > .005f)
                        wrong.Add($"{i % width}, {height - 1 - i / width}: {shown[i]}");
                Assert.IsEmpty(wrong, name + ": blocks that are empty in the file (from the left, from the top: how solid of 255)");
            }
        }

        [Test]
        public void EmptyPixelsOfABlockGetOneColour()
        {
            // Eight pixels wide and five high: two whole blocks and the start of two more.
            const int width = 8, height = 5;
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32((byte)(i / width * 10), 20, 30, 0);
            pixels[4].a = 9; // the second block is not empty
            pixels[13] = new Color32(40, 80, 120, 27);
            var before = (Color32[])pixels.Clone();
            Assert.IsTrue(Pachari.Editor.PixelArtImporter.EvenOutEmptyBlocks(pixels, width, height, false));
            for (int i = 0; i < pixels.Length; i++)
            {
                bool isFirstBlock = i % width < 4 && i / width < 4;
                Assert.AreEqual(isFirstBlock ? new Color32(15, 20, 30, 0) : before[i], pixels[i], $"{i % width}, {i / width}");
            }
            Assert.IsFalse(Pachari.Editor.PixelArtImporter.EvenOutEmptyBlocks(pixels, width, height, false), "nothing is left to do");
            // In a sharp picture the empty pixels of the second block take the colour of the two that are painted: 9 parts of the one, 27 of the other.
            Assert.IsTrue(Pachari.Editor.PixelArtImporter.EvenOutEmptyBlocks(pixels, width, height, true));
            for (int i = 0; i < pixels.Length; i++)
            {
                bool isEmptyOfSecond = i % width >= 4 && i / width < 4 && before[i].a == 0, isFirstBlock = i % width < 4 && i / width < 4;
                Assert.AreEqual(isEmptyOfSecond ? new Color32(30, 65, 97, 0) : isFirstBlock ? new Color32(15, 20, 30, 0) : before[i], pixels[i], $"sharp: {i % width}, {i / width}");
            }
        }

        /// <summary>The monsters, animals and places of the pixel time that were painted again: every one of them is large enough for a 4K screen.</summary>
        [Test]
        public void WhatWasPaintedAgainIsSharpAtEverySize()
        {
            int found = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Pachari/Resources/Pachari/Frontier" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid), word = AssetImporter.GetAtPath(path)?.userData;
                if (word != "smooth" && word != "smooth scene") continue;
                var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                found++;
                Assert.AreEqual(FilterMode.Bilinear, picture.filterMode, path);
                Assert.Greater(picture.mipmapCount, 1, path + " would shimmer on a card");
                Assert.GreaterOrEqual(picture.width, 512, path);
                if (word == "smooth scene") Assert.GreaterOrEqual(picture.width, picture.height * 2 >= picture.width ? 800 : 1024, path);
            }
            Assert.GreaterOrEqual(found, 120);
        }

        [Test]
        public void TheForestBehindTheCardsIsSharpDoesNotShimmerAndIsNotCompressed()
        {
            var picture = Resources.Load<Texture2D>("Pachari/Frontier/forest");
            Assert.AreEqual((1024, FilterMode.Bilinear), (picture.width, picture.filterMode));
            Assert.Greater(picture.height, 144 * 2.4f, "a card of Hunting on a 4K screen with 120 %");
            Assert.Greater(picture.mipmapCount, 1);
            Assert.IsFalse(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(picture.graphicsFormat), "no blocks in the evening sky");
        }

        /// <summary>A picture that should be compressed and is not takes four to six times the memory, and nobody sees why: sides that are no multiples of 4,
        /// or smaller copies of itself with sides that are no powers of two ("smooth flat" in PixelArtImporter helps there).</summary>
        [Test]
        public void EveryLargePictureThatShouldBeCompressedIs()
        {
            // Four backgrounds with 941 rows, which stay as they were painted, and small things that need their smaller copies.
            var known = new[] { "title_clearing", "contracts", "vault", "weaving", "trophy_stump", "notice_board_shadow", "camp_large_fire_front", "camp_large_fire_front_lit",
                "garrick_thorn", "TravelingMerchant" };
            var fat = new System.Collections.Generic.List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Pachari" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer || importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (picture == null || UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(picture.graphicsFormat)) continue;
                if (System.Array.IndexOf(known, picture.name) < 0) fat.Add($"{path} ({picture.width} x {picture.height})");
            }
            Assert.IsEmpty(fat);
        }

        [Test]
        public void MapsAndStoriesAreCompressedAndWhatIsDrawnSmallIsSmall()
        {
            Texture2D Of(string file) => Resources.Load<Texture2D>("Pachari/" + file);
            Assert.AreEqual((768, 512, 1), (Of("Maps/goblin_forest").width, Of("Maps/goblin_forest").height, Of("Maps/goblin_forest").mipmapCount));
            Assert.AreEqual((1024, 576, 1), (Of("Stories/old_road").width, Of("Stories/old_road").height, Of("Stories/old_road").mipmapCount));
            Assert.AreEqual(256, Of("Events/bees").width);
            foreach (string place in Pachari.UI.PlacePictures.Cuts.Keys)
            {
                Assert.AreEqual(256, Of("Places/" + place)?.width, place);
                Assert.Greater(Of("Places/" + place).mipmapCount, 1, place);
            }
            Assert.AreEqual((256, 0, 0, 0), (Pachari.Editor.PixelArtImporter.SizeIn("smooth 256"), Pachari.Editor.PixelArtImporter.SizeIn("smooth"),
                Pachari.Editor.PixelArtImporter.SizeIn("smooth big"), Pachari.Editor.PixelArtImporter.SizeIn("town")));
        }

        /// <summary>Two large paintings that are only drawn small: without smaller copies of themselves they looked rough there.</summary>
        [TestCase("Contracts/garrick_thorn", 256, 96)]
        [TestCase("TravelingMerchant", 512, 136)]
        public void GarrickAndThePeddlerAreSmoothWhenTheyAreDrawnSmall(string file, int height, int shown)
        {
            var picture = Resources.Load<Texture2D>("Pachari/" + file);
            Assert.AreEqual((height, FilterMode.Bilinear), (picture.height, picture.filterMode));
            Assert.Greater(picture.mipmapCount, 1);
            Assert.Greater(picture.height, shown * 2.4f, "sharp on a 4K screen with 120 %");
        }

        [Test]
        public void JournalIconIsPaintedAndTheTempOneIsGone()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Icons/nav_journal.png");
            Assert.IsNotNull(icon);
            Assert.AreEqual(256, icon.width);
            Assert.AreEqual(FilterMode.Bilinear, icon.filterMode);
            Assert.AreEqual("smooth", AssetImporter.GetAtPath("Assets/Pachari/Art/Icons/nav_journal.png").userData);
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Icons/nav_journal_temp.png"));
        }

        [Test]
        public void TheFacesOfTheStoryArePainted()
        {
            foreach (StoryPerson person in System.Enum.GetValues(typeof(StoryPerson)))
            {
                var picture = Pachari.UI.MainScreenController.StoryPortrait(person);
                Assert.IsNotNull(picture, person.ToString());
                Assert.AreEqual(512, picture.width, person.ToString());
                Assert.AreEqual(FilterMode.Bilinear, picture.filterMode, person.ToString());
                Assert.Greater(picture.mipmapCount, 1, person + " needs mipmaps so it does not shimmer when small");
            }
        }

        [Test]
        public void EveryCompanionHasAPaintedPicture()
        {
            foreach (var pet in CompanionCatalog.All)
            {
                var picture = Pachari.UI.CompanionArt.Icon(pet);
                Assert.IsNotNull(picture, pet.Id);
                Assert.AreEqual(512, picture.width, pet.Id);
            }
        }
    }
}
