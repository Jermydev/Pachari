using System;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// Background music: loops the cave theme (Art/Music/build_music.py) while the camp screen is
    /// showing, fading in on arrival and out on leaving. Starts itself after the first scene loads, so no
    /// scene setup is needed. Mute and volume are remembered between sessions.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        public const string ClipResource = "Music/cave_theme";
        public const float DefaultVolume = 0.5f;
        private const string MutedKey = "pachari.music.muted";
        private const string VolumeKey = "pachari.music.volume";

        [Tooltip("Seconds to fade in on arriving at camp or unmuting.")]
        [SerializeField, Min(0f)] private float fadeSeconds = 3f;

        [Tooltip("Seconds to fade out on leaving camp or muting.")]
        [SerializeField, Min(0f)] private float fadeOutSeconds = 1f;

        private AudioSource source;
        private bool started;      // played at least once, so a later visit resumes rather than restarts
        private bool snapToVolume; // the slider moved: follow it at once rather than fading

        public static MusicPlayer Instance { get; private set; }

        /// <summary>Raised when music is muted or unmuted (true = muted).</summary>
        public static event Action<bool> MutedChanged;

        /// <summary>Raised when the volume setting changes (0-1).</summary>
        public static event Action<float> VolumeChanged;

        /// <summary>Whether the player has turned the music off. Saved in PlayerPrefs.</summary>
        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                if (value == Muted) return;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                MutedChanged?.Invoke(value);
            }
        }

        /// <summary>
        /// Volume setting, 0-1, as shown on the slider. Saved in PlayerPrefs (written to disk when
        /// the game closes, not on every slider step).
        /// </summary>
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, Volume)) return;
                PlayerPrefs.SetFloat(VolumeKey, value);
                VolumeChanged?.Invoke(value);
            }
        }

        /// <summary>
        /// Loudness heard for a slider setting. Cubed, because hearing is roughly logarithmic: a
        /// straight (or squared) mapping is already loud a little way up the slider, leaving no
        /// room for quiet background levels. A quarter of the way up is about -36 dB.
        /// </summary>
        public static float Gain(float volumeSetting) => volumeSetting * volumeSetting * volumeSetting;

        /// <summary>
        /// Whether the camp screen is showing. The music only plays there: it fades out (and
        /// pauses) when the player leaves, and picks up where it left off when they come back.
        /// </summary>
        public static bool AtCamp { get; set; }

        // Static state survives entering Play Mode when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            AtCamp = false;
            MutedChanged = null;
            VolumeChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var clip = Resources.Load<AudioClip>(ClipResource);
            if (clip == null)
            {
                Debug.LogWarning($"Music clip Resources/{ClipResource} not found: run Art/Music/build_music.py.");
                return;
            }
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicPlayer>().Play(clip);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;   // plain stereo, not positioned in the world
            source.priority = 0;        // never dropped for other sounds
            source.volume = 0f;
            // The UI-only scene has no camera listener; without one nothing is heard.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            VolumeChanged += OnVolumeChanged;
        }

        private void OnDestroy()
        {
            VolumeChanged -= OnVolumeChanged;
            if (Instance == this) Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
        }

        private void OnApplicationQuit() => PlayerPrefs.Save();

        /// <summary>Sets the theme to play; it starts (fading in) once the player is at camp.</summary>
        public void Play(AudioClip clip)
        {
            source.Stop();
            source.clip = clip;
            source.volume = 0f;         // always fades in
            started = false;
        }

        private void OnVolumeChanged(float _) => snapToVolume = true;

        private void Update()
        {
            if (source.clip == null) return;
            bool audible = AtCamp && !Muted && !GameSettings.MasterMuted;
            float target = audible ? Gain(Volume) * GameSettings.MasterVolume : 0f;

            if (target > 0f && !source.isPlaying)
            {
                // First visit starts at the intro; later visits carry on where the music paused.
                if (started) source.UnPause();
                else { source.Play(); started = true; }
            }

            if (snapToVolume)
            {
                snapToVolume = false;
                if (audible)
                {
                    source.volume = target;     // the slider moved: follow it at once
                    return;
                }
            }

            if (!Mathf.Approximately(source.volume, target))
            {
                // Fades take the same time whatever the volume setting: in slowly, out quickly.
                float seconds = target > source.volume ? fadeSeconds : fadeOutSeconds;
                float step = seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f;
                source.volume = Mathf.MoveTowards(source.volume, target,
                    step * Mathf.Max(Gain(Volume) * GameSettings.MasterVolume, 0.01f));
            }

            // Silent and meant to stay that way: stop decoding the stream until needed again.
            if (target <= 0f && source.volume <= 0f && source.isPlaying) source.Pause();
        }
    }
}
