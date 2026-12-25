using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// What a companion at the camp fire does: it breathes, and now and then it looks around, tilts its head, hops or stretches; at times it
    /// dozes. Each one has its own time, so two never do the same together. Only the painted picture moves: it is made a little wider or
    /// lower, lifted, tilted or turned around.
    /// </summary>
    public sealed class CampPetLife
    {
        public enum Doing { Sit, LookAround, Tilt, Hop, Stretch, Doze }

        /// <summary>How the picture is drawn now. Everything happens around the feet.</summary>
        public readonly struct Pose
        {
            /// <summary>The size against the usual one.</summary>
            public readonly float Wide, High;
            /// <summary>How far above the ground, as a part of its own height.</summary>
            public readonly float Lift;
            /// <summary>Degrees, forward (to where it looks) is positive.</summary>
            public readonly float Lean;
            /// <summary>It looks the other way.</summary>
            public readonly bool Turned;
            public Pose(float wide, float high, float lift, float lean, bool turned) { Wide = wide; High = high; Lift = lift; Lean = lean; Turned = turned; }
        }

        public static readonly Pose Still = new(1f, 1f, 0f, 0f, false);

        private const float TurnSeconds = .26f, HopSeconds = .7f, StretchSeconds = 1.9f, NodSeconds = 1.6f, WakeSeconds = 1.6f;
        private readonly System.Random dice;
        private float breath, since, length, until, awake, side;
        private int hops;

        public Doing Now { get; private set; }

        public CampPetLife(int seed)
        {
            dice = new System.Random(seed);
            breath = Between(0f, 10f);
            until = Between(1.5f, 6f);
            awake = Between(35f, 120f);
        }

        private float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        public Pose Update(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            breath += seconds * (Now == Doing.Doze ? .62f : 1f); // slower in its sleep
            since += seconds;
            if (Now == Doing.Sit)
            {
                until -= seconds;
                awake -= seconds;
                if (until <= 0f) Begin(awake <= 0f ? Doing.Doze : Pick());
            }
            else if (since >= length)
            {
                bool slept = Now == Doing.Doze;
                if (slept) awake = Between(60f, 160f);
                if (slept) Begin(Doing.Stretch); // as everybody does who wakes up
                else { Now = Doing.Sit; since = 0f; until = Between(4f, 12f); }
            }
            return Shown();
        }

        private Doing Pick()
        {
            double roll = dice.NextDouble();
            return roll < .38 ? Doing.LookAround : roll < .62 ? Doing.Tilt : roll < .86 ? Doing.Hop : Doing.Stretch;
        }

        /// <summary>Somebody comes to it: a little hop, or it wakes up. In the middle of something it goes on with that.</summary>
        public void Greet()
        {
            if (Now == Doing.Sit) { Begin(Doing.Hop); (hops, length) = (1, HopSeconds); }
            else if (Now == Doing.Doze && since > WakeSeconds) length = Mathf.Min(length, since + WakeSeconds);
        }

        internal void Begin(Doing what)
        {
            (Now, since) = (what, 0f);
            hops = dice.NextDouble() < .35 ? 2 : 1;
            side = dice.NextDouble() < .3 ? -1f : 1f;
            length = what switch
            {
                Doing.LookAround => Between(1.6f, 3.2f), Doing.Tilt => Between(1.3f, 2.4f), Doing.Hop => HopSeconds * hops,
                Doing.Stretch => StretchSeconds, Doing.Doze => Between(14f, 30f), _ => 0f,
            };
        }

        private Pose Shown()
        {
            float deep = Now == Doing.Doze ? .022f : .013f, air = Mathf.Sin(breath * 2f * Mathf.PI / 3.4f);
            float wide = 1f - deep * .45f * air, high = 1f + deep * air, lift = 0f, lean = 0f;
            bool turned = false;
            switch (Now)
            {
                case Doing.LookAround:
                    // Around and back again: in the middle of each turn the picture is narrow for a moment, so it does not jump over.
                    float turn = Mathf.Min(Mathf.Abs(since - TurnSeconds / 2f), Mathf.Abs(since - (length - TurnSeconds / 2f))) / (TurnSeconds / 2f);
                    float near = 1f - Mathf.Clamp01(turn);
                    wide *= 1f - .5f * near * near;
                    high *= 1f + .03f * near;
                    lift = .015f * near;
                    turned = since > TurnSeconds / 2f && since < length - TurnSeconds / 2f;
                    break;
                case Doing.Tilt:
                    lean = side * 5f * Hold(.28f);
                    break;
                case Doing.Hop:
                    float u = Mathf.Repeat(since / HopSeconds, 1f);
                    if (since >= length) break;
                    // It ducks, jumps and lands softly.
                    float duck = Bump(u, 0f, .28f), up = Mathf.Clamp01((u - .22f) / .5f), land = Bump(u, .7f, 1f);
                    lift = .11f * 4f * up * (1f - up);
                    high *= 1f - .08f * duck + .05f * 4f * up * (1f - up) - .07f * land;
                    wide *= 1f + .06f * duck - .03f * 4f * up * (1f - up) + .05f * land;
                    break;
                case Doing.Stretch:
                    // Low and long to the front first, then tall.
                    float low = Bump(since / StretchSeconds, 0f, .62f), tall = Bump(since / StretchSeconds, .55f, 1f);
                    high *= 1f - .09f * low + .06f * tall;
                    wide *= 1f + .08f * low - .03f * tall;
                    lean = 4f * low - 2f * tall;
                    break;
                case Doing.Doze:
                    float sunk = Hold(WakeSeconds);
                    high *= 1f - .075f * sunk;
                    wide *= 1f + .03f * sunk;
                    // The head sinks, and now and then it starts up a little.
                    float nod = Mathf.Repeat(since, 7.3f) / NodSeconds;
                    lean = sunk * (3.2f - (since > 5f && nod < 1f ? 2f * Bump(nod, 0f, 1f) : 0f));
                    break;
            }
            return new Pose(wide, high, lift, lean, turned);
        }

        /// <summary>Goes up in this time, stays, and goes down again before the end.</summary>
        private float Hold(float ease) => Mathf.SmoothStep(0f, 1f, Mathf.Min(since, Mathf.Max(0f, length - since)) / ease);

        /// <summary>One soft wave between two moments, 0 before and after.</summary>
        private static float Bump(float at, float from, float to)
        {
            float u = Mathf.Clamp01((at - from) / (to - from));
            float wave = Mathf.Sin(u * Mathf.PI);
            return wave * wave;
        }
    }
}
