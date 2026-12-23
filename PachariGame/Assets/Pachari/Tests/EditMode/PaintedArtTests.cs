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
        public void FormerTempItemIconsArePaintedAndSmooth()
        {
            var items = new System.Collections.Generic.Dictionary<string, ItemDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Pachari/Data" }))
            {
                var found = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (found != null) items[found.Id] = found;
            }
            foreach (var id in FormerTemp)
            {
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Pachari/Art/Icons/item_{id}.png");
                Assert.IsNotNull(icon, id);
                Assert.GreaterOrEqual(icon.width, 128, id);
                Assert.AreEqual(FilterMode.Bilinear, icon.filterMode, id);
                Assert.Greater(icon.mipmapCount, 1, id + " needs mipmaps so it does not shimmer when small");
                Assert.IsTrue(items.TryGetValue(id, out var item), id + " item");
                Assert.AreEqual(icon, item.Icon, id + " uses the painted picture");
            }
        }

        [Test]
        public void RaidBossesAndTrophiesArePainted()
        {
            foreach (var boss in new[] { "mirejaw", "tidemother", "galeshriek", "cinderhorn", "nightmaw", "duskwyrm", "weekend_giant" })
            {
                var picture = Resources.Load<Texture2D>($"Pachari/Raids/{boss}");
                var trophy = Resources.Load<Texture2D>($"Pachari/Raids/trophy_{boss}");
                Assert.AreEqual(1024, picture.width, boss);
                Assert.AreEqual(512, trophy.width, boss + " trophy");
                Assert.AreEqual(FilterMode.Bilinear, picture.filterMode, boss);
            }
            Assert.AreEqual(1024, Resources.Load<Texture2D>("Pachari/Frontier/hollow_sovereign").width);
        }

        /// <summary>They were pixel pictures of about 260 pixels, and blurred or jagged when they were drawn large.</summary>
        [TestCase("hobgoblin_chief")]
        [TestCase("direwolf")]
        public void AFigureThatWasPaintedAgainIsLargeAndSmooth(string name)
        {
            var picture = Resources.Load<Texture2D>("Pachari/Frontier/" + name);
            Assert.AreEqual((1024, 1024, FilterMode.Bilinear), (picture.width, picture.height, picture.filterMode));
            Assert.Greater(picture.mipmapCount, 1, "or it shimmers on a card");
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
