#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
#endif

namespace Pachari.Game
{
    /// <summary>
    /// How long the device has been on, with the time it slept. Windows counts that in Environment.TickCount already. Android's
    /// count there stands still while the phone sleeps in a pocket, so there the game asks Android's own clock that does not.
    /// </summary>
    public static class UpTime
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static readonly jvalue[] Nothing = new jvalue[0];
        private static IntPtr clock, elapsed;

        /// <summary>Milliseconds, starting over after 49 days. Asked in every frame: called without making anything new.</summary>
        public static int Milliseconds
        {
            get
            {
                if (clock == IntPtr.Zero)
                {
                    var found = AndroidJNI.FindClass("android/os/SystemClock");
                    clock = AndroidJNI.NewGlobalRef(found);
                    AndroidJNI.DeleteLocalRef(found);
                    elapsed = AndroidJNI.GetStaticMethodID(clock, "elapsedRealtime", "()J");
                }
                return unchecked((int)AndroidJNI.CallStaticLongMethod(clock, elapsed, Nothing));
            }
        }
#else
        public static int Milliseconds => System.Environment.TickCount;
#endif
    }
}
