using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The companions at the camp live a little: seldom, calmly, and each at its own time.</summary>
    public class CampPetLifeTests
    {
        private const float Frame = 1f / 30f;

        // What it does over this many seconds, each time it begins something.
        private static List<(float at, CampPetLife.Doing what)> Watch(CampPetLife life, float seconds)
        {
            var seen = new List<(float, CampPetLife.Doing)>();
            var last = life.Now;
            for (float time = 0; time < seconds; time += Frame)
            {
                life.Update(Frame);
                if (life.Now != last && life.Now != CampPetLife.Doing.Sit) seen.Add((time, life.Now));
                last = life.Now;
            }
            return seen;
        }

        [Test]
        public void EachDoesEverythingNowAndThenButSitsMostOfTheTime()
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                var life = new CampPetLife(seed);
                int sits = 0, all = 0;
                for (float time = 0; time < 1800; time += Frame, all++)
                {
                    life.Update(Frame);
                    if (life.Now is CampPetLife.Doing.Sit or CampPetLife.Doing.Doze) sits++;
                }
                Assert.Greater(sits / (float)all, .7f, $"{seed}: calm");
                CollectionAssert.AreEquivalent(new[] { CampPetLife.Doing.LookAround, CampPetLife.Doing.Tilt, CampPetLife.Doing.Hop, CampPetLife.Doing.Stretch, CampPetLife.Doing.Doze },
                    Watch(new CampPetLife(seed), 1800).Select(s => s.what).Distinct(), $"{seed}: everything in half an hour");
            }
        }

        [Test]
        public void TwoNeverDoTheSameTogether()
        {
            var first = Watch(new CampPetLife(1), 300);
            var second = Watch(new CampPetLife(2), 300);
            Assert.AreNotEqual(first.Take(5), second.Take(5));
            Assert.Less(first.Count(f => second.Any(s => Mathf.Abs(s.at - f.at) < .1f)), first.Count / 3);
        }

        [Test]
        public void ItHopsOnceWhenSomebodyComesAndWakesUpSlowly()
        {
            var life = new CampPetLife(4);
            life.Greet();
            Assert.AreEqual(CampPetLife.Doing.Hop, life.Now);
            float highest = 0f;
            for (int i = 0; i < 15; i++) highest = Mathf.Max(highest, life.Update(Frame).Lift);
            Assert.Greater(highest, .05f);
            life.Greet();
            for (int i = 0; i < 10; i++) life.Update(Frame);
            Assert.AreEqual(CampPetLife.Doing.Sit, life.Now, "once, however often the mouse goes to and fro");

            life.Begin(CampPetLife.Doing.Doze);
            var last = life.Update(4f);
            life.Greet();
            for (int i = 0; i < 60; i++)
            {
                var now = life.Update(Frame);
                Assert.LessOrEqual(Mathf.Abs(now.High - last.High), .02f, "it does not start up");
                last = now;
            }
            Assert.AreEqual(CampPetLife.Doing.Stretch, life.Now);
        }

        [Test]
        public void TheLightAroundAShapeIsStrongestAtItsEdgeAndEndsSoftly()
        {
            const int size = 41;
            var shape = new byte[size * size];
            for (int y = 15; y <= 25; y++) for (int x = 15; x <= 25; x++) shape[y * size + x] = 255;
            var light = GlowShape.Around(shape, size, size);
            var outward = Enumerable.Range(26, 15).Select(x => (int)light[20 * size + x]).ToList();
            Assert.Greater(outward[0], 150);
            CollectionAssert.AreEqual(outward.OrderByDescending(v => v), outward, "weaker with every step");
            Assert.That(outward[4], Is.InRange(10, 110));
            Assert.AreEqual(0, outward[12], "nothing far away");
            for (int i = 0; i < light.Length; i++) Assert.AreEqual(light[i], light[light.Length - 1 - i], "the same on all sides");
        }

        [Test]
        public void ItMovesSoftlyAndStaysWhereItSits()
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                var life = new CampPetLife(seed);
                var last = life.Update(Frame);
                for (float time = 0; time < 900; time += Frame)
                {
                    var now = life.Update(Frame);
                    string when = $"seed {seed}, {time:0.00} s, {life.Now}";
                    Assert.That(now.Wide, Is.InRange(.45f, 1.12f), when);
                    Assert.That(now.High, Is.InRange(.85f, 1.12f), when);
                    Assert.That(now.Lift, Is.InRange(0f, .12f), when);
                    Assert.LessOrEqual(Mathf.Abs(now.Lean), 5.01f, when);
                    Assert.LessOrEqual(Mathf.Abs(now.High - last.High), .05f, when);
                    Assert.LessOrEqual(Mathf.Abs(now.Lift - last.Lift), .05f, when);
                    Assert.LessOrEqual(Mathf.Abs(now.Lean - last.Lean), 1f, when);
                    if (now.Turned != last.Turned) Assert.Less(now.Wide, .75f, when + ": it turns while its picture is narrow");
                    last = now;
                }
            }
        }
    }
}
