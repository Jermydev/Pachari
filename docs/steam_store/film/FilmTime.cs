// Test copy only, never committed: the same names as Unity's clock, so the recorder (Editor/Playtest/Film.cs) can hold the
// clock of the whole game at 60 pictures a second. Unity itself only does that for deltaTime, not for the unscaled times.
// The kept copy is docs/steam_store/film/FilmTime.cs.
namespace Pachari
{
    public static class Time
    {
        public static bool Held;
        public static double Seconds;
        public const float Step = 1f / 60f;
        public static void Hold(bool on) { if (on) Seconds = UnityEngine.Time.unscaledTimeAsDouble; Held = on; shift = on ? shift : shift + Seconds - UnityEngine.Time.unscaledTimeAsDouble; }
        private static double shift; // so the clock never jumps back when the recording ends
        public static float deltaTime => UnityEngine.Time.deltaTime;
        public static float time => UnityEngine.Time.time;
        public static float unscaledDeltaTime => Held ? Step : UnityEngine.Time.unscaledDeltaTime;
        public static float unscaledTime => (float)unscaledTimeAsDouble;
        public static double unscaledTimeAsDouble => Held ? Seconds + shift : UnityEngine.Time.unscaledTimeAsDouble + shift;
        public static float realtimeSinceStartup => (float)realtimeSinceStartupAsDouble;
        public static double realtimeSinceStartupAsDouble => Held ? Seconds + shift : UnityEngine.Time.realtimeSinceStartupAsDouble + shift;
        public static int frameCount => UnityEngine.Time.frameCount;
        public static float timeScale { get => UnityEngine.Time.timeScale; set => UnityEngine.Time.timeScale = value; }
        public static float maximumDeltaTime { get => UnityEngine.Time.maximumDeltaTime; set => UnityEngine.Time.maximumDeltaTime = value; }
    }
}
