using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pachari.Game
{
    /// <summary>
    /// What only a phone needs while the game is open: fewer pictures a second when nobody has touched the screen for a while
    /// (the battery), fewer pictures in memory when it runs short, silence while the phone rings or somebody talks on it, and going to the background. It makes itself on a
    /// phone and nowhere else.
    /// </summary>
    public sealed class PhoneHost : MonoBehaviour
    {
        /// <summary>Seconds without a touch until the game draws more slowly.</summary>
        internal const float CalmAfter = 45f;
        internal const int CalmFrames = 30;
        private const float AskEvery = 1f;

        private float lastTouch, nextAsk;
        private int usualFrames;
        private bool calm, silent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!Application.isMobilePlatform) return;
            var host = new GameObject("Phone") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<PhoneHost>();
        }

        // The phone runs short of memory and would close the game next: pictures that no page shows any more go. They are loaded again when needed.
        private void OnEnable() => Application.lowMemory += LetGoOfPictures;
        private void OnDisable() => Application.lowMemory -= LetGoOfPictures;
        private static void LetGoOfPictures() => Resources.UnloadUnusedAssets();

        private void Update()
        {
            float now = Time.unscaledTime;
            if (Touchscreen.current?.primaryTouch.press.isPressed == true || Keyboard.current?.anyKey.isPressed == true || Gamepad.current != null) lastTouch = now;
            SetCalm(now - lastTouch > CalmAfter);
            if (now < nextAsk) return;
            nextAsk = now + AskEvery;
            SetSilent(IsOnThePhone());
        }

        private void OnApplicationPause(bool paused) { if (!paused) (lastTouch, nextAsk) = (Time.unscaledTime, 0f); }

        private void SetCalm(bool on)
        {
            if (calm == on) return;
            calm = on;
            if (on) usualFrames = Application.targetFrameRate;
            Application.targetFrameRate = on ? FramesWhenCalm(usualFrames) : usualFrames;
        }

        /// <summary>Never more than the player chose (0 or less: no limit).</summary>
        internal static int FramesWhenCalm(int usual) => usual > 0 ? Mathf.Min(usual, CalmFrames) : CalmFrames;

        private void SetSilent(bool on)
        {
            if (silent == on) return;
            silent = on;
            AudioListener.volume = on ? 0f : 1f; // not paused: the music player would think its song was over
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject sound;

        // 0 is the usual state; the others are ringing, a call, and a call through the internet. Needs no permission.
        private bool IsOnThePhone()
        {
            try
            {
                sound ??= UnityEngine.Android.AndroidApplication.currentActivity.Call<AndroidJavaObject>("getSystemService", "audio");
                return sound != null && sound.Call<int>("getMode") != 0;
            }
            catch (AndroidJavaException e) { Debug.LogWarning($"The phone does not say whether it rings: {e.Message}"); nextAsk = float.PositiveInfinity; return false; }
        }

        /// <summary>Behind the other apps, as the home button does. The game saves itself on the way (GameManager.OnApplicationPause).</summary>
        public static void GoToBackground() => UnityEngine.Android.AndroidApplication.currentActivity.Call<bool>("moveTaskToBack", true);
#else
        private static bool IsOnThePhone() => false;

        public static void GoToBackground() => Debug.Log("On a phone the game would go to the background now.");
#endif
    }
}
