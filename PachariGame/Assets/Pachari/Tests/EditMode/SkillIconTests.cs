using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Pachari.Tests
{
    public class SkillIconTests
    {
        [Test]
        public void EverySkillHasAPaintedIcon()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase missing: run Pachari/Create Default Skills");
            Assert.IsNotEmpty(database.Skills);
            foreach (var skill in database.Skills)
            {
                Assert.IsNotNull(skill.Icon, $"{skill.DisplayName} has no icon: Art/Icons/skill_{skill.Id}.png, then Pachari/Create Default Skills");
                IsPaintedAndSharp(skill.Icon, skill.DisplayName);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(skill.Icon));
                Assert.AreEqual(TextureImporterMipFilter.KaiserFilter, importer.mipmapFilter, skill.DisplayName + " is drawn very small in the list, so its small copies are made with the sharper filter");
            }
        }

        [Test] public void TheButtonsOfTheTopBarHavePaintedIcons() => Cases.Run(this);
        [Case("nav_camp.png")]
        [Case("nav_town.png")]
        [Case("nav_bank.png")]
        [Case("nav_quests.png")]
        [Case("nav_journal.png")]
        [Case("nav_shop.png")]
        [Case("nav_gold.png")]
        private void TheButtonsOfTheTopBarHavePaintedIcons(string file)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Icons/" + file);
            Assert.IsNotNull(icon, file + " is missing");
            IsPaintedAndSharp(icon, file);
        }

        // Drawn at 28 to 80 pixels, with every size of the interface: so they are large, and carry the smaller copies of themselves.
        private static void IsPaintedAndSharp(Texture2D icon, string name)
        {
            Assert.AreEqual((256, 256, FilterMode.Bilinear), (icon.width, icon.height, icon.filterMode), name);
            Assert.Greater(icon.mipmapCount, 1, name + " would shimmer when small");
            Assert.Less(icon.mipMapBias, 0f, name + " would be drawn from a picture that is too small");
            Assert.AreEqual("smooth", AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(icon)).userData, name + ": the word in its .meta file (userData)");
        }

        [Test]
        public void EveryItemHasAPaintedPicture()
        {
            foreach (var item in Items())
            {
                Assert.IsNotNull(item.Icon, $"{item.DisplayName} has no picture");
                string word = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(item.Icon)).userData;
                bool big = IsShownBig(item);
                Assert.AreEqual(big ? "smooth big" : "smooth", word, $"{item.DisplayName}: the word in the .meta file of its picture (userData)");
                int size = big ? 256 : 128;
                Assert.AreEqual(size, item.Icon.width, item.DisplayName);
                Assert.AreEqual(size, item.Icon.height, item.DisplayName);
                Assert.AreEqual(FilterMode.Bilinear, item.Icon.filterMode, item.DisplayName);
                Assert.Greater(item.Icon.mipmapCount, 1, item.DisplayName);
                Assert.Less(item.Icon.mipMapBias, 0f, $"{item.DisplayName} would be drawn from a picture that is too small");
            }
        }

        // Rare and legendary pieces fill a window when they are found, and chests when they are opened, so those keep the whole picture.
        private static bool IsShownBig(ItemDefinition item) => item.GearRarity is GearRarity.Rare or GearRarity.Legendary ||
            (item.IsChest || Database.DungeonForChest(item.Id) != null) && Pachari.Game.GearFinds.WorkFindOf(item.Id) == null;

        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        // They are all in memory the whole time. At 256 pixels each they took 100 MB.
        [Test]
        public void TheItemPicturesTakeLittleMemory()
        {
            double bytes = 0;
            foreach (var picture in Items().Select(i => i.Icon).Distinct())
                for (int step = 0; step < picture.mipmapCount; step++)
                    bytes += GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, picture.width >> step), Mathf.Max(1, picture.height >> step), picture.graphicsFormat);
            Assert.Less(bytes / (1024 * 1024), 45, "MB for the pictures of all items");
        }

        private static List<ItemDefinition> Items()
        {
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Pachari/Data" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
            // The new work gear waits for its pictures behind a switch that is off. NewWorkGearTests keeps it off until all are there.
            if (!NewWorkGear.IsOn) items.RemoveAll(i => i.Icon == null && Database.LaterItems.Contains(i));
            // The goods of the new trees wait for their pictures behind a switch that is off. NewTreesTests keeps it off until all are there.
            if (!NewTrees.IsOn)
            {
                var waiting = Database.Skills.SelectMany(s => s.LaterActions).Select(a => a.Item).ToHashSet();
                items.RemoveAll(i => i.Icon == null && waiting.Contains(i));
            }
            // So does the jewelry of the small gems, see NewJewelryTests.
            if (!NewJewelry.IsOn)
            {
                var waiting = Database.Skills.SelectMany(s => s.LaterJewelry).Select(a => a.Item).ToHashSet();
                items.RemoveAll(i => i.Icon == null && waiting.Contains(i));
            }
            // And the maces, see NewMacesTests.
            if (!NewMaces.IsOn)
            {
                var waiting = Database.Skills.SelectMany(s => s.LaterMaces).Select(a => a.Item).ToHashSet();
                items.RemoveAll(i => i.Icon == null && waiting.Contains(i));
            }
            // And the goods of the new animals, see NewAnimalsTests.
            if (!NewAnimals.IsOn)
            {
                var waiting = Database.Skills.SelectMany(s => s.LaterAnimals).SelectMany(a => a.Byproducts.Select(b => b.item).Append(a.Item)).ToHashSet();
                items.RemoveAll(i => i.Icon == null && waiting.Contains(i));
            }
            Assert.IsNotEmpty(items);
            return items;
        }

    }
}
