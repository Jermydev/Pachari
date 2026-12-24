using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Desk;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The level and the ring on the taskbar icon.</summary>
    public class LevelIconTests
    {
        private static LevelLook Look(int level, float progress) => new(level, progress, 240, 120, 60);
        private static int Bright(byte[] pixels, int at) => pixels[at] + pixels[at + 1] + pixels[at + 2];

        [Test]
        public void TheRingIsOnlyClosedWhenTheLevelIsThere()
        {
            Assert.AreEqual(0, Look(5, 0f).Step);
            Assert.AreEqual(LevelIcon.Steps / 2, Look(5, .5f).Step);
            Assert.AreEqual(LevelIcon.Steps - 1, Look(5, .9999f).Step);
            Assert.AreEqual(LevelIcon.Steps - 1, Look(5, 1f).Step);
            Assert.AreEqual(LevelIcon.Steps, Look(99, 0f).Step, "nothing comes after level 99");
            Assert.AreEqual(Look(5, .5f), Look(5, .501f), "too little to see: the icon stays as it is");
            Assert.AreNotEqual(Look(5, .5f), Look(6, .5f));
        }

        [Test]
        public void EveryLevelAndEveryStepIsAnotherPicture()
        {
            foreach (int size in new[] { 16, 24, 32, 48 })
            {
                var levels = new HashSet<string>(Enumerable.Range(1, 98).Select(level => Convert.ToBase64String(LevelIcon.Draw(size, Look(level, 0f)))));
                Assert.AreEqual(98, levels.Count, $"levels at {size}");
                var steps = new HashSet<string>(Enumerable.Range(0, LevelIcon.Steps).Select(step => Convert.ToBase64String(LevelIcon.Draw(size, Look(50, (step + .5f) / LevelIcon.Steps)))));
                Assert.AreEqual(LevelIcon.Steps, steps.Count, $"steps at {size}");
            }
        }

        [Test]
        public void TheDigitsAreLightOnDarkAndNeverTouchTheRing()
        {
            foreach (int size in new[] { 16, 20, 24, 30, 32, 36, 48 })
                for (int level = 1; level <= 99; level++)
                {
                    var pixels = LevelIcon.Draw(size, new LevelLook(level, 0f, 0, 0, 0));
                    Assert.AreEqual(size * size * 4, pixels.Length);
                    Assert.AreEqual(0, pixels[3], "round: nothing in the corner");
                    int light = 0;
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            int at = (y * size + x) * 4;
                            if (Bright(pixels, at) < 560) continue;
                            light++;
                            double far = Math.Sqrt(Math.Pow(x + .5 - size / 2.0, 2) + Math.Pow(y + .5 - size / 2.0, 2));
                            Assert.Less(far, size / 2.0 - 1, $"level {level} at {size}");
                        }
                    Assert.Greater(light, size * size / 30, $"level {level} at {size} is easy to see");
                }
        }

        [Test]
        public void ItShowsTheSkillThatIsAtWork()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            var session = GameSession.CreateNew(0, "Icon", DateTime.UtcNow, database);
            Assert.IsNull(DeskHost.LookOf(null));
            Assert.IsNull(DeskHost.LookOf(session), "nothing runs: the campfire");
            var action = database.Skills.First(s => s != null && s.Id == "mining").Actions.First();
            Assert.IsTrue(session.Runner.TryStart(action), action.Id);
            Assert.AreEqual(1, DeskHost.LookOf(session)?.Level);
            session.Skills.SetXp("mining", (XpTable.XpForLevel(42) + XpTable.XpForLevel(43)) / 2);
            var look = DeskHost.LookOf(session);
            Assert.AreEqual(42, look?.Level);
            Assert.That(look.Value.Step, Is.InRange(LevelIcon.Steps / 2 - 1, LevelIcon.Steps / 2));
            session.Runner.Stop();
            Assert.IsNull(DeskHost.LookOf(session));
        }
    }
}
