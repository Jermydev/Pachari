using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Town;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The houses stand at the ends of their paths and leave the roads free, at every level. When one fails after new pictures, see TownPlan.</summary>
    public class TownPlaceTests
    {
        private TownLayout layout;

        [SetUp]
        public void SetUp() => layout = TownLayout.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(TownPictures.LayoutPath).text);

        private IEnumerable<(TownLayout.Building house, TownLayout.Level level)> All => layout.buildings.SelectMany(b => b.levels.Select(l => (b, l)));

        private IEnumerable<Vector2Int> Cells(TownLayout.Level level)
        {
            var mask = level.DecodeMask(layout.Cell);
            int wide = level.Width / layout.Cell;
            for (int i = 0; i < mask.Length; i++)
                if (mask[i]) yield return new Vector2Int(level.X + i % wide * layout.Cell + layout.Cell / 2, level.Y + i / wide * layout.Cell + layout.Cell / 2);
        }

        [Test]
        public void NoHouseCoversARoadAnotherDoorOrTheFire()
        {
            var bad = new List<string>();
            foreach (var (house, level) in All)
            {
                var on = new HashSet<string>();
                foreach (var spot in Cells(level))
                {
                    if (TownPlan.IsRoad(spot.x, spot.y)) on.Add($"the road at {spot}");
                    if (TownPlan.Fire.Contains(spot)) on.Add("the fire");
                    foreach (var lot in TownPlan.Lots) if (lot.Id != house.id && TownPlan.DoorOf(lot).Contains(spot)) on.Add("the door of " + lot.Id);
                    if (on.Count > 0) break;
                }
                if (on.Count > 0) bad.Add($"{house.id} {level.level} covers {string.Join(", ", on)}");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void ThePlanKnowsTheRoads()
        {
            foreach (var (x, y, what) in new[] { (1230, 1300, "the way in from below"), (1230, 700, "the square"), (600, 595, "past the library"), (1600, 600, "past the inn"), (35, 850, "past the watchtower"), (2460, 850, "past the blacksmith"),
                (560, 1160, "past the apothecary"), (1930, 1160, "past the bakery"), (130, 250, "the upper left"), (2250, 230, "the upper right"), (920, 900, "to the market"), (1580, 940, "to the tavern") })
                Assert.IsTrue(TownPlan.IsRoad(x, y), what);
            foreach (var lot in TownPlan.Lots) Assert.IsFalse(TownPlan.IsRoad(lot.PathEnd.x, lot.PathEnd.y - 10), "a road runs through the lot of " + lot.Id);
        }

        [Test]
        public void EveryHouseStandsAtTheEndOfItsPath()
        {
            foreach (var (house, level) in All)
            {
                var lot = TownPlan.Find(house.id);
                var body = level.Body(layout.Cell);
                CollectionAssert.AreEqual(new[] { Mathf.RoundToInt(lot.PathEnd.x), Mathf.RoundToInt(lot.PathEnd.y) }, house.door, house.id);
                Assert.AreEqual(lot.PathEnd.y - TownPlan.Yards[level.level], body.yMax, 4f, $"{house.id} {level.level} stands on the ground before its path");
                Assert.IsTrue(body.xMin < lot.PathEnd.x && body.xMax > lot.PathEnd.x, $"{house.id} {level.level} is beside its path");
                Assert.AreEqual(lot.Middle, body.center.x, 27f, $"{house.id} {level.level} stands in the middle of its lot");
            }
        }

        [Test]
        public void WhatIsLowerOnTheScreenStandsInFront()
        {
            var order = layout.buildings.OrderBy(b => b.order).Select(b => b.door[1]).ToList();
            CollectionAssert.AreEqual(order.OrderBy(y => y), order);
        }

        [Test]
        public void EveryHouseGrowsAndTheTowerIsTheHighestInTheEnd()
        {
            foreach (var house in layout.buildings)
            {
                var high = Enumerable.Range(0, TownCatalog.MaxLevel + 1).Select(l => house.Get(l).Body(layout.Cell).height).ToList();
                Assert.Less(high[0], high[5] * .4f, house.id + " begins as rubble");
                Assert.Greater(high[1], high[0], house.id);
                Assert.Greater(high[3], high[1], house.id);
                Assert.Greater(high[5], high[3], house.id);
            }
            var grand = layout.buildings.ToDictionary(b => b.id, b => b.Get(TownCatalog.MaxLevel).Body(layout.Cell));
            Assert.AreEqual("watchtower", grand.OrderByDescending(p => p.Value.height).First().Key, "the highest");
            Assert.AreEqual("town_hall", grand.OrderByDescending(p => p.Value.width).First().Key, "the broadest");
        }

        [Test]
        public void EveryPictureIsThereSharpAndSmallInMemory()
        {
            long bytes = 0;
            Texture2D Look(string name, int width, int height)
            {
                var picture = AssetDatabase.LoadAssetAtPath<Texture2D>((name.StartsWith("town_ground_") ? TownPictures.GroundFolder : TownPictures.Folder) + name + ".png");
                Assert.IsNotNull(picture, name);
                Assert.GreaterOrEqual(picture.width, width, name);
                Assert.GreaterOrEqual(picture.height, height, name);
                Assert.AreEqual(0, picture.width % 4 + picture.height % 4, name + " can be compressed");
                Assert.AreEqual(FilterMode.Bilinear, picture.filterMode, name);
                bytes += UnityEngine.Experimental.Rendering.GraphicsFormatUtility.ComputeMipChainSize(picture.width, picture.height, picture.graphicsFormat, picture.mipmapCount);
                return picture;
            }
            foreach (string ground in TownPictures.Grounds) Assert.AreEqual((layout.Width, layout.Height), (Look("town_ground_" + ground, layout.Width, layout.Height).width, layout.Height));
            foreach (var (house, level) in All)
            {
                Look("Houses/" + TownLayout.SpriteName(house.id, level.level), level.Width, level.Height);
                Look("Houses/" + TownLayout.OutlineName(house.id, level.level), level.Width, level.Height);
            }
            Assert.Less(bytes / 1048576f, 26f, "MB for the whole town");
            TestContext.WriteLine($"{bytes / 1048576f:0.0} MB");
        }

        [Test]
        public void TheGroundFollowsWhatIsRebuilt()
        {
            Assert.AreEqual(0, TownArt.GroundFor(new TownState().TotalLevels), "a new game");
            for (int i = 0; i < TownArt.GroundFrom.Length; i++)
            {
                Assert.AreEqual(i, TownArt.GroundFor(TownArt.GroundFrom[i]));
                if (i > 0) Assert.AreEqual(i - 1, TownArt.GroundFor(TownArt.GroundFrom[i] - 1));
            }
            Assert.AreEqual(4, TownArt.GroundFor(new TownState().MaxTotalLevels));
            Assert.AreEqual(TownArt.GroundFrom.Length, TownArt.Lines.Length, "one line for each ground");
            StringAssert.StartsWith("Most of the old town is rubble", TownArt.LineFor(0));
            StringAssert.StartsWith("Nobody calls it the old town anymore. Click", TownArt.LineFor(new TownState().MaxTotalLevels));
        }
    }
}
