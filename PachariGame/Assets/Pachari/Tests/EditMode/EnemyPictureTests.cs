using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The large pictures of the enemies are only in memory while one is shown large; everything else shows the small ones.</summary>
    public class EnemyPictureTests : PageTests
    {
        private List<CombatEnemyDefinition> All => database.CombatAreas.SelectMany(a => a.Enemies)
            .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))).ToList();

        [Test]
        public void EveryEnemyHasASmallAndALargePictureOfTheSameName()
        {
            foreach (var enemy in All)
            {
                if (StoryNames.IsHidden(enemy.Id)) continue;
                Texture2D small = enemy.Icon, large = enemy.Picture;
                Assert.AreEqual((256, 256, FilterMode.Bilinear), (small.width, small.height, small.filterMode), enemy.Id);
                Assert.Greater(small.mipmapCount, 1, enemy.Id + " would shimmer in a list");
                StringAssert.StartsWith(SmallMonsterPictures.Folder + "/", AssetDatabase.GetAssetPath(small), enemy.Id);
                StringAssert.StartsWith(SmallMonsterPictures.LargeFolder + "/", AssetDatabase.GetAssetPath(large), enemy.Id);
                Assert.AreEqual(small.name, large.name, enemy.Id);
                Assert.GreaterOrEqual(large.width, 1024, enemy.Id);
            }
        }

        /// <summary>If this fails: Pachari/Make Small Monster Pictures.</summary>
        [Test]
        public void TheSmallPictureShowsWhatTheLargeOneShows()
        {
            var old = Directory.GetFiles(SmallMonsterPictures.Folder, "*.png").Select(Path.GetFileNameWithoutExtension).Where(name => SmallMonsterPictures.Difference(name) > 1).ToList();
            Assert.IsEmpty(old, "these large pictures are newer than the small ones");
        }

        /// <summary>What the database names is in memory from the start to the end, so it names no large picture.</summary>
        [Test]
        public void TheDatabaseHoldsNoPictureThatIsLoadedByName()
        {
            var held = AssetDatabase.GetDependencies("Assets/Pachari/Data/SkillDatabase.asset", true).Where(p => p.StartsWith("Assets/Pachari/Resources/") && p.EndsWith(".png")).ToList();
            Assert.IsEmpty(held);
        }

        [Test]
        public void WhatADungeonCanBringIsLoadedAheadWithTheSecondFormOfItsBoss()
        {
            var throne = database.Dungeons.Single(d => d.Id == "hollow_throne");
            var files = LargePictures.FilesOf(throne.Waves.Select(w => w.Enemy)).ToList();
            CollectionAssert.AreEquivalent(new[] { "star_sentinel", "veyra_queen", "veyra_monster" }.Select(n => LargePictures.Folder + n), files);
            foreach (string file in files) Assert.IsNotNull(LargePictures.Of(file), file);
            Assert.IsEmpty(LargePictures.FilesOf(new CombatEnemyDefinition[] { null }));
        }

        [Test]
        public void ABossNobodyKnowsYetHasNoLargePicture()
        {
            Play(5, false);
            var boss = All.First(e => StoryNames.IsHidden(e.Id));
            Assert.AreEqual("unknown", boss.Picture.name);
            Assert.LessOrEqual(boss.Picture.width, 256);
        }

        [Test]
        public void TheListShowsTheSmallOnesAndTheCardAndTheFightTheLargeOne()
        {
            var session = Play(20, true);
            Call("Select", database.Get("melee"));
            var area = database.CombatAreas[0];
            var panel = (CombatPanel)Get("combatPanel");
            panel.ShowArea(area.Id);
            foreach (var enemy in area.Enemies)
                Assert.AreEqual(enemy.Icon, root.Q("enemy-row-" + enemy.Id).Q<Image>(className: "enemy-row__picture").image, enemy.Id);
            var card = root.Q<Image>(className: "enemy-card__portrait").image;
            Assert.IsTrue(area.Enemies.Any(e => e.Picture == card), card.name);
            Assert.GreaterOrEqual(card.width, 1024);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"), session.Combat.LastMessage);
            panel.Refresh();
            panel.UpdateAnimation(0, .1f); // it draws with the next picture of the game
            Assert.AreEqual(area.Enemies[0].Picture, root.Q<Image>("combat-stage-enemy-portrait").image);
        }

        [Test]
        public void MemoryIsOnlyTidiedAfterMuchHasComeAndNotTwiceInARow()
        {
            var memory = new PictureMemory();
            Assert.IsFalse(memory.IsTime(0, 100), "the start is the measure");
            Assert.IsFalse(memory.IsTime(10, 100 + PictureMemory.Much - 1));
            Assert.IsTrue(memory.IsTime(20, 100 + PictureMemory.Much));
            Assert.IsFalse(memory.IsTime(20 + PictureMemory.RestSeconds - 1, 100 + 3 * PictureMemory.Much));
            Assert.IsTrue(memory.IsTime(20 + PictureMemory.RestSeconds, 100 + 3 * PictureMemory.Much));
        }
    }
}
