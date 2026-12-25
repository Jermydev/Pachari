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
