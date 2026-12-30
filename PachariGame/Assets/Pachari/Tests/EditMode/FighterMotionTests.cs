using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The movement of a blow: in time with the fight at every speed, without a jump, and nothing but rest in between.</summary>
    public class FighterMotionTests
    {
        private static readonly WeaponKind[] Kinds = { WeaponKind.Sword, WeaponKind.Greatsword, WeaponKind.Maul, WeaponKind.Spear, WeaponKind.Staff, WeaponKind.Wand, WeaponKind.Bow, WeaponKind.Crossbow };
        // From the fastest there can be (a wand with every bonus) to a slow greatsword.
        private static readonly float[] Speeds = { .3f, .45f, 1f, 2.1f, 3.4f };
        private const float Frame = 1 / 60f;

        // Plays blows of a steady fight and hands every frame to a check, with the time since the last hit.
        private static void Play(WeaponKind kind, float every, float seconds, Action<FighterFrame, float> check, bool painted = false, float frame = Frame)
        {
            var motion = new FighterMotion();
            float timer = 0;
            for (float t = 0; t < seconds; t += frame)
            {
                timer += frame;
                bool hit = timer >= every;
                if (hit) timer -= every;
                motion.Tick(frame, every, every - timer);
                if (hit) motion.Hit();
                check(motion.Now(kind, painted), timer);
            }
        }

        [Test] public void TheBlowLandsWithTheHit() => Cases.Run(this);
        private void TheBlowLandsWithTheHit([ValueSource(nameof(Kinds))] WeaponKind kind, [ValueSource(nameof(Speeds))] float every)
        {
            float farthest = float.MinValue, atHit = float.MinValue, last = float.MaxValue;
            Play(kind, every, every * 3.5f, (frame, since) =>
            {
                if (last > since || since < Frame) atHit = Mathf.Max(atHit, frame.Step);
                last = since;
                farthest = Mathf.Max(farthest, frame.Step);
            });
            if (kind is WeaponKind.Bow or WeaponKind.Crossbow) return; // these stand still when the arrow arrives
            Assert.Greater(atHit, farthest * .75f, "the body is nearly all the way forward when the hit counts");
        }

        // The second arm on a weapon is the first one once more. Where it was cut from the picture has to stay behind the body, or it hangs in the air.
        [Test]
        public void TheSecondArmComesFromTheBody()
        {
            var pictures = Enumerable.Range(0, 4).Select(i =>
            {
                var picture = new Texture2D(2, 2);
                picture.LoadImage(File.ReadAllBytes($"Assets/Pachari/Resources/Pachari/Frontier/plain_{i}.png"));
                return picture;
            }).ToArray();
            // Whether there is something of the figure at this place, in squares from its top left corner.
            bool Body(int pose, float x, float y)
            {
                var picture = pictures[pose];
                float square = picture.width / 64f;
                return picture.GetPixel((int)(x * square), picture.height - 1 - (int)(y * square)).a > .4f;
            }
            foreach (var kind in new[] { WeaponKind.Greatsword, WeaponKind.Maul, WeaponKind.Spear, WeaponKind.Staff })
                foreach (float every in Speeds)
                    Play(kind, every, every * 2.5f, (frame, _) =>
                    {
                        if (frame.Pose == 1) return;
                        var arm = FighterFigure.ArmOf(frame.Pose);
                        var by = FighterFigure.OtherArmBy(kind, frame.Pose, frame.Angle);
                        if (by.y < 1) return; // the first arm lies over it
                        float shows = 0;
                        for (float y = arm.yMin + .1f; y < arm.yMax; y += .25f)
                            if (Body(frame.Pose, arm.x + .1f, y) && !Body(frame.Pose, arm.x + .1f + by.x, y + by.y)) shows += .25f;
                        Assert.LessOrEqual(shows, .5f, $"{kind} at {frame.Angle:0} degrees in picture {frame.Pose}: so many squares of the cut edge show");
                    });
            foreach (var picture in pictures) UnityEngine.Object.DestroyImmediate(picture);
        }

        [Test] public void AnArrowArrivesWithTheHit() => Cases.Run(this);
        private void AnArrowArrivesWithTheHit([Values(WeaponKind.Bow, WeaponKind.Crossbow)] WeaponKind kind, [ValueSource(nameof(Speeds))] float every)
        {
            float flight = -1, before = -1;
            int hits = 0, last = 0;
            Play(kind, every, every * 4.5f, (frame, since) =>
            {
                bool hit = since < before;
                if (hit && ++hits > 0) { Assert.Greater(flight, .35f, "it was on its way"); last++; }
                if (hit) Assert.Less(frame.Flight, 0, "and is gone now");
                flight = frame.Flight;
                before = since;
            });
            Assert.AreEqual(4, last);
        }

        [Test] public void TheWeaponNeverJumps() => Cases.Run(this);
        private void TheWeaponNeverJumps([ValueSource(nameof(Kinds))] WeaponKind kind, [Values(.45f, 1f, 2.1f, 3.4f)] float every)
        {
            // In very small steps, no step may be large: what is fast is only fast.
            FighterFrame? before = null;
            Play(kind, every, every * 3, (frame, _) =>
            {
                if (before is { } b)
                {
                    Assert.Less(Mathf.Abs(frame.Angle - b.Angle), 14, "angle");
                    Assert.Less(Mathf.Abs(frame.Step - b.Step), 1, "step");
                    Assert.Less(Mathf.Abs(frame.Lean - b.Lean), 1, "lean");
                    Assert.Less(Mathf.Abs(frame.Slide - b.Slide), 1.5f, "slide");
                }
                before = frame;
            }, frame: 1 / 1000f);
        }

        [Test] public void BetweenTwoSlowBlowsTheFighterRests() => Cases.Run(this);
        private void BetweenTwoSlowBlowsTheFighterRests([ValueSource(nameof(Kinds))] WeaponKind kind)
        {
            int resting = 0, all = 0;
            Play(kind, 2.1f, 6.3f, (frame, _) => { all++; if (frame.Pose == 0 && frame.Calm > .99f && Mathf.Abs(frame.Step) < .01f) resting++; });
            Assert.Greater(resting / (float)all, .25f);
        }

        [Test]
        public void EveryPictureIsSeenEvenInTheFastestFight([Values(true, false)] bool painted)
        {
            var seen = new int[4];
            Play(WeaponKind.Sword, .3f, 6, (frame, _) => seen[frame.Pose]++, painted);
            Assert.IsTrue(seen.All(n => n > 0), string.Join(" ", seen));
        }

        [Test] public void TheStringIsInTheHandThatDrawsIt() => Cases.Run(this);
        private void TheStringIsInTheHandThatDrawsIt([ValueSource(nameof(Speeds))] float every)
        {
            int drawn = 0;
            Play(WeaponKind.Bow, every, every * 4.5f, (frame, _) =>
            {
                // The arm of the second picture is all the way back, and the hand of the first one has to be at the string before it moves.
                if (frame.Pose == 1 && frame.Draw > 0) { drawn++; Assert.AreEqual(1, frame.Draw); }
                else if (frame.Draw > 0) { Assert.AreEqual(0, frame.Pose); Assert.AreEqual(1, frame.Reach, 1e-4f); Assert.Less(frame.Draw, .2f); }
                if (frame.Flight >= 0) Assert.AreEqual(0, frame.Draw);
            });
            Assert.Greater(drawn, 3);
        }

        [Test]
        public void ADazedFighterLowersTheWeaponSlowly()
        {
            var motion = new FighterMotion();
            for (float left = 2; left > .2f; left -= Frame) motion.Tick(Frame, 2.1f, left);
            float raised = motion.Now(WeaponKind.Sword, false).Angle;
            motion.Tick(Frame, 2.1f, 2.1f);
            Assert.Less(Mathf.Abs(motion.Now(WeaponKind.Sword, false).Angle - raised), 12);
            for (int i = 0; i < 60; i++) motion.Tick(Frame, 2.1f, -1);
            Assert.AreEqual(FighterMotion.Still(WeaponKind.Sword).Angle, motion.Now(WeaponKind.Sword, false).Angle, .01f);
        }

        [Test]
        public void TheBowIsDrawnBeforeTheShotAndEmptyAfterIt()
        {
            float most = 0;
            Play(WeaponKind.Bow, 2.1f, 6.3f, (frame, since) =>
            {
                most = Mathf.Max(most, frame.Draw);
                if (frame.Flight >= 0 || since < .5f) Assert.AreEqual(0, frame.Draw, 1e-4f);
            });
            Assert.AreEqual(1, most, .01f);
        }
    }
}
