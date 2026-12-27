using UnityEngine;

namespace Pachari.UI
{
    /// <summary>How a fighter stands at one moment. Lengths are squares of the figure (64 high), angles are degrees: a weapon at 0 points ahead, at 90 up.</summary>
    public struct FighterFrame
    {
        /// <summary>Which of the four pictures.</summary>
        public int Pose;
        /// <summary>The weapon is in the hand that is drawn back (only the second picture of the plain figure has one).</summary>
        public bool RearHand;
        public float Angle, Slide, Step, Lean;
        /// <summary>How far a bow is drawn: 0 not at all, 1 to the hand that is drawn back in the second picture. In the first one only a little.</summary>
        public float Draw;
        /// <summary>How near the other hand is to the string of a bow, before the arm is drawn back: 0 behind the body, 1 at the string.</summary>
        public float Reach;
        /// <summary>How far an arrow has flown, 0 to 1; below 0 while none flies.</summary>
        public float Flight;
        /// <summary>1 at rest, 0 in the middle of a blow: how much breathing shows.</summary>
        public float Calm;
    }

    /// <summary>
    /// The movement of a fighter's blow: wind up, strike, follow through, back to rest. The strike lands at the moment the fight
    /// counts the hit. A blow takes about 1.3 seconds; a faster fighter makes the same movement in the time there is, a little smaller.
    /// Between two blows the fighter only breathes. Numbers in, numbers out: what is drawn is the business of FighterFigure.
    /// </summary>
    public sealed class FighterMotion
    {
        // Seconds of an unhurried blow. The sum is less than UnhurriedSeconds, so one blow is over before the next begins.
        private const float WindSeconds = .52f, StrikeSeconds = .13f, FollowSeconds = .13f, BackSeconds = .46f, UnhurriedSeconds = 1.35f;
        private const float SmallestBlow = .7f;     // how large the fastest blow is, against an unhurried one
        private const float LongAgo = 100f;
        // The hand is at the string of a bow after this part of the wind up, and draws it this far before the picture with the arm drawn back comes.
        private const float AtString = .2f, FirstDraw = .12f;
        // The fight's own clock can jump, when a blow dazes or a dodge hastens the next shot. The figure moves there, it does not jump.
        private const float FastestWind = 14f, FastestUnwind = 5f;

        private struct Key { public float Angle, Slide, Step, Lean; }

        private struct Blow
        {
            public Key Rest, Wind, Hit, Follow;
            /// <summary>The picture while winding up, and whether the weapon goes back with the rear hand there.</summary>
            public int WindPose, HitPose;
            public bool RearHand;
            /// <summary>When in the wind up its picture comes, 0 to 1.</summary>
            public float WindPoseFrom;
            /// <summary>When in the strike its picture comes, 0 to 1.</summary>
            public float HitPoseFrom;
            public bool Shoots;
        }

        private static Key At(float angle, float step, float lean, float slide = 0) => new() { Angle = angle, Step = step, Lean = lean, Slide = slide };

        // The blades go back only so far that they stay inside the picture of the fight.
        private static readonly Blow Sword = new()
        {
            Rest = At(58, 0, 0), Wind = At(130, -2.5f, -4), Hit = At(8, 5, 3.5f), Follow = At(-34, 6, 4.5f),
            WindPose = 1, WindPoseFrom = .4f, RearHand = true, HitPose = 2, HitPoseFrom = .4f
        };
        private static readonly Blow Greatsword = new()
        {
            Rest = At(62, 0, 0), Wind = At(118, -2.5f, -4), Hit = At(4, 6, 4), Follow = At(-42, 7, 5.5f),
            WindPose = 1, WindPoseFrom = .4f, RearHand = true, HitPose = 2, HitPoseFrom = .4f
        };
        // The greatsword's blow with the weight at the far end: it rests steeper, comes late and falls further down.
        private static readonly Blow Maul = new()
        {
            Rest = At(70, 0, 0), Wind = At(122, -3, -5), Hit = At(-4, 6, 5), Follow = At(-46, 7, 6.5f),
            WindPose = 1, WindPoseFrom = .4f, RearHand = true, HitPose = 2, HitPoseFrom = .4f
        };
        private static readonly Blow Spear = new()
        {
            Rest = At(24, 0, 0), Wind = At(-10, -3, -4, -11), Hit = At(0, 7, 3.5f, 3), Follow = At(-3, 7.5f, 4, 4),
            WindPose = 1, WindPoseFrom = .4f, HitPose = 2, HitPoseFrom = .3f
        };
        private static readonly Blow Staff = new()
        {
            Rest = At(72, 0, 0), Wind = At(93, -2, -4, 5), Hit = At(34, 4, 3), Follow = At(26, 4.5f, 3.5f),
            WindPose = 1, WindPoseFrom = .4f, HitPose = 2, HitPoseFrom = .4f
        };
        private static readonly Blow Wand = new()
        {
            Rest = At(50, 0, 0), Wind = At(118, -2, -3), Hit = At(14, 4, 3), Follow = At(-6, 4.5f, 3.5f),
            WindPose = 1, WindPoseFrom = .4f, RearHand = true, HitPose = 2, HitPoseFrom = .4f
        };
        private static readonly Blow Bow = new()
        {
            Rest = At(-16, 0, 0), Wind = At(-10, -2, -5), Hit = At(-6, 0, -1.5f), Follow = At(-12, .5f, 0),
            WindPose = 1, WindPoseFrom = .42f, HitPose = 1, HitPoseFrom = 0, Shoots = true
        };
        private static readonly Blow Crossbow = new()
        {
            Rest = At(-22, 0, 0), Wind = At(0, 1.5f, 1.5f), Hit = At(13, -2.5f, -3), Follow = At(8, -2, -2),
            WindPose = 0, HitPose = 0, Shoots = true
        };

