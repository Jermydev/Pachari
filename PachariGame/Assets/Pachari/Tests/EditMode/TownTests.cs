using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Town;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class TownTests
    {
        private const string LayoutPath = Pachari.Editor.TownPictures.LayoutPath;
        private static readonly DateTime T0 = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        private string directory;
        private SaveSystem saves;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pachari-tests-" + Guid.NewGuid().ToString("N"));
            saves = new SaveSystem(directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        // Catalog -------------------------------------------------------------------------------

        [Test]
        public void CatalogHasTenUniqueBuildingsWithTheInnAtLevelOne()
        {
            Assert.AreEqual(10, TownCatalog.Buildings.Count);
            CollectionAssert.AllItemsAreUnique(TownCatalog.Buildings.Select(b => b.Id));
            Assert.AreEqual(1, TownCatalog.Find("inn").StartLevel);
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "inn"))
                Assert.AreEqual(0, building.StartLevel, building.Id);
            foreach (var building in TownCatalog.Buildings)
            {
                Assert.IsFalse(string.IsNullOrEmpty(building.Name), building.Id);
                Assert.IsFalse(string.IsNullOrEmpty(building.Description), building.Id);
            }
            Assert.AreEqual(TownCatalog.MaxLevel + 1, TownCatalog.LevelNames.Count);
            Assert.AreEqual("Destroyed", TownCatalog.LevelName(0));
            Assert.AreEqual("Grand", TownCatalog.LevelName(5));
            Assert.IsNull(TownCatalog.Find("castle"));
        }

        // State ---------------------------------------------------------------------------------

        [Test]
        public void NewTownStartsWithTheInnAtOneAndTheRestDestroyed()
        {
            var town = new TownState();
            Assert.AreEqual(1, town.GetLevel("inn"));
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "inn"))
                Assert.AreEqual(0, town.GetLevel(building.Id), building.Id);
            Assert.AreEqual(1, town.TotalLevels);
            Assert.AreEqual(50, town.MaxTotalLevels);
        }

        [Test]
        public void SetLevelClampsAndReportsChanges()
        {
            var town = new TownState();
            var raised = new List<(string, int)>();
            town.LevelChanged += (id, level) => raised.Add((id, level));

            Assert.IsTrue(town.SetLevel("library", 3));
            Assert.AreEqual(3, town.GetLevel("library"));
            Assert.IsFalse(town.SetLevel("library", 3), "same level is no change");
            Assert.IsTrue(town.SetLevel("library", 99));
            Assert.AreEqual(TownCatalog.MaxLevel, town.GetLevel("library"));
            Assert.IsFalse(town.SetLevel("library", 6), "already at max");
            Assert.IsTrue(town.SetLevel("library", -4));
            Assert.AreEqual(0, town.GetLevel("library"));

            CollectionAssert.AreEqual(new[] { ("library", 3), ("library", 5), ("library", 0) }, raised);
        }

        [Test]
        public void UnknownIdsAreIgnored()
        {
            var town = new TownState();
            int raised = 0;
            town.LevelChanged += (_, _) => raised++;

            Assert.IsFalse(town.SetLevel("castle", 3));
            Assert.IsFalse(town.SetLevel(null, 3));
            Assert.IsFalse(town.ResetLevel("castle"));
            Assert.AreEqual(0, town.GetLevel("castle"));
            Assert.AreEqual(0, town.GetLevel(null));
            Assert.AreEqual(0, raised);

            town.Restore(new[] { new TownBuildingEntry { id = "castle", level = 4 }, new TownBuildingEntry { id = null, level = 2 } });
            Assert.AreEqual(1, town.TotalLevels);
            Assert.IsFalse(town.All.Any(entry => entry.id == "castle"));
        }

        [Test]
        public void ResetLevelAndResetAllReturnToStartLevels()
        {
            var town = new TownState();
            town.SetLevel("inn", 5);
            town.SetLevel("bakery", 4);
            town.SetLevel("chapel", 2);

            Assert.IsTrue(town.ResetLevel("inn"));
            Assert.AreEqual(1, town.GetLevel("inn"));
            Assert.IsFalse(town.ResetLevel("inn"), "already at its start level");
            Assert.AreEqual(4, town.GetLevel("bakery"));

            var raised = new List<string>();
            town.LevelChanged += (id, _) => raised.Add(id);
            town.ResetAll();
            Assert.AreEqual(0, town.GetLevel("bakery"));
            Assert.AreEqual(0, town.GetLevel("chapel"));
            Assert.AreEqual(1, town.GetLevel("inn"));
            Assert.AreEqual(1, town.TotalLevels);
            CollectionAssert.AreEquivalent(new[] { "bakery", "chapel" }, raised, "only changed buildings raise");
        }

        // Saving --------------------------------------------------------------------------------

        [Test]
        public void TownLevelsRoundTripThroughASave()
        {
            var session = GameSession.CreateNew(0, "T", T0);
            session.Town.SetLevel("inn", 4);
            session.Town.SetLevel("tavern", 2);
            session.Town.SetLevel("watchtower", 5);
            saves.Save(0, session.ToSaveData(T0));

            var loaded = GameSession.FromSave(0, saves.Load(0), null);
            foreach (var building in TownCatalog.Buildings)
                Assert.AreEqual(session.Town.GetLevel(building.Id), loaded.Town.GetLevel(building.Id), building.Id);
            Assert.AreEqual(11, loaded.Town.TotalLevels);
        }

        [Test]
        public void NewProfilesAndOldSavesGetTheDefaultTown()
        {
            var data = GameSession.CreateNew(0, "T", T0).ToSaveData(T0);
            data.town = null;
            var loaded = GameSession.FromSave(0, data, null);
            Assert.AreEqual(1, loaded.Town.GetLevel("inn"));
            Assert.AreEqual(1, loaded.Town.TotalLevels);

            // An older save file has no "town" field at all.
            saves.Save(1, GameSession.CreateNew(1, "Old", T0).ToSaveData(T0));
            string path = saves.PathFor(1);
            var json = File.ReadAllText(path);
            int start = json.IndexOf("\"town\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            int end = json.IndexOf(',', json.IndexOf(']', start)) + 1; // the list and the comma after it
            json = json.Remove(start, end - start);
            StringAssert.DoesNotContain("\"town\"", json);
            File.WriteAllText(path, json);
            var old = saves.Load(1);
            Assert.IsNotNull(old);
            var oldSession = GameSession.FromSave(1, old, null);
            Assert.AreEqual(1, oldSession.Town.GetLevel("inn"));
            Assert.AreEqual(0, oldSession.Town.GetLevel("market"));

            var session = GameSession.CreateNew(0, "T", T0);
            Assert.AreEqual(1, session.Town.GetLevel("inn"));
            Assert.AreEqual(0, session.Town.GetLevel("library"));
        }

        [Test]
        public void SavedLevelsAreClampedOnLoad()
        {
            var data = GameSession.CreateNew(0, "T", T0).ToSaveData(T0);
            data.town = new List<TownBuildingEntry>
            {
                new() { id = "library", level = 12 },
                new() { id = "bakery", level = -3 },
            };
            var loaded = GameSession.FromSave(0, data, null);
            Assert.AreEqual(TownCatalog.MaxLevel, loaded.Town.GetLevel("library"));
            Assert.AreEqual(0, loaded.Town.GetLevel("bakery"));
            Assert.AreEqual(1, loaded.Town.GetLevel("inn"), "missing from the save: keeps its start level");
        }

        // Layout --------------------------------------------------------------------------------

        [Test]
        public void MaskDecodesRunsRelativeToTheRect()
        {
            var level = new TownLayout.Level { level = 0, rect = new[] { 10, 20, 4, 3 }, mask = new[] { 0, 1, 2, 2, 0, 4, 9, 0, 1 } };
            var bits = level.DecodeMask();
            Assert.AreEqual(12, bits.Length);
            CollectionAssert.AreEqual(new[]
            {
                false, true, true, false,
                false, false, false, false,
                true, true, true, true,
            }, bits);
        }

        [Test]
        public void TheHuntersCardMovesAsideForABuilding()
        {
            var card = new Rect(200, 600, 370, 74);
            var tower = new Rect(60, 470, 120, 125);
            var shop = new Rect(270, 540, 125, 100);
            float Left(float width, params Rect[] buildings) => Pachari.UI.TownView.HunterLeft(card, width, buildings);
            Assert.AreEqual(14f, Left(1400, tower), "the tower stands above it");
            Assert.AreEqual(shop.xMax + 10f, Left(1400, tower, shop), "right of the building, wherever the card was before");
            Assert.AreEqual(14f, Left(700, tower, shop), "no room: the corner");
            var next = new Rect(500, 560, 100, 100);
            Assert.AreEqual(next.xMax + 10f, Left(1400, next, shop));
        }

        [Test]
        public void LayoutHasEveryBuildingAtEveryLevel()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (json == null) Assert.Ignore("town_layout.json missing: run Pachari/Take Town Pictures");
            var layout = TownLayout.Parse(json.text);
            if (!layout.HasLevels) Assert.Ignore("town_layout.json has no building levels yet: rebuild the town art");

            foreach (var building in TownCatalog.Buildings)
            {
                var entry = layout.Find(building.Id);
                Assert.IsNotNull(entry, $"{building.Id} missing from town_layout.json");
                Assert.AreEqual(building.StartLevel, entry.start, $"{building.Id} start level");
                CollectionAssert.AreEquivalent(Enumerable.Range(0, TownCatalog.MaxLevel + 1), entry.levels.Select(l => l.level), building.Id);
                foreach (var level in entry.levels)
                {
                    Assert.Greater(level.Width, 0, $"{building.Id} level {level.level} width");
                    Assert.Greater(level.Height, 0, $"{building.Id} level {level.level} height");
                    Assert.LessOrEqual(level.X + level.Width, layout.Width, $"{building.Id} level {level.level} inside the backdrop");
                    Assert.LessOrEqual(level.Y + level.Height, layout.Height, $"{building.Id} level {level.level} inside the backdrop");
                    Assert.IsTrue(level.DecodeMask(layout.Cell).Any(bit => bit), $"{building.Id} level {level.level} has a clickable mask");
                }
            }
        }
    }
}
