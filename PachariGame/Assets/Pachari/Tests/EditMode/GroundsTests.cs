using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Every area and every dungeon has a ground of its own kind, and nobody hangs in the air above it.</summary>
    public sealed class GroundsTests
    {
        // A boss the story has not come to yet shows a dark picture without a file. Who played last in another test must not decide about that.
        [SetUp] public void NobodyPlays() => Pachari.Game.StoryNames.For(null);

        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void EveryAreaAndEveryDungeonHasAGround()
        {
            foreach (string place in Database.CombatAreas.Select(a => a.Id).Concat(Database.Dungeons.Where(d => d != null).Select(d => d.Id)))
            {
                string ground = Grounds.Of(place);
                Assert.IsNotNull(ground, place);
                Assert.IsNotNull(Resources.Load<Texture2D>(Grounds.Folder + ground), ground);
                Assert.IsNotNull(Resources.Load<Texture2D>(Grounds.Folder + ground + "_short"), ground);
            }
        }

        [Test]
        public void NoEnemyHangsInTheAirOrSinksIntoTheGround()
        {
            var enemies = Database.CombatAreas.SelectMany(a => a.Enemies).Concat(Database.Dungeons.Where(d => d != null).SelectMany(d => d.Waves).Select(w => w?.Enemy))
                .Where(e => e != null).GroupBy(e => e.Id).Select(g => g.First()).ToList();
            var wrong = new List<string>();
            foreach (var enemy in enemies)
            {
                float edge = EmptyBelow(enemy.Icon);
                if (Mathf.Abs(Grounds.BelowTheFeet(enemy.Id) - edge) > .012f) wrong.Add($"{enemy.Id}: {edge:0.000} of its picture is empty below the feet, and Grounds says {Grounds.BelowTheFeet(enemy.Id):0.000}");
            }
            CollectionAssert.IsEmpty(wrong);
            Assert.Greater(enemies.Count, 70);
        }

        [Test]
        public void ItsFeetAreAtTheLowerEdgeInAWideAndInAHighPlace()
        {
            float edge = Grounds.BelowTheFeet("boglurker");
            Assert.AreEqual(100f * edge, Grounds.Down(new Vector2(300f, 100f), "boglurker"), .01f);
            Assert.AreEqual(100f + 100f * edge, Grounds.Down(new Vector2(100f, 300f), "boglurker"), .01f);
            Assert.Less(Grounds.Down(new Vector2(100f, 100f), "rift_eye"), 0f, "it flies");
        }

        // As a share of the height: the rows at the bottom where hardly anything is painted.
        private static float EmptyBelow(Texture2D picture)
        {
            var file = new Texture2D(2, 2);
            file.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)));
            var pixels = file.GetPixels32();
            int row = 0;
            while (row < file.height && Enumerable.Range(0, file.width).Count(x => pixels[row * file.width + x].a > 90) <= file.width * .03f) row++;
            float share = row / (float)file.height;
            Object.DestroyImmediate(file);
            return share;
        }
    }
}