        private static Blow Of(WeaponKind kind) => kind switch
        {
            WeaponKind.Greatsword => Greatsword, WeaponKind.Maul => Maul, WeaponKind.Spear => Spear, WeaponKind.Staff => Staff, WeaponKind.Wand => Wand,
            WeaponKind.Bow => Bow, WeaponKind.Crossbow => Crossbow, _ => Sword
        };

        private float progress;             // 0 to 1 winding up, 1 to 2 striking
        private float sinceHit = LongAgo;   // seconds
        private float seconds = UnhurriedSeconds;

        /// <summary>The fight counts a hit now.</summary>
        public void Hit() { sinceHit = 0; progress = 0; }

        /// <summary>Back to standing still at once.</summary>
        public void Rest() { sinceHit = LongAgo; progress = 0; }

        /// <summary>Time goes on.</summary>
        /// <param name="blowSeconds">From one blow to the next.</param>
        /// <param name="untilHit">Seconds until the next blow lands, or below 0 when none is coming.</param>
        public void Tick(float deltaSeconds, float blowSeconds, float untilHit)
        {
            if (blowSeconds > 0) seconds = blowSeconds;
            sinceHit = Mathf.Min(LongAgo, sinceHit + deltaSeconds);
            float hurry = Hurry, target = 0;
            if (untilHit >= 0)
                target = untilHit < StrikeSeconds * hurry ? 2 - untilHit / (StrikeSeconds * hurry) : Mathf.Max(0, 1 - (untilHit / hurry - StrikeSeconds) / WindSeconds);
            progress = target > progress ? Mathf.Min(target, progress + FastestWind / hurry * deltaSeconds) : Mathf.Max(target, progress - FastestUnwind / hurry * deltaSeconds);
        }

        private float Hurry => Mathf.Clamp(seconds / UnhurriedSeconds, .1f, 1);

        /// <param name="kind">What is in the hand.</param>
        /// <param name="painted">The figure is a class picture, with its weapon and the flash of the hit painted in.</param>
        public FighterFrame Now(WeaponKind kind, bool painted)
        {
            var blow = Of(kind);
            float hurry = Hurry, large = Mathf.Lerp(SmallestBlow, 1, hurry), back = sinceHit / hurry;
            // After the last blow: on past the target, then slowly back.
            var key = back < FollowSeconds ? Mix(blow.Hit, blow.Follow, EaseOut(back / FollowSeconds)) : Mix(blow.Follow, blow.Rest, Soft((back - FollowSeconds) / BackSeconds));
            int pose = back < FollowSeconds + BackSeconds * .15f ? blow.HitPose : back < FollowSeconds + BackSeconds * .7f ? 3 : 0;
            // The painted arrow is in that picture, so it goes soon after the arrow has hit.
            if (painted && blow.Shoots) pose = back < FollowSeconds * .5f ? 2 : pose == 1 ? 3 : pose;
            float calm = Soft((back - FollowSeconds) / BackSeconds);
            var frame = new FighterFrame { Flight = -1 };
            if (progress > 0)
            {
                calm *= 1 - Soft(progress);
                float strike = Mathf.Clamp01(progress - 1);
                key = progress <= 1 ? Mix(key, blow.Wind, Soft(progress)) : Mix(blow.Wind, blow.Hit, strike * strike);
                if (blow.Shoots && progress > 1) frame.Flight = strike;
                if (painted) pose = progress > 1 && (blow.Shoots || strike > .5f) ? 2 : progress > .3f ? 1 : pose;
                else if (progress > 1 && strike >= blow.HitPoseFrom) pose = blow.HitPose;
                else if (progress > blow.WindPoseFrom) pose = blow.WindPose;
                // The string is always where the hand is: a little way in the first picture, and all the way as soon as the arm is drawn back.
                if (kind == WeaponKind.Bow && !painted && progress <= 1)
                {
                    bool armBack = progress > blow.WindPoseFrom;
                    frame.Reach = pose == 0 ? Soft(progress / AtString) : 0;
                    frame.Draw = armBack ? 1 : pose == 0 ? FirstDraw * Soft((progress - AtString) / (blow.WindPoseFrom - AtString)) : 0;
                }
            }
            frame.Pose = pose;
            frame.RearHand = !painted && blow.RearHand && pose == 1;
            frame.Angle = blow.Rest.Angle + (key.Angle - blow.Rest.Angle) * large;
            frame.Slide = key.Slide * large;
            frame.Step = key.Step * large;
            frame.Lean = key.Lean * large;
            frame.Calm = calm;
            return frame;
        }

        /// <summary>How the fighter stands without any movement.</summary>
        public static FighterFrame Still(WeaponKind kind) => new() { Angle = Of(kind).Rest.Angle, Flight = -1 };

        private static Key Mix(Key a, Key b, float part) => new()
        {
            Angle = Mathf.Lerp(a.Angle, b.Angle, part), Slide = Mathf.Lerp(a.Slide, b.Slide, part), Step = Mathf.Lerp(a.Step, b.Step, part),
            Lean = Mathf.Lerp(a.Lean, b.Lean, part)
        };

        // Soft at both ends; and quick at first, soft at the end.
        private static float Soft(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        private static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1 - (1 - x) * (1 - x); }
    }
}
