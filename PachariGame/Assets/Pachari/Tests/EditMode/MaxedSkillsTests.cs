using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Level 99 in a skill is noted once, with its date and hours, at the screen and while away, and kept in the save.</summary>
    public class MaxedSkillsTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static long Top => XpTable.XpForLevel(XpTable.MaxLevel);

        private static GameSession New() => GameSession.CreateNew(0, "Pace", DateTime.UtcNow, Database).WithoutPetLuck();

        [Test]
        public void ReachingTheTopIsNotedOnce()
        {
            var session = New();
            int told = 0;
            session.Maxed.Reached += _ => told++;
            session.Skills.AddXp("mining", Top - 10);
            Assert.IsNull(session.Maxed.Waiting);
            session.Skills.AddXp("mining", 20);
            Assert.AreEqual("mining", session.Maxed.Waiting.skill);
            Assert.Less((DateTime.UtcNow - session.Maxed.Waiting.Utc).TotalMinutes, 1);
            // Lost and won back (a fall costs XP): no second party.
            session.Skills.SetXp("mining", Top - 10);
            session.Skills.AddXp("mining", 20);
            session.Skills.AddXp("mining", 5000);
            Assert.AreEqual(1, told);
            Assert.AreEqual(1, session.Maxed.All.Count);
        }

        [Test]
        public void ThePartyWaitsInTheSaveAndIsHeldOnce()
        {
            var session = New();
            session.Skills.AddXp("cooking", Top);
            session.Skills.AddXp("magic", Top);
            session.Maxed.Waiting.celebrated = true;
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), Database);
            Assert.AreEqual("magic", again.Maxed.Waiting.skill);
            Assert.AreEqual(2, again.Maxed.All.Count);
            Assert.AreEqual(session.Maxed.Of("magic").utcTicks, again.Maxed.Of("magic").utcTicks);
            string first = JsonUtility.ToJson(new Box { list = again.ToSaveData(DateTime.UtcNow).maxedSkills }), second = JsonUtility.ToJson(new Box { list = GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), Database).ToSaveData(DateTime.UtcNow).maxedSkills });
            Assert.AreEqual(first, second);
        }

        [Serializable] private class Box { public List<MaxedSkill> list; }

        [Test]
        public void AnOlderSaveWithSkillsAtTheTopHoldsNoLateParties()
        {
            var session = New();
            session.Skills.AddXp("mining", Top);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.maxedSkills = null;
            var loaded = GameSession.FromSave(0, data, Database);
            Assert.AreEqual(XpTable.MaxLevel, loaded.Skills.GetLevel("mining"));
            Assert.IsEmpty(loaded.Maxed.All);
            loaded.Skills.AddXp("mining", 100);
            Assert.IsNull(loaded.Maxed.Waiting);
        }

        [Test]
        public void WhileAwayTheDateAndHoursAreThoseOfTheMoment()
        {
            var session = New();
            var action = Database.Get("mining").Actions.Where(a => a.RequiredLevel <= 90 && a.Ingredients.Count == 0).OrderBy(a => a.RequiredLevel).First();
            session.Skills.SetXp("mining", Top - 1);
            Assert.IsTrue(session.Runner.TryStart(action), action.Id);
            var left = DateTime.UtcNow.AddHours(-10);
            var report = session.ApplyOfflineProgress(left, DateTime.UtcNow);
            CollectionAssert.Contains(report.MaxedSkills, "mining");
            var made = session.Maxed.Of("mining");
            Assert.Less((made.Utc - left).TotalMinutes, 5, "one XP was missing: reached right after leaving");
            Assert.Less(made.seconds, 600);
            Assert.IsFalse(made.celebrated, "the party waits for the player");
            Assert.AreEqual(.5, MaxedSkills.PartUntil99(Top - 500, 1000), .001);
            Assert.AreEqual(1, MaxedSkills.PartUntil99(0, 0));
        }

        [Test]
        public void TheCardTellsDayAndHours()
        {
            var made = new MaxedSkill { skill = "mining", utcTicks = new DateTime(2027, 6, 15, 12, 0, 0, DateTimeKind.Utc).Ticks, seconds = 412 * 3600 };
            Assert.AreEqual("June 15, 2027, after 412 hours of work", MainScreenController.SkillPartyWhen(made));
            made.seconds = 3600;
            StringAssert.EndsWith("after 1 hour of work", MainScreenController.SkillPartyWhen(made));
            made.seconds = 0;
            Assert.AreEqual("June 15, 2027", MainScreenController.SkillPartyWhen(made));
        }

        [Test]
        public void EverySkillHasAColourOfItsOwn()
        {
            var colours = Database.Skills.Select(s => MainScreenController.ColourOfSkill(s.Id)).ToList();
            CollectionAssert.AllItemsAreUnique(colours);
        }

        [Test]
        public void FireworksEndInTimeAndLeaveTheMiddleFree()
        {
            var box = new Rect(0, 0, 1920, 1080);
            var squares = new List<(Rect box, Color colour)>();
            int most = 0;
            for (float t = 0; t < Fireworks.Seconds; t += .05f)
            {
                squares.Clear();
                Fireworks.Fill(box, t, Color.red, 7, squares);
                most = Mathf.Max(most, squares.Count);
                Assert.IsFalse(squares.Any(s => Mathf.Abs(s.box.center.x - 960) < 160), "over the card");
            }
            Assert.That(most, Is.InRange(60, 420));
            squares.Clear();
            Fireworks.Fill(box, Fireworks.Seconds + .01f, Color.red, 7, squares);
            Assert.IsEmpty(squares);
        }

        [Test]
        public void PicturesGoIntoTheirFolderAndReplaceNothing()
        {
            string real = PictureFolder.Path;
            StringAssert.DoesNotContain(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), real, "never the real Pictures while working on the game");
            PictureFolder.Instead = Path.Combine(Path.GetTempPath(), "pachari-pictures-" + Guid.NewGuid().ToString("N"));
            try
            {
                string a = PictureFolder.Save("Pa/ce: \"Mining\" 99", new byte[] { 1 }), b = PictureFolder.Save("Pa/ce: \"Mining\" 99", new byte[] { 2 });
                Assert.AreEqual("Pa_ce_ _Mining_ 99.png", Path.GetFileName(a));
                Assert.AreNotEqual(a, b);
                Assert.AreEqual(1, File.ReadAllBytes(a)[0]);
                Assert.AreEqual("Pachari", PictureFolder.SafeName("  "));
            }
            finally { if (Directory.Exists(PictureFolder.Instead)) Directory.Delete(PictureFolder.Instead, true); PictureFolder.Instead = null; }
        }

        [Test]
        public void ThePictureIsCutToTheCard()
        {
            // The screen's rows count from the top, a screenshot's from the bottom.
            Assert.AreEqual(new RectInt(100, 500, 200, 400), MainScreenController.PixelsOf(new Rect(50, 50, 100, 200), new Rect(0, 0, 960, 500), 1920, 1000));
            Assert.AreEqual(new RectInt(0, 0, 10, 10), MainScreenController.PixelsOf(new Rect(-5, -5, 20, 20), new Rect(0, 0, 10, 10), 10, 10));
        }
    }
}
